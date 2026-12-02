package app.slipnet.domain.model

import org.junit.Assert.assertEquals
import org.junit.Test

class CollectionProbeSummaryTest {
    @Test fun countsAllThirtyPathsExactlyOnce() {
        val now = 500_000L
        val results = List(2) { PingResult.Success(500, verified = true, measuredAt = now, quick = true) } +
            List(16) { PingResult.Success(120, quick = true, measuredAt = now) } +
            List(2) { PingResult.Success(80, quick = true, handshake = true, measuredAt = now) } +
            List(8) { PingResult.Skipped } +
            listOf(PingResult.Pending, PingResult.Success(80, quick = true, measuredAt = now - 300_001))
        val summary = CollectionProbeSummary.from(results, 30, now)
        assertEquals(CollectionProbeSummary(2, 16, 2, 0, 10), summary)
        assertEquals(20, summary.passed)
        assertEquals(30, summary.passed + summary.failed + summary.incomplete)
    }
}
