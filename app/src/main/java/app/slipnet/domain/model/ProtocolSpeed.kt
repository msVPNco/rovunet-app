package app.slipnet.domain.model

/** Local protocol estimate. Reachability and measured latency come from probes. */
internal enum class ProtocolSpeed {
    FAST, BALANCED, REDUCED, FALLBACK;

    companion object {
        fun of(profile: ServerProfile): ProtocolSpeed? = when (profile.tunnelType) {
            TunnelType.XRAY -> core(profile.coreLink)
            TunnelType.OPENVPN -> FAST
            TunnelType.AETHER_WARP -> null
            TunnelType.VLESS, TunnelType.NAIVE, TunnelType.NAIVE_SSH -> BALANCED
            TunnelType.SSH, TunnelType.SOCKS5 -> REDUCED
            TunnelType.DOH, TunnelType.SNOWFLAKE, TunnelType.SLIPSTREAM, TunnelType.SLIPSTREAM_SSH,
            TunnelType.DNSTT, TunnelType.DNSTT_SSH, TunnelType.NOIZDNS, TunnelType.NOIZDNS_SSH,
            TunnelType.VAYDNS, TunnelType.VAYDNS_SSH, TunnelType.SOAR, TunnelType.SOAR_SSH -> FALLBACK
        }

        private fun core(raw: String): ProtocolSpeed? {
            val link = raw.trim()
            if (link.startsWith("[Interface]", ignoreCase = true)) return FAST
            return when (link.substringBefore("://").lowercase()) {
                "mierus", "ss", "hysteria2", "hy2", "tuic", "wireguard" -> FAST
                "trojan", "vmess", "anytls", "trusttunnel" -> BALANCED
                "vless" -> {
                    val query = link.substringBefore('#').substringAfter('?', "")
                    val fast = query.split('&').any { it in setOf("type=xhttp", "type=splithttp", "security=reality") }
                    if (fast) FAST else BALANCED
                }
                else -> null
            }
        }
    }
}
