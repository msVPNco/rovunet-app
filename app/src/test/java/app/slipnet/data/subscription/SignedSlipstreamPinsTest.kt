package app.slipnet.data.subscription

import app.slipnet.domain.model.SlipstreamIdentity
import java.security.cert.X509Certificate
import org.json.JSONArray
import org.json.JSONObject
import org.junit.Assert.assertEquals
import org.junit.Test

class SignedSlipstreamPinsTest {
    @Test
    fun acceptsTheHealthyPinWhenTheOtherFingerprintIsWrong() {
        val pem = checkNotNull(javaClass.getResource("/slipstream-public.pem")).readText()
        val cert = SlipstreamIdentity.certificate(pem) as X509Certificate
        val now = cert.notBefore.toInstant().plusSeconds(1)
        val server = "a".repeat(32)
        val account = "b".repeat(32)
        val period = "c".repeat(32)
        val fingerprint = SignedSubscriptionTrust.digest(cert.encoded)
        fun item(id: String, hash: String) = JSONObject().put("profile_id", id)
            .put("transport", "slipstream").put("domain", "$id.example.org")
            .put("certificate_pem", pem).put("certificate_sha256", hash)
            .put("not_after", cert.notAfter.toInstant().toString())

        for ((healthy, broken) in listOf("socks" to "ssh", "ssh" to "socks")) {
            val body = JSONObject().put("version", 1).put("server_id", server)
                .put("account_id", account).put("period_id", period).put("items",
                    JSONArray().put(item(broken, "0".repeat(64))).put(item(healthy, fingerprint)))
            val receipt = SignedSubscriptionTrust.Receipt(
                listOf("key", "origin", "target", server, account, period), 1, "digest", body.toString())
            assertEquals(mapOf(healthy to SignedSubscriptionTrust.Pin("$healthy.example.org", pem)),
                SignedSubscriptionTrust.pins(receipt, now))
        }
    }
}
