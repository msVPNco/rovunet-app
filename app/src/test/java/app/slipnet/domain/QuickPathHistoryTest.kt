package app.slipnet.domain

import app.slipnet.domain.model.*
import org.junit.Assert.assertEquals
import org.junit.Test

class QuickPathHistoryTest {
    private val fast = ServerProfile(id = 1, name = "Fast", domain = "one.invalid", tunnelType = TunnelType.SSH)
    private val stable = fast.copy(id = 2, domain = "two.invalid")
    private val dns = fast.copy(id = 3, domain = "dns.invalid", tunnelType = TunnelType.DNSTT)

    @Test fun verifiedReliabilityTakesPriorityOverOneLowLatencySample() {
        val history = QuickPathHistory()
        history.record("wifi", fast, 20, 1_000)
        history.record("wifi", fast, null, 2_000)
        history.record("wifi", stable, 120, 2_000)
        history.record("wifi", stable, 110, 3_000)
        assertEquals(listOf(stable, fast), history.order("wifi", listOf(fast, stable), 17_000))
    }

    @Test fun resultsFollowThePhysicalNetworkAndEditedSettingsDoNotInheritFailures() {
        val history = QuickPathHistory()
        history.record("wifi", fast, null, 1)
        assertEquals(listOf(stable), history.order("wifi", listOf(fast, stable), 2))
        assertEquals(listOf(fast, stable), history.order("cellular", listOf(fast, stable), 2))
        val changed = fast.copy(domain = "new.invalid")
        assertEquals(listOf(changed, stable), history.order("wifi", listOf(changed, stable), 2))
    }

    @Test fun refreshedPanelEndpointDoesNotInheritPreviousPortEvidence() {
        val history = QuickPathHistory()
        val previous = fast.copy(tunnelType = TunnelType.XRAY, coreLink = "trojan://fixture@server.invalid:25440")
        val refreshed = previous.copy(coreLink = "trojan://fixture@server.invalid:25441")
        history.record("wifi", previous, null, 1)
        assertEquals(emptyList<ServerProfile>(), history.order("wifi", listOf(previous), 2))
        assertEquals(listOf(refreshed), history.order("wifi", listOf(refreshed), 2))
    }

    @Test fun consecutiveFailuresDelayRetryAndSuccessClearsBackoff() {
        val history = QuickPathHistory()
        history.record("wifi", fast, null, 1_000)
        history.record("wifi", fast, null, 16_000)
        assertEquals(emptyList<ServerProfile>(), history.order("wifi", listOf(fast), 45_999))
        assertEquals(listOf(fast), history.order("wifi", listOf(fast), 46_000))
        history.record("wifi", fast, 42, 46_000)
        assertEquals(listOf(fast), history.order("wifi", listOf(fast), 46_001))
    }

    @Test fun dnsStaysBehindDirectPathsAndExpiredEvidenceLosesPriority() {
        val history = QuickPathHistory()
        history.record("wifi", dns, 2, 1)
        history.record("wifi", stable, 5, 1)
        assertEquals(listOf(stable, fast, dns), history.order("wifi", listOf(dns, fast, stable), 2))
        assertEquals(listOf(fast, stable, dns), history.order("wifi", listOf(dns, fast, stable), 86_400_002))
    }
}
