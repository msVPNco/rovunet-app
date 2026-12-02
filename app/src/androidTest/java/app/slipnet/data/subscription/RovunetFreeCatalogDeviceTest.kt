package app.slipnet.data.subscription

import androidx.room.Room
import androidx.test.platform.app.InstrumentationRegistry
import app.slipnet.data.local.database.SlipNetDatabase
import java.security.SecureRandom
import java.time.Instant
import java.util.Base64
import kotlinx.coroutines.runBlocking
import org.bouncycastle.crypto.params.Ed25519PrivateKeyParameters
import org.bouncycastle.crypto.signers.Ed25519Signer
import org.bouncycastle.crypto.util.SubjectPublicKeyInfoFactory
import org.json.JSONObject
import org.junit.Assert.*
import org.junit.Test

class RovunetFreeCatalogDeviceTest {
    private val source = "https://raw.githubusercontent.com/msVPNco/rovunet-free/main/catalog.json"
    private val profile1 = "vless://00000000-0000-4000-8000-000000000001@example.invalid:443?security=tls&type=tcp#One"
    private val profile2 = "vless://00000000-0000-4000-8000-000000000002@example.invalid:443?security=tls&type=tcp#Two"
    private val privateKey = Ed25519PrivateKeyParameters(SecureRandom())
    private val publicKey = Base64.getEncoder().encodeToString(
        SubjectPublicKeyInfoFactory.createSubjectPublicKeyInfo(privateKey.generatePublicKey()).encoded)

    private fun catalog(sequence: Long, profiles: String, origin: String = source,
        issued: Instant = Instant.now().minusSeconds(60)): String {
        val manifest = JSONObject().put("version", 1).put("sequence", sequence.toString())
            .put("catalog_url", origin).put("issued_at", issued.toString())
            .put("expires_at", issued.plusSeconds(3600).toString()).put("profiles", profiles)
            .toString().toByteArray(Charsets.UTF_8)
        val domain = "rovunet:free-catalog:v1\u0000".toByteArray(Charsets.UTF_8)
        val signer = Ed25519Signer()
        signer.init(true, privateKey)
        signer.update(domain, 0, domain.size)
        signer.update(manifest, 0, manifest.size)
        val base = Base64.getUrlEncoder().withoutPadding()
        return JSONObject().put("manifest", base.encodeToString(manifest))
            .put("signature", base.encodeToString(signer.generateSignature())).toString()
    }

    @Test fun signedCatalogRefreshKeepsIdentityAndRejectsUntrustedUpdates() = runBlocking<Unit> {
        val context = InstrumentationRegistry.getInstrumentation().targetContext
        val db = Room.inMemoryDatabaseBuilder(context, SlipNetDatabase::class.java).build()
        try {
            val repo = StatusReviewHarness.repository(context, db)
            assertFalse(repo.hasRovunetFreeCatalog())
            var requests = 0
            suspend fun load(document: String, address: String? = null, key: String? = null) =
                repo.prepareRovunetFreeUsing("Rovunet Free", address, key) {
                    assertEquals(source, it)
                    requests++
                    document
                }
            val first = catalog(1, profile1)
            assertEquals("ROVUNET_FREE_UNVERIFIED",
                runCatching { load(first, source.replace("msVPNco", "somebody"), publicKey) }.exceptionOrNull()?.message)
            assertEquals("ROVUNET_FREE_UNVERIFIED", runCatching {
                load(first, source.replace("/rovunet-free/", "/../somebody/another/"), publicKey)
            }.exceptionOrNull()?.message)
            assertEquals(0, requests)
            val preview = load(first, source, publicKey)
            assertEquals(1, preview.profiles.size)
            assertFalse(repo.hasRovunetFreeCatalog())
            repo.apply(preview)
            val id = preview.source.id
            val old = requireNotNull(db.subscriptionDao().get(id))
            assertEquals(RovunetFreeCatalog.sourceId, id)
            assertEquals(source, repo.sourceUrl(old))
            val second = catalog(2, profile2)
            val refresh = load(second)
            assertEquals(1, refresh.removed)
            repo.apply(refresh)
            val stored = requireNotNull(db.subscriptionDao().get(id))
            assertEquals(source, repo.sourceUrl(stored))
            assertNotEquals(old.membersJson, stored.membersJson)
            val tampered = JSONObject(second).apply { put("signature", "A".repeat(86)) }.toString()
            for (failure in listOf(first, tampered, catalog(2, profile1), catalog(3, profile1, "$source?mirror"),
                catalog(3, profile1, issued = Instant.now().minusSeconds(7200)))) {
                assertEquals("ROVUNET_FREE_UNVERIFIED", runCatching { load(failure) }.exceptionOrNull()?.message)
                assertEquals(stored, db.subscriptionDao().get(id))
            }
            assertEquals(0, load(second).removed)
        } finally {
            db.close()
        }
    }
}
