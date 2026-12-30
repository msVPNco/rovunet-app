package app.slipnet.data.subscription

import android.content.Context
import androidx.room.withTransaction
import app.slipnet.data.export.ConfigExporter
import app.slipnet.data.export.ConfigImporter
import app.slipnet.data.export.ImportResult
import app.slipnet.data.local.DeviceSecrets
import app.slipnet.data.local.database.SlipNetDatabase
import app.slipnet.data.mapper.ProfileMapper
import app.slipnet.domain.model.ServerProfile
import app.slipnet.service.VpnConnectionManager
import dagger.hilt.android.qualifiers.ApplicationContext
import kotlinx.coroutines.*
import kotlinx.coroutines.flow.Flow
import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.withLock
import okhttp3.*
import okhttp3.HttpUrl.Companion.toHttpUrl
import org.json.JSONArray
import org.json.JSONObject
import java.security.MessageDigest
import java.util.UUID
import java.util.concurrent.TimeUnit
import javax.inject.Inject
import javax.inject.Singleton
import kotlin.coroutines.resume
import kotlin.coroutines.resumeWithException

data class SubscriptionPreview(val source: SubscriptionEntity, val expectedSource: SubscriptionEntity?,
    val profiles: List<Pair<String, ServerProfile>>, val removed: Int, val unsupported: Int = 0, val duplicates: Int = 0, val publicStats: List<PublicFeed.Stat> = emptyList(), val importWarnings: List<String> = emptyList(),
    val legacyKeys: Map<String, String> = emptyMap(), val metadata: DownloadMetadata? = null,
    val reviewedUnsupported: Boolean = false, internal val verifiedTrustUpdate: String? = null,
    internal val unavailableSignedProfiles: Set<String> = emptySet(),
    internal val verifiedFreeMembership: Boolean = false,
    internal val freeUsage: List<FreeUsageReading> = emptyList(),
    internal val authoritativeEmpty: Boolean = false,
    internal val authoritativePublicMembership: Boolean = false) {
    internal val canAutoApplyFree: Boolean get() = verifiedFreeMembership &&
        source.id == RovunetFreeCatalog.sourceId && expectedSource?.id == source.id && verifiedTrustUpdate != null
    internal val canApplyEmptyFree: Boolean get() = canAutoApplyFree && profiles.isEmpty()
    internal val canReplaceMembership: Boolean get() = expectedSource != null &&
        (unsupported == 0 || authoritativePublicMembership) && importWarnings.isEmpty()
    internal val canApplyEmpty: Boolean get() = canApplyEmptyFree ||
        (canReplaceMembership && authoritativeEmpty && profiles.isEmpty())
    internal val canReviewPrivateRemovals: Boolean get() = canReplaceMembership &&
        !source.id.startsWith("public:") && removed > 0
}

@Singleton
class SubscriptionRepository @Inject constructor(
    @ApplicationContext private val context: Context,
    private val db: SlipNetDatabase,
    private val mapper: ProfileMapper,
    private val importer: ConfigImporter,
    private val exporter: ConfigExporter,
    private val connection: VpnConnectionManager,
    private val preferences: app.slipnet.data.local.datastore.PreferencesDataStore
) {
    private val mutex = Mutex()
    private val refreshCycle = Mutex()
    private val client = OkHttpClient.Builder().followRedirects(false).followSslRedirects(false)
        .connectTimeout(10, TimeUnit.SECONDS).readTimeout(15, TimeUnit.SECONDS).callTimeout(25, TimeUnit.SECONDS).build()
    private val accountStatusStore by lazy { AccountStatusStore(db, this) }
    fun observeAccountStatus(): Flow<List<AccountStatusEntity>> = accountStatusStore.observe()
    suspend fun refreshAccountStatuses(force: Boolean = false) = accountStatusStore.refresh(force)
    val connectionState get() = connection.connectionState
    fun observe(): Flow<List<SubscriptionEntity>> = db.subscriptionDao().observe()
    private fun hash(value: String) = MessageDigest.getInstance("SHA-256").digest(value.toByteArray()).joinToString("") { "%02x".format(it) }
    private fun digest(p: ServerProfile) = hash(exporter.exportSingleProfile(p.copy(isLocked = false,
        collectionId = "", collectionName = "")))
    private fun url(value: String): HttpUrl = value.trim().toHttpUrl().also {
        require(it.isHttps && it.username.isEmpty() && it.password.isEmpty() && it.fragment == null) { "HTTPS_REQUIRED" }
    }
    fun sourceUrl(row: SubscriptionEntity): String = DeviceSecrets.open(row.sourceEnvelope, "subscription:${row.id}")
    fun host(row: SubscriptionEntity): String = runCatching {
        val address = sourceUrl(row)
        if (PublicProviders.hidesAddress(row.id, address)) "" else url(address).host
    }.getOrDefault(if (row.id.startsWith("public:")) "" else "—")
    suspend fun findSource(address: String): SubscriptionEntity? = withContext(Dispatchers.IO) {
        val normalized = PublicProviders.canonical(url(address).toString())
        db.subscriptionDao().all().firstOrNull { runCatching { PublicProviders.canonical(url(sourceUrl(it)).toString()) == normalized }.getOrDefault(false) }
    }
    internal data class Download(val code: Int, val location: String?, val text: String,
        val serverTime: Long = 0, val receivedAt: Long = 0, val userInfo: String? = null, val title: String? = null,
        val signedTrust: SignedSubscriptionTrust.Wire? = null)
    internal suspend fun fetchAccountStatus(address: String): Download = fetchDocument(address, 65_536, true)
    internal suspend fun fetchSignedTrust(feed: String, anchor: SignedSubscriptionTrust.Anchor,
        previous: SignedSubscriptionTrust.Receipt? = null, selectedTransport: OkHttpClient? = null,
        now: java.time.Instant = java.time.Instant.now()): SignedSubscriptionTrust.Receipt {
        val target = SignedSubscriptionTrust.endpoint(feed, anchor)
        val document = fetchDocument(target, 262_144, false, selectedTransport, signedTrust = true)
        return SignedSubscriptionTrust.verify(target, anchor, requireNotNull(document.signedTrust),
            document.text, previous, now)
    }

    fun supportsSignedTrust(row: SubscriptionEntity): Boolean = row.id != RovunetFreeCatalog.sourceId &&
        (row.signedTrustState.isNotEmpty() || runCatching { SignedSubscriptionTrust.eligible(sourceUrl(row)) }.getOrDefault(false))

    internal suspend fun enrollSignedTrust(id: String, publicSetup: String, selectedTransport: OkHttpClient? = null) =
        withContext(Dispatchers.IO) {
            val row = db.subscriptionDao().get(id) ?: error("SOURCE_CHANGED")
            require(row.signedTrustState.isEmpty()) { "SOURCE_CHANGED" }
            val route = downloadRoute()
            val anchor = checkedTrust { SignedSubscriptionTrust.enrollment(publicSetup) }
            val receipt = checkedTrust { fetchSignedTrust(sourceUrl(row), anchor, selectedTransport = selectedTransport) }
            require(downloadRoute() == route) { "DISCONNECT_TO_UPDATE" }
            val bound = anchor.copy(account = receipt.scope[4], period = receipt.scope[5])
            val state = sealTrust(id, SignedSubscriptionTrust.Stored(bound, receipt))
            mutex.withLock {
                db.withTransaction {
                    require(db.subscriptionDao().get(id) == row) { "SOURCE_CHANGED" }
                    db.subscriptionDao().put(row.copy(signedTrustState = state))
                }
            }
        }

    private fun sealTrust(id: String, trust: SignedSubscriptionTrust.Stored): String =
        DeviceSecrets.seal(trust.encode(), "subscription-trust:$id")

    private suspend fun <T> checkedTrust(check: suspend () -> T): T = try {
        check()
    } catch (cancelled: CancellationException) {
        throw cancelled
    } catch (_: Exception) {
        error("UNTRUSTED_TRUST")
    }
    private fun downloadRoute() = connection.currentSessionId to connection.connectionState.value.isDisconnected
    private suspend fun downloadTransport(): OkHttpClient {
        val state = connection.connectionState.value
        return if (state is app.slipnet.domain.model.ConnectionState.Connected) {
            require(state.chainId <= 0) { "DISCONNECT_TO_UPDATE" }
            val endpoint = if (state.profile.tunnelType == app.slipnet.domain.model.TunnelType.XRAY)
                app.slipnet.tunnel.XrayBridge.activeEndpoint ?: error("DOWNLOAD_FAILED")
            else preferences.configuredSocksEndpoint()
            client.newBuilder().proxy(java.net.Proxy.NO_PROXY)
                .socketFactory(app.slipnet.core.ProxySocketFactory(endpoint))
                .dns(object : okhttp3.Dns {
                    override fun lookup(hostname: String): List<java.net.InetAddress> =
                        listOf(java.net.InetAddress.getByAddress(hostname, byteArrayOf(0, 0, 0, 1)))
                })
                .connectionPool(okhttp3.ConnectionPool(0, 1, TimeUnit.SECONDS))
                .retryOnConnectionFailure(false).build()
        } else {
            require(state.isDisconnected) { "DISCONNECT_TO_UPDATE" }
            client
        }
    }
    internal suspend fun fetchDocument(address: String, maxBytes: Int, account: Boolean,
        selectedTransport: OkHttpClient? = null, signedTrust: Boolean = false, exactUrl: Boolean = signedTrust): Download {
        var target = url(address)
        val initialTarget = target.toString()
        if (account) require(PrivateStatusPolicy.redirectAllowed(initialTarget, initialTarget)) { "UNTRUSTED_STATUS" }
        val fixedPublic = !account && PublicProviders.isDownloadEndpoint(initialTarget)
        val privateFeed = !account && PrivateStatusPolicy.endpoint(initialTarget) != null
        val baseTransport = selectedTransport ?: downloadTransport()
        val transport = if (exactUrl) baseTransport.newBuilder()
            .followRedirects(false).followSslRedirects(false).build() else baseTransport
        repeat(4) { redirect ->
            val result = suspendCancellableCoroutine<Download> { continuation ->
                val request = Request.Builder().url(target).header("Accept",
                    if (PublicProviders.isApiEndpoint(initialTarget)) "application/vnd.github.raw+json" else "application/json, text/plain")
                if (fixedPublic) request.header("User-Agent", "Rovunet-Android")
                val call = transport.newCall(request.build())
                continuation.invokeOnCancellation { call.cancel() }
                call.enqueue(object : Callback {
                    override fun onFailure(call: Call, e: java.io.IOException) {
                        if (continuation.isActive) continuation.resumeWithException(
                            if (fixedPublic) PublicDownloadException.io(e) else IllegalStateException("DOWNLOAD_FAILED"))
                    }
                    override fun onResponse(call: Call, response: Response) {
                        val result = runCatching { response.use {
                            if (fixedPublic && it.code in 300..399) throw PublicDownloadException(PublicDownloadException.Kind.REDIRECT)
                            if (signedTrust) require(it.code == 200) { "UNTRUSTED_TRUST" }
                            if (exactUrl && it.code in 300..399) error("DOWNLOAD_FAILED")
                            if (it.code in 300..399) Download(it.code, it.header("Location"), "")
                            else if (account && it.code == 404) Download(404, null, "")
                            else {
                                if (!it.isSuccessful && fixedPublic) throw PublicDownloadException.http(it.code)
                                require(it.isSuccessful) { "DOWNLOAD_FAILED" }
                                require(!it.header("Content-Type").orEmpty().contains("text/html", ignoreCase = true)) { "INVALID_FEED" }
                                val body = it.body ?: error("DOWNLOAD_FAILED")
                                require(body.contentLength() <= maxBytes) { "FEED_TOO_LARGE" }
                                val bytes = body.byteStream().use { input ->
                                    val out = java.io.ByteArrayOutputStream(); val buffer = ByteArray(8192)
                                    while (true) {
                                        if (!continuation.isActive) throw CancellationException()
                                        val n = input.read(buffer); if (n < 0) break
                                        require(out.size() + n <= maxBytes) { "FEED_TOO_LARGE" }
                                        out.write(buffer, 0, n)
                                    }
                                    out.toByteArray()
                                }
                                val serverTime = runCatching {
                                    java.time.ZonedDateTime.parse(it.header("Date"), java.time.format.DateTimeFormatter.RFC_1123_DATE_TIME).toInstant().toEpochMilli()
                                }.getOrDefault(0L)
                                val trust = if (signedTrust) SignedSubscriptionTrust.Wire(SignedSubscriptionTrust.digest(bytes),
                                    it.headers("Rovunet-Trust-Envelope").singleOrNull(),
                                    it.headers("Rovunet-Trust-Signature").singleOrNull()) else null
                                Download(it.code, null, bytes.toString(Charsets.UTF_8), serverTime, it.receivedResponseAtMillis,
                                    it.header("subscription-userinfo"), it.header("profile-title"), trust)
                            }
                        } }
                        if (continuation.isActive) continuation.resumeWith(result.recoverCatching {
                            if (fixedPublic && it is java.io.IOException) throw PublicDownloadException.io(it)
                            throw it
                        })
                    }
                })
            }
            if (result.code !in 300..399) return result
            require(redirect < 3) { "DOWNLOAD_FAILED" }
            val next = url(target.resolve(result.location ?: error("DOWNLOAD_FAILED"))?.toString() ?: error("DOWNLOAD_FAILED"))
            if (account) require(PrivateStatusPolicy.redirectAllowed(initialTarget, next.toString())) { "UNTRUSTED_STATUS" }
            if (privateFeed) require(PrivateStatusPolicy.feedRedirectAllowed(initialTarget, next.toString())) { "UNTRUSTED_FEED" }
            target = next
        }
        error("DOWNLOAD_FAILED")
    }
    suspend fun prepare(name: String, address: String, existingId: String? = null, auto: Boolean = false): SubscriptionPreview =
        prepareOnTransport(name, address, existingId, auto)

    internal suspend fun prepareOnTransport(name: String, address: String, existingId: String?, auto: Boolean,
        selectedTransport: OkHttpClient? = null): SubscriptionPreview = withContext(Dispatchers.IO) {
        if (existingId == RovunetFreeCatalog.sourceId) {
            require(app.slipnet.BuildConfig.ROVUNET_FREE_PREVIEW) { "SOURCE_CHANGED" }
            val saved = db.subscriptionDao().get(existingId) ?: error("SOURCE_CHANGED")
            require(sourceUrl(saved) == address) { "SOURCE_CHANGED" }
            return@withContext prepareRovunetFree(name, null, null, selectedTransport)
        }
        require(app.slipnet.BuildConfig.ROVUNET_FREE_PREVIEW || !PublicProviders.isRetiredRovunet(address)) { "SOURCE_CHANGED" }
        val route = downloadRoute()
        val transport = selectedTransport ?: downloadTransport()
        val preview = prepareUsing(name, address, existingId, auto) { target, limit ->
            val fixedPublic = PublicProviders.isDownloadEndpoint(target)
            if (fixedPublic) require(downloadRoute() == route) { "DISCONNECT_TO_UPDATE" }
            fetchDocument(target, limit, false, transport).also {
                if (fixedPublic) require(downloadRoute() == route) { "DISCONNECT_TO_UPDATE" }
            }
        }
        val source = preview.expectedSource
        if (source == null || source.signedTrustState.isEmpty()) return@withContext preview
        val stableAddress = sourceUrl(source)
        require(sourceUrl(preview.source) == stableAddress) { "UNTRUSTED_TRUST" }
        require(downloadRoute() == route) { "DISCONNECT_TO_UPDATE" }
        val (verified, pins) = checkedTrust {
            val stored = SignedSubscriptionTrust.Stored.decode(DeviceSecrets.open(source.signedTrustState, "subscription-trust:${source.id}"))
            val receipt = fetchSignedTrust(stableAddress, stored.anchor, stored.receipt, transport)
            sealTrust(source.id, stored.copy(receipt = receipt)) to SignedSubscriptionTrust.pins(receipt, java.time.Instant.now())
                .mapKeys { (id, _) -> hash("remote-id:$id") }
        }
        require(downloadRoute() == route) { "DISCONNECT_TO_UPDATE" }
        val unavailable = mutableSetOf<String>()
        val profiles = preview.profiles.map { (key, profile) ->
            if (profile.tunnelType != app.slipnet.domain.model.TunnelType.SLIPSTREAM &&
                profile.tunnelType != app.slipnet.domain.model.TunnelType.SLIPSTREAM_SSH) return@map key to profile
            val pin = pins[key]?.takeIf { it.domain.equals(profile.domain.trimEnd('.'), ignoreCase = true) }
            if (pin == null) {
                unavailable += key
                key to profile
            } else key to profile.copy(slipstreamCertificate = pin.pem)
        }
        preview.copy(profiles = profiles, verifiedTrustUpdate = verified, unavailableSignedProfiles = unavailable)
    }

    internal suspend fun prepareUsing(name: String, address: String, existingId: String?, auto: Boolean,
        download: suspend (String, Int) -> Download): SubscriptionPreview = withContext(Dispatchers.IO) {
        val resolvedId = existingId ?: findSource(address)?.id
        val initial = resolvedId?.let { db.subscriptionDao().get(it) ?: error("SOURCE_CHANGED") }
        val normalized = PublicProviders.canonical(url(address).toString())
        val public = initial?.id?.startsWith("public:") == true || PublicProviders.provider(normalized) != null
        val response = if (public) null else download(normalized, 2 * 1024 * 1024)
        val document = response?.text ?: PublicProviders.download(normalized) { target, limit -> download(target, limit).text }
        val resolvedName = SubscriptionMetadata.name(name, response?.title, url(address).host, initial?.name)
        val preview = prepareDocument(resolvedName, normalized, resolvedId, if (existingId == null && initial != null) initial.autoUpdate else auto, document, publicMode = public).copy(
            metadata = response?.let {
                DownloadMetadata(it.userInfo ?: SubscriptionPayload.usage(document), it.serverTime, it.receivedAt)
            })
        require(preview.expectedSource == initial) { "SOURCE_CHANGED" }
        preview
    }

    suspend fun preparePublic(name: String, address: String, updateExisting: Boolean = false): SubscriptionPreview = withContext(Dispatchers.IO) {
        require(app.slipnet.BuildConfig.ROVUNET_FREE_PREVIEW || !PublicProviders.isRetiredRovunet(address)) { "SOURCE_CHANGED" }
        val existing = findSource(address)
        require(existing?.id != RovunetFreeCatalog.sourceId) { "SOURCE_EXISTS" }
        require(existing == null || (updateExisting && PublicProviders.hidesAddress(existing.id, sourceUrl(existing)))) { "SOURCE_EXISTS" }
        val route = downloadRoute()
        val transport = downloadTransport()
        val document = PublicProviders.download(url(address).toString()) { target, limit ->
            require(downloadRoute() == route) { "DISCONNECT_TO_UPDATE" }
            fetchDocument(target, limit, false, transport).text.also {
                require(downloadRoute() == route) { "DISCONNECT_TO_UPDATE" }
            }
        }
        val preview = prepareDocument(existing?.name ?: name, address, existing?.id, false, document, publicMode = true)
        require(preview.expectedSource == existing) { "SOURCE_CHANGED" }
        preview
    }

    internal suspend fun hasRovunetFreeCatalog(): Boolean = db.subscriptionDao().get(RovunetFreeCatalog.sourceId) != null

    internal suspend fun savedRovunetFreeUsage(): List<FreeUsageReading> = withContext(Dispatchers.IO) {
        val id = RovunetFreeCatalog.sourceId
        val row = db.subscriptionDao().get(id) ?: return@withContext emptyList()
        runCatching { RovunetFreeCatalog.State.decode(DeviceSecrets.open(row.signedTrustState, "rovunet-free:$id")).usage }
            .getOrDefault(emptyList())
    }

    internal suspend fun prepareRovunetFree(name: String, address: String?, key: String?,
        selectedTransport: OkHttpClient? = null): SubscriptionPreview = withContext(Dispatchers.IO) {
        val route = downloadRoute()
        val transport = selectedTransport ?: downloadTransport()
        prepareRovunetFreeUsing(name, address, key) { target, limit ->
            require(downloadRoute() == route) { "DISCONNECT_TO_UPDATE" }
            val result = fetchDocument(target, limit, false, transport, exactUrl = true).text
            require(downloadRoute() == route) { "DISCONNECT_TO_UPDATE" }
            result
        }
    }

    /**
     * Free v2 flow from free/v2/CONTRACT.md:
     *   1. fetch catalog.json and catalog.sig
     *   2. verify the detached Ed25519 signature with the PINNED key before reading entries
     *   3. fetch each envelope separately, verify its exact SHA-256 and its AES-GCM tag
     *   4. hand only decrypted links to the existing URI parsers
     * A failure keeps the last verified, unexpired state and never touches user collections.
     */
    internal suspend fun prepareRovunetFreeUsing(name: String, address: String?, key: String?,
        fetch: suspend (String, Int) -> String): SubscriptionPreview = withContext(Dispatchers.IO) {
        require(app.slipnet.BuildConfig.ROVUNET_FREE_PREVIEW) { "ROVUNET_FREE_UNAVAILABLE" }
        val id = RovunetFreeCatalog.sourceId
        val saved = db.subscriptionDao().get(id)
        val origin: String
        val pinned: String
        val prior: RovunetFreeCatalog.State?
        try {
            require(saved == null || address == null && key == null) { "SOURCE_CHANGED" }
            val storedAddress = RovunetFreeCatalog.catalogAddress(saved?.let(::sourceUrl) ?: requireNotNull(address))
            val storedTrust = saved?.let { RovunetFreeCatalog.State.decode(DeviceSecrets.open(it.signedTrustState, "rovunet-free:$id")) }
            val buildAddress = app.slipnet.BuildConfig.ROVUNET_FREE_CATALOG_ADDRESS.trim()
            val buildKey = app.slipnet.BuildConfig.ROVUNET_FREE_CATALOG_PUBKEY_B64.trim()
            val rotating = storedAddress == RovunetFreeCatalog.legacyOfficialAddress &&
                storedTrust?.key == RovunetFreeCatalog.legacyOfficialKey &&
                buildAddress != storedAddress && buildAddress.isNotEmpty() &&
                buildKey != RovunetFreeCatalog.legacyOfficialKey && buildKey.isNotEmpty()
            origin = if (rotating) RovunetFreeCatalog.catalogAddress(buildAddress) else storedAddress
            prior = if (rotating) storedTrust?.let { it.copy(key = buildKey, digest = it.generatedAt.toString()) } else storedTrust
            // The quick path passes no key: the pinned key compiled into this build is
            // the trust anchor, exactly as the contract requires. A downloaded index can
            // never supply its own key.
            pinned = prior?.key
                ?: key?.trim()?.takeIf { it.isNotEmpty() }
                ?: buildKey.takeIf { it.isNotEmpty() }
                ?: error(RovunetFreeCatalog.UNVERIFIED)
            RovunetFreeCatalog.publicKeyBytes(pinned)
        } catch (_: Exception) {
            error(RovunetFreeCatalog.UNVERIFIED)
        }

        val catalogDocument = fetch(origin, RovunetFreeCatalog.maxCatalogBytes)
        val signatureAddress = origin.replace(Regex("catalog\\.json$"), "catalog.sig")
        val signatureDocument = fetch(signatureAddress, 4096)
        val catalog = try {
            RovunetFreeCatalog.verifyCatalog(catalogDocument, signatureDocument, pinned, prior)
        } catch (_: Exception) {
            error(RovunetFreeCatalog.UNVERIFIED)
        }

        // Exclude revoked entries before fetching envelopes.
        val base = origin.substringBeforeLast('/')
        val revoked = try {
            RovunetFreeCatalog.parseRevoked(fetch("$base/revoked.json", RovunetFreeCatalog.maxRevokedBytes))
        } catch (cancelled: CancellationException) {
            throw cancelled
        } catch (_: Exception) {
            error(RovunetFreeCatalog.UNVERIFIED)
        }

        val aesKey = runCatching { java.util.Base64.getDecoder().decode(app.slipnet.BuildConfig.ROVUNET_FREE_AES_KEY_B64.trim()) }
            .getOrNull()?.takeIf { it.size == 32 }
            ?: error(RovunetFreeCatalog.UNVERIFIED)

        val links = ArrayList<String>()
        val activeGroups = catalog.activeGroups(revoked)
        val signedGroups = catalog.activeGroups(emptySet())
        val usage = activeGroups.values.mapNotNull { it.first().usage }
        val active = activeGroups.values.shuffled().flatMap { it.shuffled() }
        for (entry in active) {
            val entryAddress = try {
                RovunetFreeCatalog.configAddress(origin.substringBeforeLast('/') + "/" + entry.path)
            } catch (_: Exception) {
                error(RovunetFreeCatalog.UNVERIFIED)
            }
            val envelope = try {
                fetch(entryAddress, RovunetFreeCatalog.maxEnvelopeBytes)
            } catch (cancelled: CancellationException) {
                throw cancelled
            } catch (_: Exception) {
                error(RovunetFreeCatalog.UNVERIFIED)
            }
            val link = try {
                RovunetFreeCatalog.decryptEntry(envelope, entry, aesKey)
            } catch (_: Exception) {
                error(RovunetFreeCatalog.UNVERIFIED)
            }
            links += link
        }
        // Only expiry or omission established by the signed index can clear all saved rows.
        val signedRetirement = saved != null && signedGroups.isEmpty()
        require(links.isNotEmpty() || signedRetirement) { "ROVUNET_FREE_UNAVAILABLE" }

        // Group-level selection: pick by donation first so a six-path donor is not
        // served six times more often than a single-path donor.
        val document = links.joinToString("\n")
        val preview = prepareDocument(saved?.name ?: name, origin, saved?.id, false, document,
            publicMode = true, newSourceId = id, verifiedEmpty = signedRetirement)
        require(preview.expectedSource == saved) { "SOURCE_CHANGED" }
        require(preview.unsupported == 0) { RovunetFreeCatalog.UNVERIFIED }
        
        preview.copy(verifiedFreeMembership = saved != null && activeGroups == signedGroups,
            freeUsage = usage, verifiedTrustUpdate = DeviceSecrets.seal(
            RovunetFreeCatalog.State(pinned, catalog.generatedAt,
                java.security.MessageDigest.getInstance("SHA-256").digest(catalogDocument.toByteArray(Charsets.UTF_8))
                    .joinToString("") { "%02x".format(it) }, usage).encode(),
            "rovunet-free:$id"
        ))
    }

    internal suspend fun prepareDocument(name: String, address: String, existingId: String?, auto: Boolean, document: String,
        publicMode: Boolean = false, newSourceId: String? = null, verifiedEmpty: Boolean = false): SubscriptionPreview = withContext(Dispatchers.IO) {
        require(name.length <= 120) { "NAME_REQUIRED" }
        val safeName = SubscriptionMetadata.name(name, null, url(address).host)
        val existing = existingId?.let { db.subscriptionDao().get(it) ?: error("SOURCE_CHANGED") }
        val public = publicMode || existing?.id?.startsWith("public:") == true || PublicProviders.provider(address) != null
        val id = existing?.id ?: newSourceId ?: (if (public) "public:" else "") + UUID.randomUUID().toString()
        val source = (existing ?: SubscriptionEntity(id, safeName, "")).copy(name = safeName,
            sourceEnvelope = DeviceSecrets.seal(PublicProviders.canonical(url(address).toString()), "subscription:$id"), autoUpdate = auto && !public)
        val publicResult = when {
            verifiedEmpty && public && existing?.id == RovunetFreeCatalog.sourceId && document.isEmpty() ->
                PublicFeed.Result(emptyList(), 0, 0, emptyList())
            public -> PublicFeed.parse(document, importer, connection.getDeviceId(), allowEmpty = true)
            else -> null
        }
        val importWarnings = linkedSetOf<String>()
        var unsupportedPanelItems = 0
        var skippedFeedLines = 0
        val legacyByCurrent = mutableMapOf<String, String>()
        val profiles = if (publicResult != null) publicResult.profiles.map { profile ->
            val stable = app.slipnet.domain.model.ProfileDuplicates.key(profile).copy(collectionId = "")
            hash(exporter.exportSingleProfile(stable)) to profile
        } else SubscriptionPayload.read(document, existing != null).flatMap { item ->
            val parsed = importer.parseAndImport(item.link, connection.getDeviceId())
            if (parsed is ImportResult.Error && SubscriptionPayload.unknownTransport(item)) {
                unsupportedPanelItems++
                return@flatMap emptyList()
            }
            require(parsed is ImportResult.Success && parsed.profiles.isNotEmpty()) { "INVALID_FEED" }
            require(item.key == null || parsed.profiles.size == 1) { "INVALID_FEED" }
            // A subscription may mix paths this build cannot run (OpenVPN, a plain
            // DNS resolver, ...). Import the readable ones and count the rest for the
            // review sheet instead of rejecting the whole feed.
            if (item.key == null) skippedFeedLines += parsed.warnings.count { it.startsWith("Line ") }
            importWarnings += parsed.warnings.filter { it == "REVIEW03_JSON_CONNECTIONS_ONLY" || it == "REVIEW03_JSON_UNSUPPORTED" }
            parsed.profiles.map { p ->
                val key = hash(item.key?.let { "remote-id:$it" } ?: SubscriptionIdentity.derived(p))
                if (item.key == null && p.tunnelType == app.slipnet.domain.model.TunnelType.VLESS)
                    legacyByCurrent[key] = hash(SubscriptionIdentity.legacy(p))
                key to p
            }
        }.let { incoming ->
            PanelOpenVpnCountry.applyTo(incoming, hash("remote-id:managed-openvpn-tcp"))
        }
        require(profiles.size in 0..(if (public) PublicFeed.MAX_ENTRIES else 1000) && profiles.map { it.first }.distinct().size == profiles.size) { "INVALID_FEED" }
        val supported = profiles.filterNot { it.second.isExpired }
        // A non-matching country filter narrows the presentation, not source membership.
        val supportedKeys = supported.map { it.first }.toSet()
        val old = JSONArray(existing?.membersJson ?: "[]")
        val previous = (0 until old.length()).map { old.getJSONObject(it) }.associateBy { it.getString("key") }
        val aliases = mutableMapOf<String, String>()
        val profilesByKey = profiles.toMap()
        for ((legacy, candidates) in legacyByCurrent.entries.groupBy { it.value }) {
            val saved = previous[legacy] ?: continue
            val eligible = candidates.filter { it.key !in previous }
            val target = eligible.singleOrNull() ?: run {
                val row = db.profileDao().getProfileById(saved.getLong("id"))
                val local = row?.let(mapper::toDomain)?.takeIf { !it.needsCredentials && it.collectionId == id }
                val key = local?.let { app.slipnet.domain.model.ProfileDuplicates.key(it).copy(collectionId = "") }
                eligible.singleOrNull { candidate -> profilesByKey[candidate.key]?.let {
                    app.slipnet.domain.model.ProfileDuplicates.key(it).copy(collectionId = "") == key
                } == true }
            }
            if (target != null) aliases[target.key] = legacy
        }
        aliases.keys.retainAll(supportedKeys)
        val incoming = supportedKeys + aliases.values
        val removed = (0 until old.length()).count { old.getJSONObject(it).getString("key") !in incoming }
        SubscriptionPreview(source, existing, supported, removed, publicResult?.unsupported ?: (unsupportedPanelItems + skippedFeedLines),
            publicResult?.duplicates ?: 0, publicResult?.stats.orEmpty(), importWarnings.toList(), aliases,
            authoritativeEmpty = existing != null && supported.isEmpty(),
            authoritativePublicMembership = PublicProviders.provider(address) != null &&
                publicResult != null && supported.isNotEmpty() && publicResult.stats.none { PublicFeed.Reason.FORMAT in it.reasons })
    }
    /** Pure additions do not acquire the native lifecycle lock or change an active owner. */
    suspend fun apply(preview: SubscriptionPreview, reviewedRemovals: Boolean = false) = withContext(Dispatchers.IO) {
        // Membership must be evaluated before applying a local country filter.
        val sourceKeys = if (preview.canReplaceMembership) preview.profiles.map { it.first }.toSet() else null
        // A country choice made for this source is part of the source, not a
        // one-off view: every later refresh keeps only those countries too.
        val allowed = app.slipnet.domain.model.CountryFacets.parseFilter(preview.source.countryFilter)
        val scoped = if (allowed.isEmpty()) preview else preview.copy(profiles = preview.profiles.filter { (_, profile) ->
            app.slipnet.domain.model.CountryFacets.codeOf(profile) in allowed
        })
        require(scoped.profiles.isNotEmpty() || preview.canApplyEmpty || sourceKeys?.isNotEmpty() == true) { "PUBLIC_FEED_EMPTY" }
        require(scoped.unsupported == 0 || scoped.reviewedUnsupported) { "REVIEW_REQUIRED" }
        mutex.withLock {
            if (scoped.expectedSource == null) {
                applyTransaction(scoped, addition = true)
            } else {
                app.slipnet.service.TunnelOperations.mutex.withLock {
                    require(connection.connectionState.value.isDisconnected && app.slipnet.service.TunnelOperations.owner == 0L) { "DISCONNECT_TO_UPDATE" }
                    applyTransaction(scoped, addition = false, sourceKeys = sourceKeys, reviewedRemovals = reviewedRemovals)
                }
            }
        }
    }

    private suspend fun applyTransaction(preview: SubscriptionPreview, addition: Boolean,
        sourceKeys: Set<String>? = null, reviewedRemovals: Boolean = false) = db.withTransaction {
        val current = db.subscriptionDao().get(preview.source.id)
        require(current == preview.expectedSource) { "SOURCE_CHANGED" }
        if (!current?.signedTrustState.isNullOrEmpty()) require(preview.verifiedTrustUpdate != null) { "UNTRUSTED_TRUST" }
        if (preview.source.id == RovunetFreeCatalog.sourceId) {
            require(app.slipnet.BuildConfig.ROVUNET_FREE_PREVIEW) { "SOURCE_CHANGED" }
            require(preview.verifiedTrustUpdate != null) { "ROVUNET_FREE_UNVERIFIED" }
        }
        val address = PublicProviders.canonical(url(sourceUrl(preview.source)).toString())
        require(db.subscriptionDao().all().none {
            it.id != preview.source.id && runCatching { PublicProviders.canonical(url(sourceUrl(it)).toString()) == address }.getOrDefault(false)
        }) { "SOURCE_EXISTS" }
        val old = JSONArray(current?.membersJson ?: "[]")
        val previous = (0 until old.length()).map { old.getJSONObject(it) }.associateBy { it.getString("key") }.toMutableMap()
        require(preview.legacyKeys.values.distinct().size == preview.legacyKeys.size) { "SOURCE_CHANGED" }
        preview.legacyKeys.forEach { (key, legacy) ->
            require(key !in previous) { "SOURCE_CHANGED" }
            val saved = previous.remove(legacy) ?: error("SOURCE_CHANGED")
            previous[key] = JSONObject(saved.toString()).put("key", key)
        }
        var localCollectionName: String? = null
        for (saved in previous.values) {
            val row = db.profileDao().getProfileById(saved.getLong("id"))
            if (row != null && row.collectionId == preview.source.id && row.collectionName.isNotBlank()) {
                localCollectionName = row.collectionName; break
            }
        }
        val resolvedName = if (current != null && preview.source.name == current.name)
            localCollectionName ?: preview.source.name else preview.source.name
        val members = JSONArray()
        preview.profiles.forEach { (key, remote) ->
            require(addition || connection.connectionState.value.isDisconnected) { "DISCONNECT_TO_UPDATE" }
            val saved = previous[key]
            if (key in preview.unavailableSignedProfiles) {
                if (saved != null) members.put(saved)
                return@forEach
            }
            val row = saved?.let { db.profileDao().getProfileById(it.getLong("id")) }
            if (saved != null && row == null) {
                // The user removed this card. Keep its remote key even across future snapshots.
                members.put(saved)
                return@forEach
            }
            val local = row?.let(mapper::toDomain)
            // A locally edited/locked row is retained in full, never silently overwritten.
            // The digest covers the exported link, so a new export format changes it for
            // every row: only a digest from the current format proves a local edit.
            val storedDigest = saved?.optString("digest").orEmpty()
            val sameFormat = saved != null && saved.optString("v") == ConfigExporter.VERSION
            if (local != null && (local.needsCredentials || local.collectionId != preview.source.id || local.isLocked ||
                    (sameFormat && digest(local) != storedDigest))) {
                if (local.collectionId == preview.source.id) db.profileDao().updateMembership(local.id, local.collectionId, resolvedName)
                members.put(saved)
            } else {
                val profile = remote.copy(id = row?.id ?: 0, collectionId = preview.source.id,
                    collectionName = resolvedName, isActive = local?.isActive ?: false,
                    isPinned = local?.isPinned ?: false, sortOrder = local?.sortOrder ?: 0,
                    createdAt = local?.createdAt ?: remote.createdAt)
                val newDigest = digest(profile)
                val id = if (row == null) db.profileDao().insertProfile(mapper.toEntity(profile))
                    else {
                        if (local != null && digest(local) == newDigest) {
                            if (row.collectionId != profile.collectionId || row.collectionName != profile.collectionName)
                                db.profileDao().updateMembership(row.id, profile.collectionId, profile.collectionName)
                        } else db.profileDao().updateProfile(mapper.toEntity(profile))
                        row.id
                    }
                members.put(JSONObject().put("key", key).put("id", id).put("digest", newDigest).put("v", ConfigExporter.VERSION))
            }
        }
        val incoming = preview.profiles.map { it.first }.toSet()
        val canReplace = sourceKeys != null && current != null &&
            (reviewedRemovals || PublicProviders.canonical(sourceUrl(current)) == address)
        val referenced = if (canReplace || preview.canAutoApplyFree) db.profileDao().chainSnapshots().flatMap { chain ->
            val ids = JSONArray(chain.profileIdsJson)
            (0 until ids.length()).map { ids.getLong(it) }
        }.toSet() else emptySet()
        // Only a valid snapshot may retire unchanged rows missing from this source.
        previous.filterKeys { it !in incoming }.forEach { (key, saved) ->
            require(connection.connectionState.value.isDisconnected) { "DISCONNECT_TO_UPDATE" }
            val row = db.profileDao().getProfileById(saved.getLong("id"))
            if (row == null || (!canReplace && !preview.canAutoApplyFree) || key in sourceKeys.orEmpty()) {
                members.put(saved)
            } else if (row.collectionId == preview.source.id) {
                val local = mapper.toDomain(row)
                val removable = saved.optString("v") == ConfigExporter.VERSION || preview.canAutoApplyFree
                if (removable && row.id !in referenced && !local.needsCredentials && !local.isLocked &&
                    !local.isPinned && digest(local) == saved.getString("digest")) {
                    db.profileDao().deleteProfile(row.id)
                } else {
                    val suffix = app.slipnet.presentation.theme.RovunetStrings.localizedContext(context)
                        .getString(app.slipnet.R.string.subscription_retained)
                    db.profileDao().updateMembership(row.id, preview.source.id + ":retained", resolvedName + " · " + suffix)
                }
            }
        }
        db.subscriptionDao().put(preview.source.copy(name = resolvedName, membersJson = members.toString(),
            lastSuccess = System.currentTimeMillis(), lastError = "",
            signedTrustState = preview.verifiedTrustUpdate ?: current?.signedTrustState.orEmpty()))
        if (!preview.source.id.startsWith("public:")) {
            val now = System.currentTimeMillis()
            val info = preview.metadata
            val usage = info?.userInfo?.let { runCatching { SubscriptionMetadata.usage(it, info.serverTime.takeIf { t -> t > 0 } ?: now) }.getOrNull() }
            val key = hash(url(sourceUrl(preview.source)).toString())
            val advisory = db.accountStatusDao().get(preview.source.id)?.takeIf { it.sourceFingerprint == key }
            // This advisory-only table must never write private payload/receipt/high-water.
            db.accountStatusDao().put(if (usage == null && advisory != null) advisory.copy(error = "UNAVAILABLE") else
                AccountStatusEntity(preview.source.id, key, usage?.toString().orEmpty(), now,
                    android.os.SystemClock.elapsedRealtime(), info?.serverTime?.takeIf { it > 0 } ?: now,
                    if (usage == null) "UNAVAILABLE" else ""))
        }
    }
    suspend fun refresh(id: String) {
        if (!app.slipnet.BuildConfig.ROVUNET_FREE_PREVIEW && id == RovunetFreeCatalog.sourceId) return
        val row = db.subscriptionDao().get(id) ?: return
        try {
            val preview = prepare(row.name, sourceUrl(row), row.id, row.autoUpdate)
            // This source was accepted before; entries it cannot run are counted and skipped,
            // never applied, so a refresh does not need the review sheet again.
            apply(preview.copy(reviewedUnsupported = true))
        }
        catch (e: CancellationException) { throw e }
        catch (e: Exception) {
            val code = e.message?.takeIf { it in setOf("REVIEW_REQUIRED", "DISCONNECT_TO_UPDATE", "INVALID_FEED", "UNSUPPORTED_FEED", "HTTPS_REQUIRED", "FEED_TOO_LARGE", "UNTRUSTED_TRUST") } ?: "DOWNLOAD_FAILED"
            mutex.withLock { db.subscriptionDao().get(id)?.takeIf { it == row }?.let { db.subscriptionDao().put(it.copy(lastError = code)) } }
            throw IllegalStateException(code)
        }
    }
    suspend fun detach(id: String) = withContext(Dispatchers.IO) {
        mutex.withLock {
            app.slipnet.service.TunnelOperations.mutex.withLock {
                require(connection.connectionState.value.isDisconnected) { "DISCONNECT_TO_UPDATE" }
                db.withTransaction {
                    db.profileDao().subscriptionProfiles(listOf(id, "$id:retained")).forEach {
                        db.profileDao().deleteProfile(it.id)
                    }
                    db.subscriptionDao().delete(id)
                }
            }
        }
    }

    private suspend fun retireOfficialFree() = withContext(Dispatchers.IO) {
        if (app.slipnet.BuildConfig.ROVUNET_FREE_PREVIEW) return@withContext
        val id = RovunetFreeCatalog.sourceId
        mutex.withLock {
            app.slipnet.service.TunnelOperations.mutex.withLock retirement@{
                if (!connection.connectionState.value.isDisconnected) return@retirement
                db.withTransaction {
                    val idsToRemove = db.subscriptionDao().all().filter { row ->
                        row.id == id || runCatching { PublicProviders.isRetiredRovunet(sourceUrl(row)) }.getOrDefault(false)
                    }.map { it.id }.toSet() + id
                    val referenced = db.profileDao().chainSnapshots().flatMap { chain ->
                        val ids = JSONArray(chain.profileIdsJson)
                        List(ids.length()) { ids.getLong(it) }
                    }.toSet()
                    for (source in idsToRemove) {
                        val profiles = db.profileDao().subscriptionProfiles(listOf(source, "$source:retained"))
                        for (profile in profiles) {
                            if (profile.id in referenced) {
                                // Retire the linked credential without breaking the chain record.
                                if (profile.expirationDate != 1L) db.profileDao().updateProfile(profile.copy(expirationDate = 1L))
                            } else db.profileDao().deleteProfileRow(profile.id)
                        }
                        db.subscriptionDao().delete(source)
                    }
                }
            }
        }
    }
    suspend fun setAutomatic(id: String, enabled: Boolean) = mutex.withLock {
        db.subscriptionDao().get(id)?.let { db.subscriptionDao().put(it.copy(autoUpdate = enabled && !PublicProviders.hidesAddress(id, sourceUrl(it)))) }
    }
    suspend fun refreshAutomatic(onOpen: Boolean = false) {
        if (!connection.connectionState.value.isDisconnected || !refreshCycle.tryLock()) return
        try {
            retireOfficialFree()
            db.subscriptionDao().all().filter { it.id != RovunetFreeCatalog.sourceId && (onOpen || it.autoUpdate) }
                .forEach { row ->
                    if (!connection.connectionState.value.isDisconnected) return
                    try { refresh(row.id) } catch (e: CancellationException) { throw e }
                    catch (_: Exception) { /* The source retains its last valid snapshot. */ }
                }
        } finally { refreshCycle.unlock() }
    }
}
