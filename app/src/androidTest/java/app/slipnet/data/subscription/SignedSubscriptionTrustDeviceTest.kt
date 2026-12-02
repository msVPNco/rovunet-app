package app.slipnet.data.subscription

import android.util.Base64
import androidx.room.Room
import androidx.test.platform.app.InstrumentationRegistry
import java.io.File
import java.net.InetAddress
import java.security.KeyFactory
import java.security.KeyStore
import java.security.cert.CertificateFactory
import java.security.spec.PKCS8EncodedKeySpec
import java.time.Instant
import java.util.concurrent.Executors
import java.util.concurrent.atomic.AtomicReference
import javax.net.ssl.KeyManagerFactory
import javax.net.ssl.SSLContext
import javax.net.ssl.TrustManagerFactory
import javax.net.ssl.X509TrustManager
import kotlinx.coroutines.runBlocking
import okhttp3.OkHttpClient
import org.json.JSONObject
import org.junit.Assert.*
import org.junit.Test

class SignedSubscriptionTrustDeviceTest {
    @Test fun reviewedPanelRefreshReplacesThePathsInTheSameAndroidCollection() = runBlocking<Unit> {
        val context = InstrumentationRegistry.getInstrumentation().targetContext
        val fixture = JSONObject(File(context.filesDir, "panel-signed-trust-fixture.json").readText())
        val feed = fixture.getString("feed")
        fun member(id: String) = SignedSubscriptionTrust.digest("remote-id:$id".toByteArray())
        val db = Room.inMemoryDatabaseBuilder(context, app.slipnet.data.local.database.SlipNetDatabase::class.java).build()
        try {
                val repo = StatusReviewHarness.repository(context, db)
                val first = repo.prepareDocument("Panel lab", feed, null, false, fixture.getJSONObject("old_feed").toString())
                repo.apply(first)
                val sourceId = first.source.id
                val next = repo.prepareDocument("Panel lab", feed, sourceId, false, fixture.getJSONObject("new_feed").toString())
                assertEquals(2, next.removed)
                repo.apply(next)
                val saved = requireNotNull(db.subscriptionDao().get(sourceId))
                val members = org.json.JSONArray(saved.membersJson)
                val keys = (0 until members.length()).map { members.getJSONObject(it).getString("key") }.toSet()
                assertEquals(feed, repo.sourceUrl(saved))
                assertTrue(member("ss2022-aes128") in keys && member("ss-aead-chacha20") in keys)
                assertFalse(member("wireguard") in keys || member("managed-tuic") in keys)
                assertTrue(member("managed-ss2022") in keys)
        } finally {
            db.close()
        }
    }

    @Test fun receivesRealPanelSignatureOverHttpsAndRejectsInvalidRefreshes() = exerciseWire(null)

    @Test fun storesTrustBeforeProcessRestart() = exerciseWire("before")

    @Test fun rejectsOldTrustAfterProcessRestart() = exerciseWire("after")

    private fun exerciseWire(phase: String?) = runBlocking<Unit> {
        val context = InstrumentationRegistry.getInstrumentation().targetContext
        val fixture = JSONObject(File(context.filesDir, "panel-signed-trust-fixture.json").readText())
        fun bytes(value: JSONObject, name: String) = Base64.decode(value.getString(name), Base64.DEFAULT)
        val identity = fixture.getJSONObject("anchor")
        val anchor = SignedSubscriptionTrust.Anchor(identity.getString("origin"), identity.getString("server_id"),
            fixture.getString("account"), fixture.getString("period"), identity.getString("spki"))
        val feed = fixture.getString("feed")
        val case = AtomicReference("first")
        val cert = CertificateFactory.getInstance("X.509")
            .generateCertificate(bytes(fixture, "certificate").inputStream())
        val key = KeyFactory.getInstance(cert.publicKey.algorithm)
            .generatePrivate(PKCS8EncodedKeySpec(bytes(fixture, "tls_test_key")))
        val password = "fixture".toCharArray()
        val store = KeyStore.getInstance("PKCS12").apply {
            load(null)
            setKeyEntry("fixture", key, password, arrayOf(cert))
        }
        val keys = KeyManagerFactory.getInstance(KeyManagerFactory.getDefaultAlgorithm()).apply { init(store, password) }
        val trustStore = KeyStore.getInstance(KeyStore.getDefaultType()).apply {
            load(null)
            setCertificateEntry("fixture", cert)
        }
        val trust = TrustManagerFactory.getInstance(TrustManagerFactory.getDefaultAlgorithm()).apply { init(trustStore) }
        val server = SSLContext.getInstance("TLS").apply { init(keys.keyManagers, null, null) }
        val clientContext = SSLContext.getInstance("TLS").apply { init(null, trust.trustManagers, null) }
        val client = OkHttpClient.Builder().sslSocketFactory(clientContext.socketFactory,
            trust.trustManagers.filterIsInstance<X509TrustManager>().single())
            .followRedirects(false).followSslRedirects(false).build()
        val workers = Executors.newSingleThreadExecutor()
        val target = SignedSubscriptionTrust.endpoint(feed, anchor)
        val path = java.net.URI(target).rawPath
        val legacy = feed.replace("/v2/sub/", "/sub/")
        val feedPath = java.net.URI(legacy).rawPath
        val listener = server.serverSocketFactory.createServerSocket(fixture.getInt("port"), 4,
            InetAddress.getByName(fixture.getString("host")))
        try {
            workers.submit {
                while (!listener.isClosed) {
                    val socket = try { listener.accept() } catch (_: java.io.IOException) { break }
                    socket.use {
                        it.soTimeout = 5000
                        val input = it.getInputStream().bufferedReader(Charsets.US_ASCII)
                        val request = input.readLine()
                        while (!input.readLine().isNullOrEmpty()) Unit
                        val mode = case.get()
                        val wire = fixture.getJSONObject(if (mode == "second") "second" else "first")
                        val output = it.getOutputStream()
                        if (request == "GET $feedPath HTTP/1.1") {
                            val body = fixture.getJSONObject("new_feed").toString().toByteArray()
                            output.write("HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nContent-Length: ${body.size}\r\nConnection: close\r\n\r\n".toByteArray())
                            output.write(body)
                        } else if (mode == "redirect") {
                            output.write("HTTP/1.1 302 Found\r\nLocation: /different\r\nContent-Length: 0\r\nConnection: close\r\n\r\n".toByteArray())
                        } else {
                            val body = if (mode == "tampered") "{}".toByteArray() else bytes(wire, "body")
                            val signature = wire.getString("signature")
                            val headers = buildString {
                                append(if (request == "GET $path HTTP/1.1") "HTTP/1.1 200 OK" else "HTTP/1.1 404 Not Found")
                                append("\r\nContent-Type: application/json\r\nContent-Length: ${body.size}\r\nConnection: close\r\n")
                                if (mode != "unsigned") {
                                    append("Rovunet-Trust-Envelope: ${wire.getString("envelope")}\r\n")
                                    append("Rovunet-Trust-Signature: ")
                                    append(if (mode == "bad-signature") (if (signature[0] == 'A') 'B' else 'A') + signature.drop(1) else signature)
                                    append("\r\n")
                                }
                                append("\r\n")
                            }
                            output.write(headers.toByteArray())
                            output.write(body)
                        }
                        output.flush()
                    }
                }
            }
            if (phase != null) {
                val run = requireNotNull(InstrumentationRegistry.getArguments().getString("trustRun"))
                require(run.matches(Regex("[a-z0-9-]{1,64}")))
                val marker = File(context.filesDir, "$run.trust-process")
                val database = app.slipnet.data.local.database.SlipNetDatabase::class.java
                val db = Room.databaseBuilder(context, database, "$run-trust-test.db").build()
                try {
                    val repo = StatusReviewHarness.repository(context, db)
                    suspend fun refresh(id: String) =
                        repo.apply(repo.prepareOnTransport("Panel lab", legacy, id, false, client))
                    fun stored(row: SubscriptionEntity) = SignedSubscriptionTrust.Stored.decode(
                        app.slipnet.data.local.DeviceSecrets.open(row.signedTrustState, "subscription-trust:${row.id}"))
                    if (phase == "before") {
                        assertTrue(db.subscriptionDao().all().isEmpty())
                        val initial = repo.prepareOnTransport("Panel lab", legacy, null, false, client)
                        repo.apply(initial)
                        val id = initial.source.id
                        repo.enrollSignedTrust(id, identity.toString(), client)
                        assertEquals(1L, stored(requireNotNull(db.subscriptionDao().get(id))).receipt.revision)
                        case.set("second")
                        refresh(id)
                        val saved = requireNotNull(db.subscriptionDao().get(id))
                        assertEquals(2L, stored(saved).receipt.revision)
                        assertEquals(legacy, repo.sourceUrl(saved))
                        marker.writeText(android.os.Process.myPid().toString())
                    } else {
                        assertNotEquals(marker.readText().toInt(), android.os.Process.myPid())
                        val saved = db.subscriptionDao().all().single()
                        assertEquals(anchor, stored(saved).anchor)
                        assertEquals(2L, stored(saved).receipt.revision)
                        assertEquals(legacy, repo.sourceUrl(saved))
                        assertEquals("UNTRUSTED_TRUST", runCatching { refresh(saved.id) }.exceptionOrNull()?.message)
                        assertEquals(saved, db.subscriptionDao().get(saved.id))
                        case.set("unsigned")
                        assertEquals("UNTRUSTED_TRUST", runCatching { refresh(saved.id) }.exceptionOrNull()?.message)
                        assertEquals(saved, db.subscriptionDao().get(saved.id))
                        case.set("second")
                        refresh(saved.id)
                        val after = requireNotNull(db.subscriptionDao().get(saved.id))
                        assertEquals(2L, stored(after).receipt.revision)
                        assertEquals(legacy, repo.sourceUrl(after))
                        assertEquals(saved.membersJson, after.membersJson)
                    }
                } finally {
                    db.close()
                }
                return@runBlocking
            }
            val db = Room.inMemoryDatabaseBuilder(context, app.slipnet.data.local.database.SlipNetDatabase::class.java).build()
            try {
                    val repo = StatusReviewHarness.repository(context, db)
                    suspend fun read(previous: SignedSubscriptionTrust.Receipt? = null,
                        pinned: SignedSubscriptionTrust.Anchor = anchor, now: Instant = Instant.now()) =
                        repo.fetchSignedTrust(feed, pinned, previous, client, now)
                    val first = read()
                    assertEquals(1L, first.revision)
                    assertEquals(1, JSONObject(first.body).getJSONArray("items").length())
                    assertEquals(first, read(first))
                    for (mode in listOf("unsigned", "tampered", "bad-signature", "redirect")) {
                        case.set(mode)
                        assertTrue(mode, runCatching { read(first) }.isFailure)
                    }
                    case.set("second")
                    val second = read(first)
                    assertEquals(2L, second.revision)
                    assertEquals(0, JSONObject(second.body).getJSONArray("items").length())
                    case.set("first")
                    assertTrue("stale revision", runCatching { read(second) }.isFailure)
                    assertTrue("expired", runCatching { read(now = Instant.now().plusSeconds(3700)) }.isFailure)
                    assertTrue("wrong account", runCatching { read(pinned = anchor.copy(account = "f".repeat(32))) }.isFailure)
            } finally {
                db.close()
            }
        } finally {
            listener.close()
            workers.shutdownNow()
        }
    }
}
