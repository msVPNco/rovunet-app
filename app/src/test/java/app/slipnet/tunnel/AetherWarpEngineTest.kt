package app.slipnet.tunnel

import app.slipnet.data.export.ConfigExporter
import app.slipnet.data.export.ConfigImporter
import app.slipnet.data.export.ImportResult
import app.slipnet.domain.model.ServerProfile
import app.slipnet.domain.model.TunnelType
import java.io.File
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNull
import org.junit.Test

class AetherWarpEngineTest {
    @Test
    fun onlyStartsDirectWarpWithMandatoryTlsCheckingAndLoopbackSocks() {
        val binary = File("/app/lib/libaether.so")
        val state = File("/app/private/aether-warp")
        assertEquals(
            listOf(
                binary.path, "--masque", "--h2", "--turbo", "-4", "--tls-verify",
                "--bind", "127.0.0.1:0", "--log-level", "info",
                "--config", File(state, "aether.toml").path,
                "--masque-config", File(state, "masque.toml").path
            ),
            AetherWarpEngine.command(binary, state)
        )
    }

    @Test
    fun acceptsOnlyTheBoundLoopbackPortReportedByTheEngine() {
        val message = "[2026-12-30T06:00:00Z INFO  aether::socks] [+] socks5 server listening on "
        assertEquals(19087, AetherWarpEngine.listenerPort(message + "127.0.0.1:19087"))
        assertNull(AetherWarpEngine.listenerPort(message + "0.0.0.0:19087"))
        assertNull(AetherWarpEngine.listenerPort(message + "127.0.0.1:65536"))
        assertNull(AetherWarpEngine.listenerPort("[INFO aether::account] " + message))
    }

    @Test
    fun aSavedWarpProfileRoundTripsWithoutAnEndpointOrCredentials() {
        val link = ConfigExporter().exportSingleProfile(
            ServerProfile(name = "Aether · WARP", tunnelType = TunnelType.AETHER_WARP)
        )
        val profile = (ConfigImporter().parseAndImport(link) as ImportResult.Success).profiles.single()
        assertEquals(TunnelType.AETHER_WARP, profile.tunnelType)
        assertEquals("", profile.domain)
        assertNull(profile.socksPassword)
    }

    @Test
    fun anUnverifiedPayloadIsRejected() {
        val file = File.createTempFile("aether-test", ".so")
        try {
            file.writeText("modified engine")
            assertFalse(AetherWarpEngine.matchesPin(file))
        } finally {
            file.delete()
        }
    }
}
