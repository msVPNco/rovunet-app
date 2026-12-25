package app.slipnet.data.subscription

import java.net.URI
import java.time.Instant
import java.util.Base64
import javax.crypto.Cipher
import javax.crypto.spec.GCMParameterSpec
import javax.crypto.spec.SecretKeySpec
import org.bouncycastle.crypto.params.Ed25519PublicKeyParameters
import org.bouncycastle.crypto.signers.Ed25519Signer
import org.json.JSONArray
import org.json.JSONObject

data class FreeUsageReading(val usedBytes: Long, val sampledAt: Instant) {
    val remainingBytes: Long get() = (RovunetFreeCatalog.quotaGiB.toLong() shl 30) - usedBytes
    internal fun encode(): JSONObject = JSONObject().put("used_bytes", usedBytes).put("usage_at", sampledAt.toString())
}

/**
 * Rovunet Free v2 client, implementing free/v2/CONTRACT.md exactly:
 *
 *  - `catalog.json`  : raw UTF-8 JSON {version:2, generated_at, entries[]}
 *  - `catalog.sig`   : base64 of the Ed25519 detached signature over the exact
 *                      catalog.json bytes, including the trailing newline
 *  - `configs/<ID>.json` : one AES-256-GCM envelope per item
 *  - `revoked.json`  : array of item IDs / donation IDs excluded early
 *
 * The signature is verified BEFORE any entry is interpreted. Each envelope must
 * match its signed entry, its SHA-256 must match the signed hash, and its GCM tag
 * with the prescribed AAD must authenticate before the link is handed to the
 * existing URI parser. Nothing here logs a decrypted link.
 */
internal object RovunetFreeCatalog {
    internal const val legacyOfficialAddress = "https://raw.githubusercontent.com/msVPNco/rovunet-app/feature/free-v2-encrypted-single-configs/free/v2/catalog.json"
    internal const val legacyOfficialKey = "XOTdPAKvXNVn1amoxMG7hgZ6cYpwD+S/kmtVIuNgrUA="
    const val sourceId = "public:rovunet"

    /** Quota shared by every path in one donation group (contract: 50 GiB, never ×6). */
    const val quotaGiB = 50
    private const val quotaBytes = 50L shl 30
    const val maxCatalogBytes = 2 * 1024 * 1024
    const val maxEnvelopeBytes = 200 * 1024
    const val maxRevokedBytes = 64 * 1024

    private val idPattern = Regex("^[0-9a-f]{32}$")
    private val keyIdPattern = Regex("^[a-z0-9][a-z0-9_-]{0,63}$")
    private val catalogPath = Regex(
        "^/msvpnco/[A-Za-z0-9_.-]+/(?:[A-Za-z0-9_-]+/)+(?:catalog|revoked)\\.(?:json|sig)$",
        RegexOption.IGNORE_CASE
    )
    private val configPath = Regex(
        "^/msvpnco/[A-Za-z0-9_.-]+/(?:[A-Za-z0-9_-]+/)+configs/[0-9a-f]{32}\\.json$",
        RegexOption.IGNORE_CASE
    )

    /** A signed entry, already validated for shape, term and expiry. */
    data class Entry(
        val id: String,
        val donationId: String,
        val createdAt: Instant,
        val expiresAt: Instant?,
        val quotaGiB: Int,
        val keyId: String,
        val path: String,
        val sha256: String,
        val usage: FreeUsageReading? = null
    )

    data class Catalog(val generatedAt: Instant, val entries: List<Entry>) {
        /** Healthy groups: expired / revoked donations drop all their members together. */
        fun activeGroups(revoked: Set<String>, now: Instant = Instant.now()): Map<String, List<Entry>> =
            entries
                .filter { (it.expiresAt == null || it.expiresAt > now) && it.id !in revoked && it.donationId !in revoked }
                .groupBy { it.donationId }
    }

    // ---------------------------------------------------------------- addresses

    /** Accepts only the exact pinned raw.githubusercontent.com shapes from the contract. */
    fun catalogAddress(value: String): String = requireAddress(value, catalogPath)

    fun configAddress(value: String): String = requireAddress(value, configPath)

    private fun requireAddress(value: String, allowed: Regex): String {
        val uri = URI(value.trim())
        require(
            uri.scheme == "https" &&
                uri.rawAuthority == "raw.githubusercontent.com" &&
                uri.rawQuery == null && uri.rawFragment == null &&
                allowed.matches(uri.rawPath.orEmpty()) &&
                uri.normalize().rawPath == uri.rawPath
        ) { UNVERIFIED }
        return uri.toASCIIString()
    }

    // ---------------------------------------------------------------- catalog

    /**
     * Verifies the detached Ed25519 signature over the exact catalog bytes, then
     * validates every entry. A downloaded index can never supply a substitute key:
     * [publicKeyBase64] is the pin compiled into the verified build.
     */
    fun verifyCatalog(
        catalogJson: String,
        signatureText: String,
        publicKeyBase64: String,
        previous: State?,
        now: Instant = Instant.now()
    ): Catalog {
        val bytes = catalogJson.toByteArray(Charsets.UTF_8)
        require(bytes.size in 1..maxCatalogBytes) { UNVERIFIED }
        // Contract: signature covers the exact UTF-8 bytes including the trailing newline.
        require(catalogJson.endsWith("\n")) { UNVERIFIED }

        val signature = decodeStdBase64(signatureText)
        require(signature.size == 64) { UNVERIFIED }
        require(verifyEd25519(publicKeyBase64, bytes, signature)) { UNVERIFIED }

        val root = JSONObject(catalogJson)
        require(root.optInt("version", -1) == 2) { UNVERIFIED }
        val generatedAt = Instant.parse(root.getString("generated_at"))
        require(generatedAt <= now.plusSeconds(300)) { UNVERIFIED }
        val entriesJson = root.getJSONArray("entries")
        require(entriesJson.length() <= 500) { UNVERIFIED }

        val entries = ArrayList<Entry>(entriesJson.length())
        val seenIds = HashSet<String>()
        var lastId = ""
        for (i in 0 until entriesJson.length()) {
            val entry = parseEntry(entriesJson.getJSONObject(i))
            // Contract: entries are sorted by ID; a reorder is treated as tampering.
            require(entry.id > lastId || i == 0) { UNVERIFIED }
            lastId = entry.id
            require(seenIds.add(entry.id)) { UNVERIFIED }
            require(entry.usage?.sampledAt?.let { it <= generatedAt.plusSeconds(300) } != false) { UNVERIFIED }
            entries += entry
        }
        require(entries.groupBy { it.donationId }.values.all { group -> group.map { it.usage }.distinct().size == 1 }) { UNVERIFIED }

        val digest = sha256Hex(bytes)
        // A moving GitHub branch is not freshness proof: reject a strict rollback.
        require(previous == null || previous.key == publicKeyBase64 && (generatedAt > previous.generatedAt ||
            generatedAt == previous.generatedAt && (previous.digest == digest || previous.digest == previous.generatedAt.toString()))) {
            UNVERIFIED
        }
        return Catalog(generatedAt, entries)
    }

    private fun parseEntry(json: JSONObject): Entry {
        val id = json.getString("id")
        require(idPattern.matches(id)) { UNVERIFIED }
        val donationId = json.getString("donation_id")
        require(idPattern.matches(donationId)) { UNVERIFIED }
        val keyId = json.getString("key_id")
        require(keyIdPattern.matches(keyId)) { UNVERIFIED }
        require(json.optInt("quota_gib", -1) == quotaGiB) { UNVERIFIED }
        val createdAt = Instant.parse(json.getString("created_at"))
        val expiresAt = nullableExpiry(json)?.let(Instant::parse)
        // Existing timed donations retain their original 30-day window.
        require(expiresAt == null || expiresAt == createdAt.plusSeconds(30L * 24 * 3600)) { UNVERIFIED }
        val path = json.getString("path")
        require(path == "configs/$id.json") { UNVERIFIED }
        val sha = json.getString("sha256")
        require(sha.length == 64 && sha.all { it in "0123456789abcdef" }) { UNVERIFIED }
        val usage = parseUsage(json)
        require(usage?.sampledAt?.let { it >= createdAt } != false) { UNVERIFIED }
        return Entry(id, donationId, createdAt, expiresAt, quotaGiB, keyId, path, sha, usage)
    }

    private fun parseUsage(json: JSONObject): FreeUsageReading? {
        if (!json.has("used_bytes") && !json.has("usage_at")) return null
        val raw = json.get("used_bytes")
        require(raw is Int || raw is Long) { UNVERIFIED }
        val used = (raw as Number).toLong()
        require(used in 0 until quotaBytes) { UNVERIFIED }
        return FreeUsageReading(used, Instant.parse(json.getString("usage_at")))
    }

    private fun nullableExpiry(json: JSONObject): String? {
        require(json.has("expires_at")) { UNVERIFIED }
        return if (json.isNull("expires_at")) null else json.getString("expires_at")
    }

    // ---------------------------------------------------------------- envelopes

    /**
     * Verifies one encrypted config against its signed entry and decrypts it.
     * AES-256-GCM must authenticate with the prescribed AAD before any link is
     * returned; a failed tag is a rejection, never a partial result.
     */
    fun decryptEntry(envelopeJson: String, entry: Entry, aesKey: ByteArray, now: Instant = Instant.now()): String {
        require(aesKey.size == 32) { UNVERIFIED }
        require(entry.expiresAt == null || entry.expiresAt > now) { "ROVUNET_FREE_EXPIRED" }
        val raw = envelopeJson.toByteArray(Charsets.UTF_8)
        require(raw.size in 1..maxEnvelopeBytes) { UNVERIFIED }
        // The signed hash covers the exact ciphertext-file bytes.
        require(sha256Hex(raw) == entry.sha256) { UNVERIFIED }

        val env = JSONObject(envelopeJson)
        require(env.optInt("version", -1) == 2) { UNVERIFIED }
        require(env.getString("algorithm") == "AES-256-GCM") { UNVERIFIED }
        require(env.getString("id") == entry.id) { UNVERIFIED }
        require(env.getString("donation_id") == entry.donationId) { UNVERIFIED }
        require(env.getString("created_at") == entry.createdAt.toString()) { UNVERIFIED }
        require(nullableExpiry(env) == entry.expiresAt?.toString()) { UNVERIFIED }
        require(env.getString("key_id") == entry.keyId) { UNVERIFIED }
        require(env.optInt("quota_gib", -1) == quotaGiB) { UNVERIFIED }

        val nonce = decodeStdBase64(env.getString("nonce"))
        require(nonce.size == 12) { UNVERIFIED }
        val ciphertext = decodeStdBase64(env.getString("ciphertext"))
        require(ciphertext.size >= 17) { UNVERIFIED } // at least an empty plaintext plus the 16-byte tag

        // Exact AAD from the contract.
        val aad = "rovunet-free-v2|${entry.id}|${entry.donationId}|${entry.createdAt}|${entry.expiresAt ?: ""}|${entry.keyId}"
            .toByteArray(Charsets.UTF_8)

        val cipher = Cipher.getInstance("AES/GCM/NoPadding")
        cipher.init(Cipher.DECRYPT_MODE, SecretKeySpec(aesKey, "AES"), GCMParameterSpec(128, nonce))
        cipher.updateAAD(aad)
        val plain = try {
            cipher.doFinal(ciphertext)
        } catch (_: javax.crypto.AEADBadTagException) {
            throw IllegalStateException(UNVERIFIED)
        }

        val item = JSONObject(String(plain, Charsets.UTF_8))
        val link = item.getString("link")
        require(link.isNotBlank()) { UNVERIFIED }
        return link
    }

    /** Parses `revoked.json`: an array of item IDs or donation IDs. */
    fun parseRevoked(document: String): Set<String> {
        require(document.toByteArray(Charsets.UTF_8).size in 1..maxRevokedBytes) { UNVERIFIED }
        val array = JSONArray(document)
        val out = HashSet<String>(array.length())
        for (i in 0 until array.length()) {
            val value = array.getString(i)
            require(idPattern.matches(value)) { UNVERIFIED }
            out += value
        }
        return out
    }

    // ---------------------------------------------------------------- helpers

    /** Monotonic last-good marker: same shape as the existing signed-trust state. */
    data class State(val key: String, val generatedAt: Instant, val digest: String, val usage: List<FreeUsageReading> = emptyList()) {
        fun encode(): String = JSONObject()
            .put("key", key).put("generated_at", generatedAt.toString()).put("digest", digest)
            .put("usage", JSONArray().also { array -> usage.forEach { array.put(it.encode()) } }).toString()

        companion object {
            fun decode(value: String): State {
                val json = JSONObject(value)
                val array = json.optJSONArray("usage") ?: JSONArray()
                require(array.length() <= 500) { UNVERIFIED }
                val usage = (0 until array.length()).mapNotNull { parseUsage(array.getJSONObject(it)) }
                return State(json.getString("key"), Instant.parse(json.getString("generated_at")), json.getString("digest"), usage)
            }
        }
    }

    private fun verifyEd25519(publicKeyBase64: String, message: ByteArray, signature: ByteArray): Boolean {
        val key = publicKeyBytes(publicKeyBase64)
        val signer = Ed25519Signer()
        signer.init(false, Ed25519PublicKeyParameters(key, 0))
        signer.update(message, 0, message.size)
        return signer.verifySignature(signature)
    }

    /**
     * The contract pins a raw 32-byte Ed25519 public key encoded as Base64, but a
     * 44-byte SubjectPublicKeyInfo encoding is accepted too, so an operator can paste
     * either form. Anything else is rejected.
     */
    fun publicKeyBytes(value: String): ByteArray {
        val raw = decodeStdBase64(value)
        return when (raw.size) {
            32 -> raw
            44 -> {
                require(raw.copyOf(spkiPrefix.size).contentEquals(spkiPrefix)) { UNVERIFIED }
                raw.copyOfRange(spkiPrefix.size, 44)
            }
            else -> throw IllegalStateException(UNVERIFIED)
        }
    }

    private val spkiPrefix =
        byteArrayOf(0x30, 0x2a, 0x30, 0x05, 0x06, 0x03, 0x2b, 0x65, 0x70, 0x03, 0x21, 0x00)

    private fun decodeStdBase64(value: String): ByteArray =
        try {
            Base64.getDecoder().decode(value.trim())
        } catch (_: IllegalArgumentException) {
            throw IllegalStateException(UNVERIFIED)
        }

    private fun sha256Hex(bytes: ByteArray): String =
        java.security.MessageDigest.getInstance("SHA-256").digest(bytes)
            .joinToString("") { "%02x".format(it) }

    const val UNVERIFIED = "ROVUNET_FREE_UNVERIFIED"
}
