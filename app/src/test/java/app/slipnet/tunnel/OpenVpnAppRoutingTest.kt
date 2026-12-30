package app.slipnet.tunnel

import org.junit.Assert.*
import org.junit.Test

class OpenVpnAppRoutingTest {
    private val own = "app.veyra.client"
    private val allowed = mutableListOf<String>()
    private val excluded = mutableListOf<String>()

    private fun apply(allowOnly: Boolean, apps: List<String>) = configureOpenVpnAppRouting(
        own, allowOnly, apps,
        allow = { app ->
            check(excluded.isEmpty()) { "Android rejects mixing allowed and excluded applications" }
            (app != "fixture.missing").also { if (it) allowed += app }
        },
        exclude = { app ->
            check(allowed.isEmpty()) { "Android rejects mixing allowed and excluded applications" }
            excluded += app
        }
    )

    @Test fun allowOnlyNeverAddsAnExclusionAndInstallsEverySelectedApp() {
        assertTrue(apply(true, listOf(own, "fixture.browser", "fixture.missing", "fixture.mail", "fixture.browser")))
        assertEquals(listOf("fixture.browser", "fixture.mail"), allowed)
        assertTrue(excluded.isEmpty())
    }

    @Test fun emptyOrUninstalledAllowListDoesNotFallBackToAllApps() {
        assertFalse(apply(true, listOf(own, "fixture.missing")))
        assertFalse(apply(true, emptyList()))
        assertTrue(allowed.isEmpty())
        assertTrue(excluded.isEmpty())
    }

    @Test fun fullTunnelAndDisallowModeAlwaysExcludeTheTransportProcess() {
        assertTrue(apply(false, emptyList()))
        assertEquals(listOf(own), excluded)
        excluded.clear()
        assertTrue(apply(false, listOf("fixture.browser", own, "fixture.browser")))
        assertEquals(listOf(own, "fixture.browser"), excluded)
        assertTrue(allowed.isEmpty())
    }
}
