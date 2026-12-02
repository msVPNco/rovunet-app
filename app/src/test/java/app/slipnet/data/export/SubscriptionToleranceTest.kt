package app.slipnet.data.export

import app.slipnet.data.subscription.SubscriptionPayload
import app.slipnet.domain.model.TunnelType
import org.junit.Assert.*
import org.junit.Test

/**
 * Subscriptions carry paths a given build cannot run (OpenVPN, a plain DNS resolver,
 * a future transport). The readable lines must still import, and the rest must be
 * reported instead of rejecting the whole feed.
 */
class SubscriptionToleranceTest {
    private val importer = ConfigImporter()
    private val vless = "vless://00000000-0000-0000-0000-000000000001@example.invalid:443?security=tls&type=tcp#fixture"

    @Test fun dnsHttpsLinkBecomesDohProfile() {
        val result = importer.parseAndImport("dns://dns.example.invalid:8443?type=https&path=%2Fdns-query#Panel DoH")
        assertTrue(result.toString(), result is ImportResult.Success)
        val profile = (result as ImportResult.Success).profiles.single()
        assertEquals(TunnelType.DOH, profile.tunnelType)
        assertEquals("https://dns.example.invalid:8443/dns-query", profile.dohUrl)
        assertEquals("Panel DoH", profile.name)
    }

    @Test fun dnsHttpsWithoutExplicitPortUsesHttpsDefaults() {
        val result = importer.parseAndImport("dns://doh.example.invalid?type=doh#defaults")
        assertTrue(result.toString(), result is ImportResult.Success)
        assertEquals("https://doh.example.invalid/dns-query", (result as ImportResult.Success).profiles.single().dohUrl)
    }

    @Test fun plainResolverAndUnknownSchemesAreSkippedWithoutRejectingTheFeed() {
        val feed = listOf(vless, "dns://192.0.2.53?type=udp#resolver", "ovpn://Zml4dHVyZQ==#fixture").joinToString("\n")
        val result = importer.parseAndImport(feed)
        assertTrue(result.toString(), result is ImportResult.Success)
        val success = result as ImportResult.Success
        assertEquals(1, success.profiles.size)
        assertEquals(vless, success.profiles.single().coreLink)
        assertEquals(2, success.warnings.count { it.startsWith("Line ") })
    }

    @Test fun urlSafeBase64SubscriptionBodyDecodes() {
        val body = java.util.Base64.getUrlEncoder().withoutPadding().encodeToString(vless.toByteArray())
        assertEquals(vless, SubscriptionPayload.read(body).single().link)
    }

    @Test fun typedPanelJsonFlattensEveryUriArray() {
        val body = """
            {"label":"fixture","status":"active","configs":[
              {"remark":"first","uri":"$vless"},
              {"remark":"shadow","uri":"ss://YWVzLTI1Ni1nY206Zml4dHVyZQ==@example.invalid:8388#shadow"}],
             "vlessUri":"$vless",
             "wgConfigs":[{"remark":"wg","uri":"wireguard://short@example.invalid:51820","conf":"[Interface]\nPrivateKey = AQIDBAUGBwgJCgsMDQ4PEBESExQVFhcYGRobHB0eHyA=\nAddress = 10.0.0.2/32\nDNS = 1.1.1.1\nMTU = 1280\n[Peer]\nPublicKey = AQIDBAUGBwgJCgsMDQ4PEBESExQVFhcYGRobHB0eHyA=\nEndpoint = example.invalid:51820\nAllowedIPs = 0.0.0.0/0, ::/0\nPersistentKeepalive = 25"}],
             "ovpnConfigs":[{"remark":"open","uri":"ovpn://Zml4dHVyZQ==#open"}],
             "dnsProfile":{"available":true,"name":"fixture dns","uri":"dns://81.12.80.6?type=udp#resolver","dohUri":"dns://doh.example.invalid?type=https&path=%2Fdns-query#dns"}}
        """.trimIndent()
        val link = SubscriptionPayload.read(body).single().link
        // vlessUri duplicates the matching config; openvpn stays in the text and is
        // counted by the importer instead of failing the feed.
        assertEquals(5, link.lines().size)
        assertEquals(1, link.lines().count { it.startsWith("ovpn://") })
        val result = importer.parseAndImport(link)
        assertTrue(result.toString(), result is ImportResult.Success)
        val profiles = (result as ImportResult.Success).profiles
        assertEquals(4, profiles.size)
        assertEquals(1, profiles.count { it.tunnelType == TunnelType.DOH })
        assertEquals(3, profiles.count { it.tunnelType == TunnelType.XRAY || it.tunnelType == TunnelType.VLESS })
    }

    @Test fun disabledDnsProfileIsNotInvented() {
        val body = """{"configs":[{"uri":"$vless"}],"dnsProfile":{"available":false,"uri":"dns://doh.example.invalid?type=https"}}"""
        assertEquals(vless, SubscriptionPayload.read(body).single().link)
    }

    @Test fun panelEntitlementBecomesTheStandardUsageHeader() {
        val body = """{"configs":[{"uri":"$vless"}],"unlimited":false,"trafficUsedBytes":1073741824,
            "trafficLimitBytes":53687091200,"expiresAt":"2026-12-31T10:00:00Z"}""".trimIndent()
        val header = requireNotNull(SubscriptionPayload.usage(body))
        assertEquals("upload=0; download=1073741824; total=53687091200; expire=1798711200", header)
        val parsed = app.slipnet.data.subscription.SubscriptionMetadata.parse(header, 0)
        assertEquals(1073741824L, parsed.usedBytes)
        assertEquals(53687091200L, parsed.limitBytes)
        assertEquals(1798711200000L, parsed.expiresAt)
    }

    @Test fun unlimitedPanelOmitsTheVolumeCeilingAndOtherBodiesStayUntouched() {
        val unlimited = """{"configs":[{"uri":"$vless"}],"unlimited":true,"trafficUsedBytes":2048}"""
        assertEquals("upload=0; download=2048; total=0", SubscriptionPayload.usage(unlimited))
        assertEquals(null, SubscriptionPayload.usage(vless))
        assertEquals(null, SubscriptionPayload.usage("""{"version":1,"items":[]}"""))
    }
}
