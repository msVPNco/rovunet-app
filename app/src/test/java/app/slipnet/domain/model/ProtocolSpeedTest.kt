package app.slipnet.domain.model

import org.junit.Assert.*
import org.junit.Test

class ProtocolSpeedTest {
    private fun profile(type: TunnelType, core: String = "", name: String = "Synthetic profile") =
        ServerProfile(id = 1, name = name, domain = "example.invalid", tunnelType = type, coreLink = core)

    @Test fun ranksMieruAndShadowsocksLocallyEvenWithUnrelatedNames() {
        for (link in listOf(
            "mierus://test@example.invalid?port=34444&protocol=TCP",
            "mierus://test@example.invalid?port=35444&protocol=UDP",
            "ss://test@example.invalid:28445"
        )) {
            assertEquals(ProtocolSpeed.FAST, ProtocolSpeed.of(profile(TunnelType.XRAY, link, "Local custom name")))
        }
    }

    @Test fun annotatesBothTrustTunnelTransportsWithoutRelyingOnProfileNames() {
        for (quic in listOf(false, true)) {
            val link = "trusttunnel://fixture:synthetic@example.invalid:443?quic=$quic"
            assertEquals(ProtocolSpeed.BALANCED, ProtocolSpeed.of(profile(TunnelType.XRAY, link)))
        }
    }

    @Test fun keepsFallbackAndUnknownDistinctFromDirectProtocols() {
        assertEquals(ProtocolSpeed.FALLBACK, ProtocolSpeed.of(profile(TunnelType.SLIPSTREAM_SSH, name = "Mieru")))
        assertEquals(ProtocolSpeed.BALANCED, ProtocolSpeed.of(profile(TunnelType.NAIVE)))
        assertEquals(ProtocolSpeed.REDUCED, ProtocolSpeed.of(profile(TunnelType.SSH)))
        assertNull(ProtocolSpeed.of(profile(TunnelType.XRAY, "unknown://example.invalid")))
    }
}