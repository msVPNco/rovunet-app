package app.slipnet.data.export

/** Routing only; acceptance is decided by ConfigImporter and the installed engine. */
object ConfigSchemes {
    private val schemes = setOf("rovunet-collection", "rovunet", "rovunet-enc", "rovunet-bundle-enc", "veyra", "veyra-enc", "veyra-bundle-enc", "slipnet", "slipnet-enc", "slipnet-bundle-enc", "ss", "trojan", "vmess", "vless", "hysteria2", "hy2", "wireguard", "anytls", "tuic", "mierus", "trusttunnel", "ssh", "socks5", "naive+https", "dns", "ovpn")
    fun accepts(input: String): Boolean = input.trimStart().let { it.startsWith("[Interface]", true) || app.slipnet.core.CoreDocument.looksLikeJson(it) } ||
        input.substringBefore("://").lowercase() in schemes ||
        // A whole .ovpn file picked from the device carries no scheme at all.
        looksLikeOpenVpnDocument(input)

    /**
     * A whole .ovpn document, as opposed to a list of share links. Requires a
     * client profile shape and no URI line, so a feed of links is never mistaken
     * for one file. Shared with the importer so both agree on what a file is.
     */
    fun looksLikeOpenVpnDocument(text: String): Boolean {
        if (text.length > 1_000_000) return false
        val lines = text.lineSequence().map { it.trim() }
            .filter { it.isNotEmpty() && !it.startsWith("#") && !it.startsWith(";") }.toList()
        if (lines.isEmpty()) return false
        if (lines.any { it.contains("://") }) return false
        val hasRemote = lines.any { it.split(Regex("\\s+")).firstOrNull().equals("remote", ignoreCase = true) }
        val hasClient = lines.any { it.equals("client", ignoreCase = true) || it.equals("tls-client", ignoreCase = true) } ||
            text.contains("<ca>") || text.contains("<cert>") || text.contains("<key>")
        return hasRemote && hasClient
    }
    /** Direct TCP reachability for a simple OpenVPN profile, independent of tunnel setup. */
    fun openVpnTcpTarget(config: String): Pair<String, Int>? {
        val fields = config.lineSequence().map { it.trim() }
            .filter { it.isNotEmpty() && !it.startsWith("#") && !it.startsWith(";") }
            .map { it.split(Regex("\\s+")) }.toList()
        if (fields.any { it[0].lowercase() in setOf("<connection>", "config", "http-proxy", "socks-proxy") })
            return null
        val remote = fields.singleOrNull { it[0].equals("remote", ignoreCase = true) } ?: return null
        if (remote.size !in 3..4) return null
        val protocol = remote.getOrNull(3) ?: fields.singleOrNull { it[0].equals("proto", ignoreCase = true) }?.getOrNull(1)
        if (protocol?.lowercase() !in setOf("tcp", "tcp-client", "tcp4", "tcp4-client", "tcp6", "tcp6-client"))
            return null
        val host = remote[1].removeSurrounding("[", "]")
        if (!host.matches(Regex("[A-Za-z0-9._:-]+"))) return null
        val port = remote[2].toIntOrNull()?.takeIf { it in 1..65535 } ?: return null
        return host to port
    }

    fun canonical(input: String): String {
        val scheme = input.substringBefore("://").lowercase()
        val legacy = when (scheme) {
            "rovunet", "veyra" -> "slipnet"
            "rovunet-enc", "veyra-enc" -> "slipnet-enc"
            "rovunet-bundle-enc", "veyra-bundle-enc" -> "slipnet-bundle-enc"
            else -> return input
        }
        return legacy + "://" + input.substringAfter("://")
    }
}

