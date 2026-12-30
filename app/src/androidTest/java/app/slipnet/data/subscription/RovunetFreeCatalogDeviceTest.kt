package app.slipnet.data.subscription

import androidx.room.Room
import androidx.test.platform.app.InstrumentationRegistry
import app.slipnet.data.local.DeviceSecrets
import app.slipnet.data.local.database.SlipNetDatabase
import java.security.MessageDigest
import java.security.SecureRandom
import java.time.Instant
import java.time.temporal.ChronoUnit
import java.util.Base64
import javax.crypto.Cipher
import javax.crypto.spec.GCMParameterSpec
import javax.crypto.spec.SecretKeySpec
import kotlinx.coroutines.runBlocking
import org.bouncycastle.crypto.params.Ed25519PrivateKeyParameters
import org.bouncycastle.crypto.signers.Ed25519Signer
import org.bouncycastle.crypto.util.SubjectPublicKeyInfoFactory
import org.json.JSONArray
import org.json.JSONObject
import org.junit.Assert.*
import org.junit.Test

class RovunetFreeCatalogDeviceTest {
    private val source = "https://raw.githubusercontent.com/msVPNco/rovunet-app/synthetic-free/free/v2/catalog.json"
    private val base = source.substringBeforeLast('/')
    private val profile1 = "vless://00000000-0000-4000-8000-000000000001@example.invalid:443?security=tls&type=tcp#One"
    private val profile2 = "vless://00000000-0000-4000-8000-000000000002@example.invalid:443?security=tls&type=tcp#Two"
    private val privateKey = Ed25519PrivateKeyParameters(SecureRandom())
    private val publicKey = Base64.getEncoder().encodeToString(
        SubjectPublicKeyInfoFactory.createSubjectPublicKeyInfo(privateKey.generatePublicKey()).encoded)
    private val aesKey = ByteArray(32) { it.toByte() }
    private val now = Instant.now().truncatedTo(ChronoUnit.SECONDS)
    private fun b64(value: ByteArray) = Base64.getEncoder().encodeToString(value)
    private fun id(number: Int) = "%032x".format(number)
    private fun fixture(sequence: Long, profiles: Map<Int, String>, revoked: List<String> = emptyList(),
        created: Instant = now.minusSeconds(120), noExpiry: Boolean = false): Map<String, String> {
        val documents = mutableMapOf<String, String>()
        val entries = JSONArray()
        val expires = if (noExpiry) null else created.plusSeconds(30L * 24 * 3600)
        profiles.toSortedMap().forEach { (number, link) ->
            val itemId = id(number)
            val donationId = id(100 + number)
            val keyId = "synthetic-test"
            val metadata = JSONObject().put("id", itemId).put("donation_id", donationId)
                .put("created_at", created.toString()).put("expires_at", expires?.toString() ?: JSONObject.NULL)
                .put("quota_gib", 50).put("key_id", keyId)
            val nonce = ByteArray(12).also { SecureRandom().nextBytes(it) }
            val cipher = Cipher.getInstance("AES/GCM/NoPadding")
            cipher.init(Cipher.ENCRYPT_MODE, SecretKeySpec(aesKey, "AES"), GCMParameterSpec(128, nonce))
            cipher.updateAAD(listOf("rovunet-free-v2", itemId, donationId, created, expires?.toString() ?: "", keyId)
                .joinToString("|").toByteArray(Charsets.UTF_8))
            val envelope = JSONObject(metadata.toString()).put("version", 2).put("algorithm", "AES-256-GCM")
                .put("nonce", b64(nonce))
                .put("ciphertext", b64(cipher.doFinal(JSONObject().put("link", link).toString().toByteArray(Charsets.UTF_8))))
                .toString() + "\n"
            val path = "configs/$itemId.json"
            documents["$base/$path"] = envelope
            val digest = MessageDigest.getInstance("SHA-256").digest(envelope.toByteArray(Charsets.UTF_8))
                .joinToString("") { "%02x".format(it) }
            entries.put(metadata.put("path", path).put("sha256", digest))
        }
        val catalog = JSONObject().put("version", 2).put("generated_at", now.minusSeconds(60 - sequence).toString())
            .put("entries", entries).toString() + "\n"
        val bytes = catalog.toByteArray(Charsets.UTF_8)
        val signer = Ed25519Signer()
        signer.init(true, privateKey)
        signer.update(bytes, 0, bytes.size)
        documents[source] = catalog
        documents["$base/catalog.sig"] = b64(signer.generateSignature()) + "\n"
        documents["$base/revoked.json"] = JSONArray(revoked).toString() + "\n"
        return documents
    }

    @Test fun signedCatalogRefreshKeepsIdentityAndRejectsUntrustedUpdates() = runBlocking<Unit> {
        val context = InstrumentationRegistry.getInstrumentation().targetContext
        val db = Room.inMemoryDatabaseBuilder(context, SlipNetDatabase::class.java).build()
        try {
            val repo = StatusReviewHarness.repository(context, db)
            assertFalse(repo.hasRovunetFreeCatalog())
            val requests = mutableListOf<String>()
            suspend fun load(documents: Map<String, String>, address: String? = null, key: String? = null) =
                repo.prepareRovunetFreeUsing("Rovunet Free", address, key) { url, maxBytes ->
                    requests += url
                    val value = requireNotNull(documents[url]) { "Unexpected fixture URL" }
                    assertTrue(value.toByteArray(Charsets.UTF_8).size <= maxBytes)
                    assertEquals(when {
                        url == source -> RovunetFreeCatalog.maxCatalogBytes
                        url.endsWith("/catalog.sig") -> 4096
                        url.endsWith("/revoked.json") -> RovunetFreeCatalog.maxRevokedBytes
                        else -> RovunetFreeCatalog.maxEnvelopeBytes
                    }, maxBytes)
                    value
                }
            val first = fixture(1, mapOf(1 to profile1))
            for (badAddress in listOf(source.replace("msVPNco", "somebody"),
                source.replace("/rovunet-app/", "/../somebody/another/"), "$source?mirror")) {
                assertEquals(RovunetFreeCatalog.UNVERIFIED,
                    runCatching { load(first, badAddress, publicKey) }.exceptionOrNull()?.message)
            }
            assertTrue(requests.isEmpty())
            val preview = load(first, source, publicKey)
            assertEquals(1, preview.profiles.size)
            assertFalse(repo.hasRovunetFreeCatalog())
            repo.apply(preview)
            val sourceId = preview.source.id
            val old = requireNotNull(db.subscriptionDao().get(sourceId))
            assertEquals(RovunetFreeCatalog.sourceId, sourceId)
            assertEquals(source, repo.sourceUrl(old))
            val second = fixture(2, mapOf(2 to profile2))
            val refresh = load(second)
            assertEquals(1, refresh.removed)
            repo.apply(refresh)
            val stored = requireNotNull(db.subscriptionDao().get(sourceId))
            assertEquals(source, repo.sourceUrl(stored))
            assertNotEquals(old.membersJson, stored.membersJson)
            val badSig = second + ("$base/catalog.sig" to b64(ByteArray(64)))
            val envelopePath = "$base/configs/${id(2)}.json"
            val badEnvelope = fixture(3, mapOf(2 to profile2)).let { it + (envelopePath to (it.getValue(envelopePath) + " ")) }
            for (failure in listOf(first, badSig, fixture(2, mapOf(1 to profile1)), badEnvelope)) {
                assertEquals(RovunetFreeCatalog.UNVERIFIED,
                    runCatching { load(failure) }.exceptionOrNull()?.message)
                assertEquals(stored, db.subscriptionDao().get(sourceId))
            }
            assertEquals(0, load(second).removed)
            requests.clear()
            val revoked = fixture(4, mapOf(1 to profile1, 2 to profile2), listOf(id(101)))
            val revocation = load(revoked)
            assertEquals(1, revocation.profiles.size)
            assertFalse(requests.contains("$base/configs/${id(1)}.json"))
            repo.apply(revocation)
            assertTrue(repo.hasRovunetFreeCatalog())
            assertEquals(source, repo.sourceUrl(requireNotNull(db.subscriptionDao().get(sourceId))))
            val quotaOnly = fixture(5, mapOf(1 to profile1), created = now.minusSeconds(90L * 24 * 3600), noExpiry = true)
            assertEquals(1, load(quotaOnly).profiles.size)
            repo.apply(load(quotaOnly))
            val active = requireNotNull(db.subscriptionDao().get(sourceId))
            val profileId = JSONArray(active.membersJson).getJSONObject(0).getLong("id")
            requests.clear()
            val expired = fixture(6, mapOf(1 to profile1), created = now.minusSeconds(31L * 24 * 3600))
            val retirement = load(expired)
            assertTrue(retirement.canApplyEmptyFree)
            assertEquals(1, retirement.removed)
            assertFalse(requests.any { "/configs/" in it })
            repo.apply(retirement)
            assertEquals("[]", requireNotNull(db.subscriptionDao().get(sourceId)).membersJson)
            assertEquals(null, db.profileDao().getProfileById(profileId))
        } finally {
            db.close()
        }
    }

    @Test fun automaticRefreshRetiresSavedOfficialFreeWithoutTouchingOtherSubscriptions() = runBlocking<Unit> {
        val context = InstrumentationRegistry.getInstrumentation().targetContext
        val db = Room.inMemoryDatabaseBuilder(context, SlipNetDatabase::class.java).build()
        try {
            val repo = StatusReviewHarness.repository(context, db)
            val documents = fixture(1, mapOf(1 to profile1))
            val retired = repo.prepareRovunetFreeUsing("Rovunet Free", source, publicKey) { address, _ ->
                documents.getValue(address)
            }
            repo.apply(retired)
            val retiredId = retired.source.id
            val oldProfiles = db.profileDao().subscriptionProfiles(listOf(retiredId))
            assertEquals(1, oldProfiles.size)
            val legacyId = "legacy-free-alias"
            val legacyAddress = PublicProviders.legacyRovunetFreeAddress
            db.subscriptionDao().put(SubscriptionEntity(legacyId, "Legacy Free",
                DeviceSecrets.seal(legacyAddress, "subscription:$legacyId"), autoUpdate = true))

            val regular = repo.prepareDocument("Private", "https://example.invalid/subscription", null, false, profile2)
            repo.apply(regular)
            val privateId = regular.source.id
            val privateSource = requireNotNull(db.subscriptionDao().get(privateId))
            val privateProfiles = db.profileDao().subscriptionProfiles(listOf(privateId))
            assertEquals(1, privateProfiles.size)

            assertEquals("SOURCE_CHANGED", runCatching { repo.preparePublic("Free", legacyAddress) }.exceptionOrNull()?.message)
            assertEquals("SOURCE_CHANGED", runCatching { repo.prepare("Free", source, retiredId) }.exceptionOrNull()?.message)
            repeat(2) { repo.refreshAutomatic() }

            assertNull(db.subscriptionDao().get(retiredId))
            assertNull(db.subscriptionDao().get(legacyId))
            assertTrue(db.profileDao().subscriptionProfiles(listOf(retiredId, "$retiredId:retained")).isEmpty())
            assertEquals(privateSource, db.subscriptionDao().get(privateId))
            assertEquals(privateProfiles, db.profileDao().subscriptionProfiles(listOf(privateId)))
        } finally {
            db.close()
        }
    }
}
