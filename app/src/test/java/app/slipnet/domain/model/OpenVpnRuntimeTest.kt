package app.slipnet.domain.model

import app.slipnet.data.subscription.PanelOpenVpnCountry
import org.junit.Assert.*
import org.junit.Test

class OpenVpnRuntimeTest {
    private val vpn = ServerProfile(name = "OpenVPN TCP", domain = "192.0.2.10", tunnelType = TunnelType.OPENVPN,
        ovpnConfig = "client\nremote 192.0.2.10 1194")
    private val sibling = ServerProfile(name = "🇺🇸 [US] TLS", domain = vpn.domain, countryCode = "US", tunnelType = TunnelType.XRAY)

    @Test fun jniInOutAndBothSpeeds() {
        val first = requireNotNull(TrafficStats.fromOpenVpn(longArrayOf(7_000_000_000, 300)))
        assertEquals(0L, first.withRatesSince(null, 1000).downloadSpeed)
        val next = requireNotNull(TrafficStats.fromOpenVpn(longArrayOf(7_000_003_000, 550)))
        val measured = next.withRatesSince(first, 500)
        assertEquals(7_000_003_000L, measured.bytesReceived)
        assertEquals(550L, measured.bytesSent)
        assertEquals(6000L, measured.downloadSpeed)
        assertEquals(500L, measured.uploadSpeed)
        assertEquals(0L, next.withRatesSince(next, 1000).uploadSpeed)
        assertEquals(0L, first.withRatesSince(next, 1000).downloadSpeed)
        assertEquals(0L, next.withRatesSince(first, 0).downloadSpeed)
    }

    @Test fun missingOrMalformedSamplesAreNotTraffic() {
        for (sample in listOf(null, longArrayOf(), longArrayOf(3), longArrayOf(-1, 3), longArrayOf(4, -1))) {
            assertNull(TrafficStats.fromOpenVpn(sample))
        }
    }

    @Test fun sameAddressInOnePrivateFeedGetsOneLabelAndKeepsIdentity() {
        val items = listOf("a" to sibling, "managed" to vpn)
        val result = PanelOpenVpnCountry.applyTo(items, "managed")
        assertEquals("managed", result.last().first)
        assertEquals(vpn.copy(name = "🇺🇸 [US] OpenVPN TCP", countryCode = "US"), result.last().second)
        assertEquals(1, CountryFacets.facets(result.map { it.second }) { null }.size)
        assertSame(result, PanelOpenVpnCountry.applyTo(result, "managed"))
    }

    @Test fun ambiguousUnrelatedAndManualItemsAreUntouched() {
        for (items in listOf(
            listOf("a" to sibling, "b" to sibling.copy(countryCode = "DE"), "managed" to vpn),
            listOf("a" to sibling.copy(domain = "192.0.2.11"), "managed" to vpn),
            listOf("a" to sibling, "other" to vpn),
            listOf("a" to sibling, "managed" to vpn.copy(countryCode = "DE")),
            listOf("a" to sibling, "managed" to vpn.copy(name = "Office")),
            listOf("managed" to vpn)
        )) assertSame(items, PanelOpenVpnCountry.applyTo(items, "managed"))
        for (host in listOf("", "vpn.example", "1.2.3.999", "192.0.2.010")) {
            val items = listOf("a" to sibling.copy(domain = host), "managed" to vpn.copy(domain = host))
            assertSame(items, PanelOpenVpnCountry.applyTo(items, "managed"))
        }
    }
}
