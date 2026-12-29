package app.slipnet.data.subscription

import app.slipnet.domain.model.CountryTag
import app.slipnet.domain.model.ServerProfile
import app.slipnet.domain.model.TunnelType

/** Compatibility with the original, unlabelled private v2.3.3 item only. */
internal object PanelOpenVpnCountry {
    fun applyTo(
        items: List<Pair<String, ServerProfile>>,
        managedKey: String
    ): List<Pair<String, ServerProfile>> {
        val index = items.indexOfFirst { it.first == managedKey }
        if (index < 0) return items
        val profile = items[index].second
        if (profile.tunnelType != TunnelType.OPENVPN || profile.name != "OpenVPN TCP" ||
            profile.countryCode.isNotEmpty() || !isIpv4(profile.domain)) return items

        // Only explicit, unanimous labels for this literal endpoint in this one
        // document count. Never resolve names, consult saved accounts or guess.
        val country = items.asSequence().map { it.second }
            .filter { it.tunnelType != TunnelType.OPENVPN && it.domain == profile.domain }
            .map { it.countryCode }.filter(CountryTag::knows).distinct().singleOrNull() ?: return items
        val labelled = profile.copy(countryCode = country, name = "${CountryTag.display(country)} [$country] ${profile.name}")
        return items.toMutableList().also { it[index] = managedKey to labelled }
    }

    private fun isIpv4(host: String): Boolean {
        val parts = host.split('.')
        return parts.size == 4 && parts.all { part ->
            val byte = part.toIntOrNull()
            byte != null && byte in 0..255 && byte.toString() == part
        }
    }
}
