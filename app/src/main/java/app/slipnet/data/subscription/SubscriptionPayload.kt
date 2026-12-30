package app.slipnet.data.subscription

import app.slipnet.data.export.WireBase64
import org.json.JSONObject

/** Unknown JSON versions and partially invalid feeds are never applied. */
object SubscriptionPayload {
    data class Item(val key: String?, val link: String)
    /** Only a standalone, syntactically valid authority URI in a named panel item. */
    fun unknownTransport(item: Item): Boolean {
        if (item.key == null || app.slipnet.data.export.ConfigSchemes.accepts(item.link)) return false
        val uri = runCatching { java.net.URI(item.link).parseServerAuthority() }.getOrNull() ?: return false
        val scheme = uri.scheme?.lowercase() ?: return false
        if (scheme in setOf("http", "https", "file", "content") ||
            listOf("rovunet", "slipnet", "veyra").any { scheme.startsWith(it) }) return false
        return !uri.host.isNullOrBlank() && uri.port in 1..65535
    }

    private val panelArrays = listOf("configs", "wgConfigs", "ovpnConfigs")
    private val panelKeys = panelArrays + listOf("vlessUri", "dnsProfile")

    /**
     * Subscription panels answer a client request with a typed document such as
     *   {"vlessUri":"ss://...", "configs":[{"remark":"..","uri":"vless://.."}],
     *    "wgConfigs":[{"uri":"wireguard://.."}], "ovpnConfigs":[{"uri":"ovpn://.."}],
     *    "dnsProfile":{"available":true,"uri":"dns://..","dohUri":"dns://.."}}
     * The URIs are the same links a plain-text feed would carry, so flatten them
     * and let the existing importer decide what this build can run. Unsupported
     * lines (OpenVPN, a plain resolver) are counted there, not rejected here.
     */
    private fun panelLinks(root: JSONObject): List<Item>? {
        if (root.has("version") || root.has("items")) return null
        if (panelKeys.none { root.has(it) }) return null
        val links = linkedSetOf<String>()
        fun add(value: String?) {
            val link = value?.trim().orEmpty()
            if (link.isNotEmpty() && link.contains("://")) links += link
        }
        add(root.optString("vlessUri"))
        for (key in panelArrays) {
            val array = root.optJSONArray(key) ?: continue
            for (position in 0 until array.length()) {
                val entry = array.optJSONObject(position) ?: continue
                // WireGuard entries carry a complete configuration; it is the only place
                // that states AllowedIPs and PersistentKeepalive, so prefer it over the
                // shortened uri. Nothing is invented: only listed keys are forwarded.
                val fromConf = if (key == "wgConfigs") wireguardUri(entry.optString("conf"), entry.optString("remark")) else null
                add(fromConf ?: entry.optString("uri"))
            }
        }
        root.optJSONObject("dnsProfile")?.let { profile ->
            if (!profile.has("available") || profile.optBoolean("available")) {
                // The profile carries a plain resolver and its DoH twin; only the DoH
                // one is a tunnel this client can run, so prefer it regardless of order.
                val candidates = listOf(profile.optString("dohUri"), profile.optString("uri")).filter { it.contains("://") }
                val doh = candidates.firstOrNull { it.contains("type=https", true) || it.contains("type=doh", true) }
                add(doh ?: candidates.firstOrNull())
            }
        }
        require(links.isNotEmpty()) { "INVALID_FEED" }
        return listOf(Item(null, links.joinToString("\n")))
    }

    private val interfaceKeys = setOf("privatekey", "address", "dns", "mtu")
    private val peerKeys = setOf("publickey", "presharedkey", "endpoint", "allowedips", "persistentkeepalive")

    /**
     * Turn a panel WireGuard configuration into the sharing URI the strict core parser
     * already accepts. Only the documented keys are forwarded; scripts, hooks and any
     * other directive are dropped, and the URI parser re-validates every value.
     */
    private fun wireguardUri(conf: String, remark: String): String? {
        if (!conf.contains("[Interface]", true)) return null
        var section = ""
        val values = linkedMapOf<String, String>()
        for (raw in conf.lines()) {
            val line = raw.trim()
            if (line.isEmpty() || line.startsWith("#") || line.startsWith(";")) continue
            when {
                line.equals("[Interface]", true) -> section = "i"
                line.equals("[Peer]", true) -> section = "p"
                else -> {
                    val pair = line.split('=', limit = 2)
                    if (pair.size != 2) continue
                    val name = pair[0].trim().lowercase()
                    val allowed = if (section == "i") interfaceKeys else if (section == "p") peerKeys else emptySet()
                    if (name in allowed && name !in values) values[name] = pair[1].trim()
                }
            }
        }
        val endpoint = values["endpoint"] ?: return null
        val privateKey = values["privatekey"] ?: return null
        val publicKey = values["publickey"] ?: return null
        val address = values["address"] ?: return null
        val allowedIps = values["allowedips"] ?: return null
        if (listOf(privateKey, publicKey, address, allowedIps, endpoint).any { '\n' in it || '\r' in it }) return null
        fun enc(value: String) = java.net.URLEncoder.encode(value, "UTF-8").replace("+", "%20")
        val query = listOf("publickey" to publicKey, "address" to address, "allowedips" to allowedIps,
            "dns" to values["dns"], "mtu" to values["mtu"],
            "presharedkey" to values["presharedkey"], "persistentkeepalive" to values["persistentkeepalive"])
            .mapNotNull { (name, value) -> value?.let { name + "=" + enc(it) } }
            .joinToString("&")
        val name = if (remark.isNotBlank()) "#" + enc(remark) else ""
        return "wireguard://" + enc(privateKey) + "@" + endpoint + "/?" + query + name
    }

    /**
     * Panel JSON also states the entitlement in the body instead of a
     * `subscription-userinfo` header. Translate those fields into the same header
     * shape so the existing advisory account status shows volume and expiry.
     */
    fun usage(body: String): String? {
        val text = body.removePrefix("﻿").trim()
        if (!text.startsWith("{")) return null
        val root = runCatching { JSONObject(text) }.getOrNull() ?: return null
        if (panelKeys.none { root.has(it) } && !root.has("trafficUsedBytes") && !root.has("expiresAt")) return null
        val parts = mutableListOf<String>()
        fun number(name: String): Long? = when (val value = root.opt(name)) {
            is Number -> value.toLong()
            is String -> value.toLongOrNull()
            else -> null
        }
        val used = number("trafficUsedBytes")
        if (used != null && used >= 0) {
            parts += "upload=0"
            parts += "download=$used"
        }
        val unlimited = root.optBoolean("unlimited", false)
        val limit = number("trafficLimitBytes")
        when {
            unlimited -> parts += "total=0"
            limit != null && limit > 0 -> parts += "total=$limit"
        }
        root.optString("expiresAt").takeIf { it.isNotBlank() }?.let { value ->
            val seconds = runCatching { java.time.OffsetDateTime.parse(value).toEpochSecond() }
                .recoverCatching { java.time.Instant.parse(value).epochSecond }
                .recoverCatching { java.time.ZonedDateTime.parse(value).toEpochSecond() }
                .getOrNull()
            if (seconds != null && seconds > 0) parts += "expire=$seconds"
        }
        if (parts.size < 2) return null
        return parts.joinToString("; ")
    }

    fun read(body: String, allowExplicitEmpty: Boolean = false): List<Item> {
        val text = body.removePrefix("\uFEFF").trim()
        require(text.isNotBlank() && !text.startsWith("<")) { "INVALID_FEED" }
        if (text.startsWith("{")) {
            var depth = 0; var quoted = false; var escaped = false
            text.forEach { c ->
                if (quoted) {
                    if (escaped) escaped = false else if (c == '\\') escaped = true else if (c == '"') quoted = false
                } else when (c) {
                    '"' -> quoted = true
                    '{', '[' -> { depth++; require(depth <= 16) { "INVALID_FEED" } }
                    '}', ']' -> depth--
                }
            }
            val root = JSONObject(text)
            // Panel JSON puts the ready-made URIs in typed arrays instead of an items list.
            panelLinks(root)?.let { return it }
            if (!root.has("version") && !root.has("items") && (root.has("outbounds") || root.has("protocol") || root.has("type"))) return listOf(Item(null, text))
            require(root.get("version") is Number && root.get("version").toString() == "1" && root.keys().asSequence().all { it in setOf("version", "items", "name") }) { "UNSUPPORTED_FEED" }
            require(!root.has("name") || root.opt("name") is String) { "INVALID_FEED" }
            val array = root.getJSONArray("items")
            require(array.length() in (if (allowExplicitEmpty) 0 else 1)..1000) { "INVALID_FEED" }
            return (0 until array.length()).map { n ->
                val item = array.getJSONObject(n)
                require(item.keys().asSequence().all { it in setOf("id", "link") }) { "UNSUPPORTED_FEED" }
                require(item.opt("id") is String && item.opt("link") is String) { "INVALID_FEED" }
                val key = item.getString("id")
                require(key.isNotBlank() && key.codePointCount(0, key.length) <= 200) { "INVALID_FEED" }
                Item(key, item.getString("link"))
            }.also { require(it.map(Item::key).distinct().size == it.size) { "INVALID_FEED" } }
        }
        if (text.startsWith("[") && app.slipnet.core.CoreDocument.looksLikeJson(text)) return listOf(Item(null, text))
        val expanded = if (text.contains("://") || text.startsWith("[Interface]")) text
            else runCatching { String(WireBase64.decode(text), Charsets.UTF_8) }.recoverCatching {
                // Subscription panels also publish the URL-safe alphabet; '-' and '_'
                // never occur in standard Base64, so retrying with them mapped is safe.
                String(WireBase64.decode(text.replace('-', '+').replace('_', '/')), Charsets.UTF_8)
            }.getOrElse { throw IllegalArgumentException("INVALID_FEED") }
        require(expanded.isNotBlank() && !expanded.trimStart().startsWith("<")) { "INVALID_FEED" }
        return listOf(Item(null, expanded))
    }
}
