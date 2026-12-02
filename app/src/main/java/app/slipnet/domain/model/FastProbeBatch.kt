package app.slipnet.domain.model

import java.util.concurrent.atomic.AtomicInteger
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.TimeoutCancellationException
import kotlinx.coroutines.coroutineScope
import kotlinx.coroutines.currentCoroutineContext
import kotlinx.coroutines.ensureActive
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext
import kotlinx.coroutines.withTimeout

/**
 * Reachability pass over many profiles with a small, fixed number of workers.
 *
 * This is the cheap half of the two-tier design described in ADR 0006: it never
 * opens a tunnel, so its result can be a TCP connect or a protocol handshake but
 * never "verified". A single probe failure is one profile's result, not the end
 * of the batch; cancellation still propagates so leaving the screen stops it.
 *
 * Each probe runs on [Dispatchers.IO] under its own deadline, so a probe that
 * blocks in a socket call cannot hold the caller's thread or stall the batch.
 */
object FastProbeBatch {
    /** Enough to finish a few hundred entries in seconds without flooding a phone radio. */
    const val DEFAULT_WORKERS = 16

    /** Socket timeout for a quick TCP connect; slow paths should not set the default. */
    const val DEFAULT_TIMEOUT_MS = 2_500

    /**
     * Backstop for one probe. A protocol handshake to a distant server can take
     * longer than a TCP connect, so this stays well above [DEFAULT_TIMEOUT_MS]
     * and only catches a probe that never returns at all.
     */
    const val DEFAULT_DEADLINE_MS = 6_000

    fun workersFor(setting: Int): Int = setting.coerceIn(1, 32)

    suspend fun run(
        profiles: List<ServerProfile>,
        workers: Int = DEFAULT_WORKERS,
        deadlineMs: Int = DEFAULT_DEADLINE_MS,
        probe: suspend (ServerProfile) -> PingResult,
        onResult: suspend (ServerProfile, PingResult) -> Unit
    ) {
        if (profiles.isEmpty()) return
        val next = AtomicInteger(0)
        val count = workersFor(workers).coerceAtMost(profiles.size)
        val deadline = deadlineMs.coerceIn(250, 60_000).toLong()
        coroutineScope {
            List(count) {
                launch {
                    while (true) {
                        val index = next.getAndIncrement()
                        if (index >= profiles.size) break
                        val profile = profiles[index]
                        currentCoroutineContext().ensureActive()
                        val result = try {
                            withTimeout(deadline) {
                                withContext(Dispatchers.IO) { probe(profile) }
                            }
                        } catch (_: TimeoutCancellationException) {
                            PingResult.Error("Timeout")
                        } catch (cancelled: CancellationException) {
                            throw cancelled
                        } catch (error: Exception) {
                            PingResult.Error(error.message?.take(20) ?: "Failed")
                        }
                        onResult(profile, result)
                    }
                }
            }.forEach { it.join() }
        }
    }
}
