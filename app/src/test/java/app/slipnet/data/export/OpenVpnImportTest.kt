package app.slipnet.data.export

import app.slipnet.domain.model.TunnelType
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Test

/** ovpn:// links as subscription panels publish them in their ovpnConfigs array. */
class OpenVpnImportTest {
    private val importer = ConfigImporter()
    private val device = "fixture-device-01"

    private val profile = """
        client
        dev tun
        proto udp
        remote vpn.example.invalid 1194
        resolv-retry infinite
        nobind
        remote-cert-tls server
        cipher AES-256-GCM
        <ca>
        -----BEGIN CERTIFICATE-----
        fixture-ca
        -----END CERTIFICATE-----
        </ca>
        <cert>
        -----BEGIN CERTIFICATE-----
        fixture-cert
        -----END CERTIFICATE-----
        </cert>
        <key>
        -----BEGIN PRIVATE KEY-----
        fixture-key
        -----END PRIVATE KEY-----
        </key>
    """.trimIndent()

    private fun link(config: String, name: String? = null, urlSafe: Boolean = false, rawName: Boolean = false): String {
        var encoded = java.util.Base64.getEncoder().encodeToString(config.toByteArray(Charsets.UTF_8))
        if (urlSafe) encoded = encoded.replace('+', '-').replace('/', '_')
        // A URI fragment percent-encodes a space as %20; '+' is a literal plus.
        // rawName covers panels that put the display name in unescaped.
        val fragment = name?.let {
            "#" + if (rawName) it else java.net.URLEncoder.encode(it, "UTF-8").replace("+", "%20")
        }.orEmpty()
        return "ovpn://$encoded$fragment"
    }

    private fun success(input: String): ImportResult.Success {
        val result = importer.parseAndImport(input, localDeviceId = device)
        assertTrue(result.toString(), result is ImportResult.Success)
        return result as ImportResult.Success
    }

    @Test
    fun ovpnLinkImportsTheProfileVerbatim() {
        val imported = success(link(profile, "Panel OpenVPN")).profiles.single()
        assertEquals(TunnelType.OPENVPN, imported.tunnelType)
        assertEquals("Panel OpenVPN", imported.name)
        assertEquals("vpn.example.invalid", imported.domain)
        assertEquals(profile, imported.ovpnConfig)
    }

    @Test
    fun tcpQuickProbeUsesTheExplicitRemoteWithoutAssumingUdpOrProxySupport() {
        val tcp = profile.replace("proto udp", "proto tcp-client")
        assertEquals("vpn.example.invalid" to 1194, ConfigSchemes.openVpnTcpTarget(tcp))
        assertEquals("2001:db8::1" to 443, ConfigSchemes.openVpnTcpTarget(
            "client\nremote [2001:db8::1] 443 tcp6-client"))
        assertEquals(null, ConfigSchemes.openVpnTcpTarget(profile))
        assertEquals(null, ConfigSchemes.openVpnTcpTarget(tcp + "\nremote alternate.example.invalid 443"))
        assertEquals(null, ConfigSchemes.openVpnTcpTarget(tcp + "\nhttp-proxy proxy.example.invalid 8080"))
        assertEquals(null, ConfigSchemes.openVpnTcpTarget(tcp.replace("1194", "99999")))
    }

    @Test
    fun urlSafeBase64IsAccepted() {
        val imported = success(link(profile, urlSafe = true)).profiles.single()
        assertEquals(TunnelType.OPENVPN, imported.tunnelType)
        assertEquals(profile, imported.ovpnConfig)
    }

    @Test
    fun unescapedDisplayNameWithSpacesIsAccepted() {
        val imported = success(link(profile, "Panel OpenVPN", rawName = true)).profiles.single()
        assertEquals("Panel OpenVPN", imported.name)
    }

    @Test
    fun panelJsonOvpnArrayIsImported() {
        val body = """
            {"ovpnConfigs":[{"remark":"Panel entry","uri":"${link(profile, "Panel entry")}"}]}
        """.trimIndent()
        // Panels answer with a typed JSON document; SubscriptionPayload flattens it
        // to the same links a plain-text feed would carry.
        val flattened = app.slipnet.data.subscription.SubscriptionPayload.read(body)
            .joinToString("\n") { it.link }
        val imported = success(flattened).profiles.single()
        assertEquals(TunnelType.OPENVPN, imported.tunnelType)
        assertEquals("Panel entry", imported.name)
        assertEquals(profile, imported.ovpnConfig)
    }

    @Test
    fun payloadThatIsNotAnOpenVpnProfileIsRejected() {
        val result = importer.parseAndImport(link("not a vpn profile at all"), localDeviceId = device)
        assertTrue(result.toString(), result is ImportResult.Error)
    }

    @Test
    fun profileWithoutRemoteIsRejected() {
        val withoutRemote = profile.lineSequence().filterNot { it.startsWith("remote ") }.joinToString("\n")
        val result = importer.parseAndImport(link(withoutRemote), localDeviceId = device)
        assertTrue(result.toString(), result is ImportResult.Error)
    }

    @Test
    fun rawOvpnFileIsImportedAsOneProfile() {
        // The same document a device file picker hands us, with Windows-only and
        // comment lines that a phone has no use for.
        val file = profile + "\n" +
            ";block-outside-dns # Remove ';' on Windows OS\n" +
            "route-method exe\n" +
            "route-delay 0\n" +
            "script-security 2\n" +
            "setenv FRIENDLY_NAME \"fixture channel\"\n"
        val imported = success(file).profiles.single()
        assertEquals(TunnelType.OPENVPN, imported.tunnelType)
        assertEquals("vpn.example.invalid", imported.domain)
        assertEquals("vpn.example.invalid", imported.name)
        assertTrue(imported.ovpnConfig.contains("<ca>"))
        assertTrue(imported.ovpnConfig.contains("route-method exe"))
    }

    @Test
    fun rawProfileIsStillImportedWhenItCarriesAnInlineAuthBlock() {
        val withInlineAuth = profile.replace("client\n", "client\n<auth-user-pass>\nfixture-user\nfixture-pass\n</auth-user-pass>\n")
        val imported = success(withInlineAuth).profiles.single()
        assertEquals(TunnelType.OPENVPN, imported.tunnelType)
        assertTrue(imported.ovpnConfig.contains("<auth-user-pass>"))
    }

    @Test
    fun filePickerGateAcceptsARawProfile() {
        // MainScreen only hands the importer what ConfigSchemes.accepts approves;
        // a .ovpn file carries no scheme, so that gate must know the shape.
        assertTrue(ConfigSchemes.accepts(profile))
        assertEquals(false, ConfigSchemes.accepts("hello there, no profile here"))
    }

    @Test
    fun feedOfShareLinksIsNotMistakenForARawProfile() {
        val feed = link(profile, "One") + "\n" + link(profile, "Two")
        val imported = success(feed).profiles
        assertEquals(2, imported.size)
        assertEquals(TunnelType.OPENVPN, imported.first().tunnelType)
    }

    @Test
    fun exportRoundTripsThroughThePanelForm() {
        val imported = success(link(profile, "Round trip")).profiles.single()
        val exported = ConfigExporter().exportSingleProfile(imported)
        assertTrue(exported, exported.startsWith("ovpn://"))
        val restored = success(exported).profiles.single()
        assertEquals(TunnelType.OPENVPN, restored.tunnelType)
        assertEquals("Round trip", restored.name)
        assertEquals(profile, restored.ovpnConfig)
    }
}
