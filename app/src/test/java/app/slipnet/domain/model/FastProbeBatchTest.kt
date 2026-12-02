package app.slipnet.domain.model

import java.util.Collections
import java.util.concurrent.atomic.AtomicInteger
import kotlinx.coroutines.delay
import kotlinx.coroutines.runBlocking
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Test

class FastProbeBatchTest {
    private fun profiles(count: Int) = (1..count).map { ServerProfile(name = "p$it") }

    @Test
    fun neverRunsMoreThanTheWorkerCount() = runBlocking {
        val active = AtomicInteger(0)
        val peak = AtomicInteger(0)
        val results = Collections.synchronizedList(mutableListOf<PingResult>())
        FastProbeBatch.run(
            profiles = profiles(40),
            workers = 5,
            probe = {
                val now = active.incrementAndGet()
                peak.updateAndGet { old -> maxOf(old, now) }
                delay(5)
                active.decrementAndGet()
                PingResult.Success(1, quick = true)
            },
            onResult = { _, result -> results += result }
        )
        assertEquals(40, results.size)
        assertTrue("peak ${peak.get()}", peak.get() <= 5)
    }

    @Test
    fun oneFailureDoesNotEndTheBatch() = runBlocking {
        val results = Collections.synchronizedList(mutableListOf<PingResult>())
        FastProbeBatch.run(
            profiles = profiles(6),
            workers = 2,
            probe = { profile ->
                if (profile.name == "p3") throw IllegalStateException("boom")
                PingResult.Success(2, quick = true)
            },
            onResult = { _, result -> results += result }
        )
        assertEquals(6, results.size)
        assertEquals(1, results.count { it is PingResult.Error })
    }

    @Test
    fun aProbeThatOverrunsItsDeadlineBecomesATimeout() = runBlocking {
        val results = Collections.synchronizedList(mutableListOf<PingResult>())
        FastProbeBatch.run(
            profiles = profiles(2),
            workers = 2,
            deadlineMs = 250,
            probe = { delay(5_000); PingResult.Success(1, quick = true) },
            onResult = { _, result -> results += result }
        )
        assertEquals(2, results.size)
        assertTrue(results.all { it is PingResult.Error && it.message == "Timeout" })
    }

    @Test
    fun emptyInputDoesNothing() = runBlocking {
        var called = false
        FastProbeBatch.run(emptyList(), 8, probe = { PingResult.Pending }, onResult = { _, _ -> called = true })
        assertEquals(false, called)
    }

    @Test
    fun workerSettingIsBounded() {
        assertEquals(1, FastProbeBatch.workersFor(0))
        assertEquals(32, FastProbeBatch.workersFor(1000))
        assertEquals(16, FastProbeBatch.workersFor(16))
    }
}
