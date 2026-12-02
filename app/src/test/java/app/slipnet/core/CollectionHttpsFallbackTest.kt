package app.slipnet.core

import app.slipnet.domain.model.PingPresentation
import app.slipnet.domain.model.PingResult
import app.slipnet.domain.model.ProbeCache
import java.net.SocketTimeoutException
import kotlinx.coroutines.runBlocking
import org.junit.Assert.*
import org.junit.Test

class CollectionHttpsFallbackTest {
    @Test fun manualTestCanVerifyTrafficWhenBoth204EndpointsFail() = runBlocking {
        for (successTarget in listOf(1, 3)) {
            val targets = mutableListOf<String>()
            val result = TunnelProbe.sample({}, successTarget, allowControlFallback = true) { host ->
                targets += host
                if (host != TunnelProbe.CONTROL_HOST) throw SocketTimeoutException()
                67L
            }
            assertEquals(listOf(TunnelProbe.HOST, TunnelProbe.FALLBACK_HOST, TunnelProbe.CONTROL_HOST), targets)
            assertEquals(ProbeSummary(67L, 0L, 1, 3), result.summary)
            assertEquals("/robots.txt", TunnelProbe.targetPath(TunnelProbe.CONTROL_HOST))
            assertEquals(200, TunnelProbe.targetStatus(TunnelProbe.CONTROL_HOST))
            assertEquals(204, TunnelProbe.targetStatus(TunnelProbe.FALLBACK_HOST))
        }
    }

    @Test fun callersWithoutControlFallbackKeepTheTwoOriginalTargets() = runBlocking {
        val targets = mutableListOf<String>()
        val result = TunnelProbe.sample({}, successTarget = 1) { host ->
            targets += host
            throw SocketTimeoutException()
        }
        assertEquals(listOf(TunnelProbe.HOST, TunnelProbe.FALLBACK_HOST), targets)
        assertNull(result.summary)
    }

    @Test fun aSkippedQuickProbeKeepsOnlyFreshHttpsEvidenceFromTheSameRoute() {
        val verified = PingResult.Success(67L, verified = true, measuredAt = 1000)
        val cohort = PingPresentation.Cohort("https:3", "https://github.com/robots.txt", "current-wifi")
        val sample = PingPresentation.Sample(verified, cohort)
        assertEquals(verified, ProbeCache.verifiedForRoute(sample, "current-wifi", now = 1001))
        assertNull(ProbeCache.verifiedForRoute(sample, "mobile-data", now = 1001))
        assertNull(ProbeCache.verifiedForRoute(sample, "current-wifi", now = 301001))
        assertNull(ProbeCache.verifiedForRoute(null, "current-wifi", now = 1001))
        assertNull(ProbeCache.verifiedForRoute(sample.copy(result = verified.copy(verified = false)), "current-wifi", now = 1001))
    }
}
