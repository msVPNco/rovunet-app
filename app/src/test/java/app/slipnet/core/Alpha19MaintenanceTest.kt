package app.slipnet.core

import app.slipnet.domain.model.*
import org.junit.Assert.*
import org.junit.Test

class Alpha19MaintenanceTest {
    private val id = "00000000-0000-4000-8000-000000000001"
    @Test fun newProtocolUrisPreserveRuntimeAcrossManualEdits() {
        val links = listOf(
            "trusttunnel://user%3Aname:secret%3Avalue@example.invalid:443?sni=tls.example.invalid&quic=false#Fixture",
            "trusttunnel://user:secret%2Bvalue@example.invalid:8443?sni=tls.example.invalid&quic=true&alpn=h3#Fixture",
            "anytls://secret%2Bvalue@example.invalid:443?sni=tls.example.invalid&idle-session-timeout=30&min-idle-session=0",
            "tuic://$id:secret%3Avalue@example.invalid:8443?sni=tls.example.invalid&alpn=h3&congestion_control=bbr&udp_relay_mode=native&reduce_rtt=0",
            "mierus://user:secret%3Avalue@example.invalid?profile=fixture&port=9000&protocol=TCP&multiplexing=MULTIPLEXING_LOW",
            "mierus://user%3Aname:secret%3Avalue@example.invalid?profile=fixture&port=9000&protocol=UDP",
            "MIERUS://user%3Aname:secret%3Avalue@example.invalid?profile=fixture&port=9000&protocol=TCP"
        )
        for (link in links) {
            val first = CoreLink.parse(link)
            assertTrue(CoreLink.handles(link))
            assertTrue(app.slipnet.data.export.ConfigSchemes.accepts(link))
            val imported = app.slipnet.data.export.ConfigImporter().parseAndImport(link, "synthetic-device")
            assertTrue(imported is app.slipnet.data.export.ImportResult.Success)
            imported as app.slipnet.data.export.ImportResult.Success
            assertTrue(imported.warnings.isEmpty())
            assertEquals(1, imported.profiles.size)
            assertEquals(TunnelType.XRAY, imported.profiles.single().tunnelType)
            val edited = CoreLink.parse(CoreForm.decode(link).encode("Edited"))
            assertEquals(first.outbound.toString(), edited.outbound.toString())
            assertTrue(CoreLink.runtime(link, 12345, "local", "secret").contains("\"auth\":\"password\""))
        }
    }
    @Test fun trustTunnelHonorsCountryAndProbeTransport() {
        val h2 = "trusttunnel://user:fixture@example.invalid:443?sni=example.invalid&quic=false#%F0%9F%87%A9%F0%9F%87%AA%20Germany"
        val h3 = h2.replace("quic=false", "quic=true")
        val imported = app.slipnet.data.export.ConfigImporter().parseAndImport(h3, "synthetic-device") as app.slipnet.data.export.ImportResult.Success
        val profile = imported.profiles.single()
        assertEquals("DE", profile.countryCode)
        assertTrue(ProfileCollections.isUdp(profile))
        assertNull(ProfileCollections.coreTcpTarget(profile))
        val tcp = profile.copy(coreLink = h2)
        assertFalse(ProfileCollections.isUdp(tcp))
        assertEquals("example.invalid" to 443, ProfileCollections.coreTcpTarget(tcp))
        // No standalone proof exists for TrustTunnel; a UDP listener or TCP ping
        // may not be promoted to a successful authenticated HTTP/3 handshake.
        assertFalse(ProtocolHandshake.supports(h3))
    }
    @Test fun incompatibleAndUnverifiedOptionsAreRejected() {
        for (link in listOf(
            "trusttunnel://user@host.invalid:443",
            "trusttunnel://user:@host.invalid:443",
            "trusttunnel://user:p@host.invalid:443?quic=true&alpn=h2",
            "trusttunnel://user:p@host.invalid:443?quic=true&quic=false",
            "trusttunnel://user:p@host.invalid:443?quic=unknown",
            "trusttunnel://user:p@host.invalid:443?allowInsecure=true",
            "trusttunnel://user:p@host.invalid:443?external-controller=evil",
            "anytls://p@example.invalid?insecure=1",
            "anytls://p@example.invalid?plugin=script",
            "anytls://p@example.invalid?min-idle-session=1000",
            "tuic://bad:p@example.invalid:443",
            "tuic://$id:p@example.invalid:443?allow_insecure=true",
            "mierus://u:p@example.invalid?profile=a&port=443&port=444&protocol=TCP&protocol=UDP",
            "mierus://u:p@example.invalid?profile=a&port=443&protocol=TCP&mtu=999",
            "mierus://u:p@example.invalid?profile=a&port=443&protocol=UNKNOWN"
        )) assertTrue(runCatching { CoreLink.parse(link) }.isFailure)
    }
    @Test fun dnsPathsAreDeferredAndPreviousMeasurementsCannotCountAsCurrentSuccess() {
        for (kind in listOf(TunnelType.SOAR, TunnelType.SOAR_SSH, TunnelType.DNSTT, TunnelType.NOIZDNS, TunnelType.VAYDNS, TunnelType.SLIPSTREAM)) {
            val profile = ServerProfile(name="DNS fixture", tunnelType=kind)
            assertTrue(ProfileCollections.isDns(profile))
            val previous = PingResult.Success(50, verified=true)
            val historical = ProbeCache.historical(mapOf(1L to previous))[1L]!!
            assertFalse(ProbeCache.fresh(historical))
            assertEquals(previous.measuredAt, (historical as PingResult.Success).measuredAt)
        }
        assertEquals(CollectionPhase.Completion.COMPLETE, CollectionPhase.completion(true,false,false,true,true))
        assertEquals(CollectionPhase.Completion.OFFER_DNS, CollectionPhase.completion(false,false,false,true))
        assertEquals(CollectionPhase.Completion.INCOMPLETE, CollectionPhase.completion(false,true,false,true))
    }
    @Test fun advancedFormsCreateSupportedSettingsFromScratch() {
        val ss=CoreForm.fresh("ss").with("server","example.invalid").with("auth", "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=").with("method","2022-blake3-aes-256-gcm")
        assertEquals("shadowsocks",CoreLink.parse(ss.encode("SS2022")).outbound.getString("protocol"))
        val hy2=CoreForm.fresh("hysteria2").with("server","example.invalid").with("auth","fixture").with("mport","443,8443").with("hop-interval","20")
        assertTrue(CoreLink.parse(hy2.encode("HY2")).outbound.toString().contains("udphop"))
        val wg=CoreForm.fresh("wireguard").with("privatekey","AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=").with("publickey","AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=")
            .with("address","10.77.0.2/32").with("endpoint","example.invalid:51820").with("jc","4").with("jmin","40").with("jmax","100").with("s1","32").with("s2","48").with("h1","1000").with("h2","2000").with("h3","3000").with("h4","4000")
        assertEquals("amneziawg",CoreLink.parse(wg.encode("AWG")).outbound.getString("protocol"))
    }
}

