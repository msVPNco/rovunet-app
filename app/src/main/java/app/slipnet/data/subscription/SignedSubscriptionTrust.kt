package app.slipnet.data.subscription

import android.util.Base64
import java.net.URI
import java.security.MessageDigest
import java.time.Instant
import org.bouncycastle.crypto.params.Ed25519PublicKeyParameters
import org.bouncycastle.crypto.signers.Ed25519Signer
import org.json.JSONObject

internal object SignedSubscriptionTrust {
    data class Anchor(val origin: String, val server: String, val account: String, val period: String, val spki: String)
    data class Wire(val bodySha256: String, val envelope: String?, val signature: String?)
    data class Receipt(val scope: List<String>, val revision: Long, val bodySha256: String, val body: String)
    data class Stored(val anchor: Anchor, val receipt: Receipt) {
        fun encode(): String = JSONObject().put("origin", anchor.origin).put("server", anchor.server)
            .put("account", anchor.account).put("period", anchor.period).put("spki", anchor.spki)
            .put("scope", org.json.JSONArray(receipt.scope)).put("revision", receipt.revision)
            .put("hash", receipt.bodySha256).toString()

        companion object {
            fun decode(text: String): Stored {
                val json = JSONObject(text)
                val scope = json.getJSONArray("scope")
                require(scope.length() == 6) { "UNTRUSTED_TRUST" }
                return Stored(Anchor(json.getString("origin"), json.getString("server"), json.getString("account"),
                    json.getString("period"), json.getString("spki")),
                    Receipt(List(scope.length()) { scope.getString(it) }, json.getLong("revision"), json.getString("hash"), ""))
            }
        }
    }

    private val feedPath = Regex("^/(?:v2/)?sub/([0-9a-f]{32})(?:\\.windows)?\\.json$")
    private val id = Regex("[0-9a-f]{32}")
    private val derPrefix = byteArrayOf(0x30, 0x2a, 0x30, 0x05, 0x06, 0x03, 0x2b, 0x65, 0x70, 0x03, 0x21, 0x00)
    private val context = "rovunet:slipstream-trust:v1\u0000".toByteArray()

    fun digest(bytes: ByteArray): String = MessageDigest.getInstance("SHA-256")
        .digest(bytes).joinToString("") { "%02x".format(it) }

    fun eligible(feed: String): Boolean = runCatching {
        PrivateStatusPolicy.endpoint(feed) != null && feedPath.matches(URI(feed).rawPath)
    }.getOrDefault(false)

    fun enrollment(document: String): Anchor {
        require(document.length in 1..4096) { "UNTRUSTED_TRUST" }
        val json = JSONObject(document)
        val spki = json.getString("spki")
        require(json.getString("key_id") == digest(publicKeyDer(spki))) { "UNTRUSTED_TRUST" }
        return Anchor(json.getString("origin"), json.getString("server_id"), "", "", spki)
    }

    fun endpoint(feed: String, anchor: Anchor): String {
        val uri = URI(feed)
        val token = feedPath.matchEntire(uri.rawPath)?.groupValues?.get(1)
        require(PrivateStatusPolicy.endpoint(feed) != null && token != null) { "UNTRUSTED_TRUST" }
        val origin = "https://${uri.rawAuthority.lowercase(java.util.Locale.ROOT)}"
        require(origin == anchor.origin && id.matches(anchor.server)) { "UNTRUSTED_TRUST" }
        // An explicitly enrolled legacy feed keeps its saved URL. Only its companion uses v2.
        return "$origin/v2/sub/$token.trust.json"
    }

    fun publicKeyDer(spki: String): ByteArray {
        require(spki.length == 60) { "UNTRUSTED_TRUST" }
        val der = Base64.decode(spki, Base64.DEFAULT)
        require(der.size == derPrefix.size + 32 && der.copyOf(derPrefix.size).contentEquals(derPrefix)) { "UNTRUSTED_TRUST" }
        return der
    }

    internal data class Pin(val domain: String, val pem: String)

    fun pins(receipt: Receipt, now: Instant): Map<String, Pin> {
        val document = JSONObject(receipt.body)
        require(document.getInt("version") == 1 && document.getString("server_id") == receipt.scope[3] &&
            document.getString("account_id") == receipt.scope[4] && document.getString("period_id") == receipt.scope[5]) {
            "UNTRUSTED_TRUST"
        }
        val items = document.getJSONArray("items")
        require(items.length() <= 512) { "UNTRUSTED_TRUST" }
        val seen = mutableSetOf<String>()
        val pins = mutableMapOf<String, Pin>()
        for (i in 0 until items.length()) {
            val item = items.getJSONObject(i)
            val profile = item.getString("profile_id")
            require(profile.isNotBlank() && seen.add(profile)) { "UNTRUSTED_TRUST" }
            val pin = runCatching {
                require(item.getString("transport") == "slipstream")
                val pem = item.getString("certificate_pem")
                val cert = app.slipnet.domain.model.SlipstreamIdentity.certificate(pem) as? java.security.cert.X509Certificate
                    ?: error("INVALID_SLIPSTREAM_CERTIFICATE")
                cert.checkValidity(java.util.Date.from(now))
                require(digest(cert.encoded) == item.getString("certificate_sha256") &&
                    cert.notAfter.toInstant() == Instant.parse(item.getString("not_after")))
                Pin(item.getString("domain").trimEnd('.'), pem)
            }.getOrNull()
            if (pin != null) pins[profile] = pin
        }
        return pins
    }

    fun verify(target: String, anchor: Anchor, wire: Wire, body: String, previous: Receipt?, now: Instant): Receipt {
        fun decode(value: String?, maxLength: Int): ByteArray {
            require(value != null && value.length in 1..maxLength && value.all {
                it in 'a'..'z' || it in 'A'..'Z' || it in '0'..'9' || it == '_' || it == '-'
            }) { "UNTRUSTED_TRUST" }
            return Base64.decode(value, Base64.URL_SAFE or Base64.NO_PADDING or Base64.NO_WRAP)
        }
        val der = publicKeyDer(anchor.spki)
        val key = Ed25519PublicKeyParameters(der, derPrefix.size)
        val envelope = decode(wire.envelope, 2731)
        val signature = decode(wire.signature, 86)
        val signer = Ed25519Signer()
        signer.init(false, key)
        signer.update(context, 0, context.size)
        signer.update(envelope, 0, envelope.size)
        require(signature.size == 64 && signer.verifySignature(signature)) { "UNTRUSTED_TRUST" }
        val values = JSONObject(envelope.toString(Charsets.UTF_8))
        val pathHash = digest(URI(target).rawPath.toByteArray())
        val account = values.getString("account_id")
        val period = values.getString("period_id")
        val enrolling = anchor.account.isEmpty() && anchor.period.isEmpty() && previous == null
        require(id.matches(account) && id.matches(period) &&
            (enrolling || account == anchor.account && period == anchor.period)) { "UNTRUSTED_TRUST" }
        require(values.getInt("version") == 1 && values.getString("key_id") == digest(der) &&
            values.getString("origin") == anchor.origin && values.getString("target_sha256") == pathHash &&
            values.getString("server_id") == anchor.server && values.getString("body_sha256") == wire.bodySha256) {
            "UNTRUSTED_TRUST"
        }
        val issued = Instant.parse(values.getString("issued_at"))
        val expires = Instant.parse(values.getString("expires_at"))
        require(issued <= now.plusSeconds(300) && expires > now && expires > issued &&
            expires <= issued.plusSeconds(3600)) { "UNTRUSTED_TRUST" }
        val number = values.getString("trust_revision")
        val revision = number.toLongOrNull()
        require(revision != null && revision > 0 && revision.toString() == number) { "UNTRUSTED_TRUST" }
        val scope = listOf(digest(der), anchor.origin, pathHash, anchor.server, account, period)
        require(previous == null || (previous.scope == scope &&
            (revision > previous.revision || revision == previous.revision && wire.bodySha256 == previous.bodySha256))) {
            "UNTRUSTED_TRUST"
        }
        return Receipt(scope, revision, wire.bodySha256, body)
    }
}
