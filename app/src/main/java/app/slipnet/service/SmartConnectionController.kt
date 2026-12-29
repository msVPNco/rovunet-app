package app.slipnet.service

import android.content.Context
import android.net.ConnectivityManager
import android.net.NetworkCapabilities
import android.os.PowerManager
import android.os.SystemClock
import app.slipnet.R
import app.slipnet.core.TunnelProbe
import app.slipnet.data.local.datastore.PreferencesDataStore
import app.slipnet.domain.model.*
import app.slipnet.domain.repository.ProfileRepository
import dagger.hilt.android.qualifiers.ApplicationContext
import javax.inject.Inject
import javax.inject.Singleton
import kotlinx.coroutines.*
import kotlinx.coroutines.flow.*

/** Explicit collection opt-in. Every manual manager command cancels this owner. */
@Singleton
class SmartConnectionController @Inject constructor(
    @ApplicationContext private val context: Context,
    private val connection: VpnConnectionManager,
    private val repository: ProfileRepository,
    private val preferences: PreferencesDataStore,
    private val probe: StandaloneCoreProbe,
    private val monitor: ActivePathMonitor
) {
    data class Status(val running: Boolean = false, val message: Int = 0, val index: Int = 0, val total: Int = 0)
    private val scope = CoroutineScope(SupervisorJob() + Dispatchers.Main.immediate)
    private val store = context.getSharedPreferences("rovunet_smart_paths", Context.MODE_PRIVATE)
    private val network = context.getSystemService(ConnectivityManager::class.java)
    private val power = context.getSystemService(PowerManager::class.java)
    private var job: Job? = null
    private var generation = 0L
    private val cursor = mutableMapOf<String, Int>()
    private val pathHistory = QuickPathHistory()
    private val _status = MutableStateFlow(Status())
    val status: StateFlow<Status> = _status.asStateFlow()
    private val _results = MutableStateFlow<Map<Long, PingResult>>(emptyMap())
    val results: StateFlow<Map<Long, PingResult>> = _results.asStateFlow()
    init { connection.cancelAutomatic = ::cancel }
    fun mode(key: String): SmartPathPolicy.Mode = SmartPathPolicy.Mode.entries.getOrElse(store.getInt(key, 0)) { SmartPathPolicy.Mode.MANUAL }
    fun setMode(key: String, mode: SmartPathPolicy.Mode) { cancel(); store.edit().putInt(key, mode.ordinal).apply() }
    fun cancel() { generation++; job?.cancel(); job = null; _status.value = Status() }
    fun clearResults() { _results.value = emptyMap() }
    private fun physicalNetwork(): String? = network?.let(PhysicalNetworkRoute::snapshot)
    private suspend fun members(key: String) = repository.getAllProfiles().first().filter {
        ProfileCollections.key(it) == key && !it.needsCredentials && !it.isExpired &&
            (it.boundDeviceId.isEmpty() || it.boundDeviceId == connection.getDeviceId()) &&
            it.tunnelType != TunnelType.DOH && it.tunnelType != TunnelType.OPENVPN
    }.sortedByDescending { it.lastConnectedAt }
    private fun recordSetupFailure(route: String, profile: ServerProfile) {
        if (route == physicalNetwork()) pathHistory.record(route, profile, null, SystemClock.elapsedRealtime())
    }

    private fun record(route: String, profile: ServerProfile, value: Long?) {
        if (route != physicalNetwork()) return
        pathHistory.record(route, profile, value, SystemClock.elapsedRealtime())
        _results.value = _results.value + (profile.id to if (value == null) PingResult.Error("HTTPS_FAILED")
            else PingResult.Success(value, verified = true, quick = true))
    }
    private data class LivePing(val ms: Long, val host: String)
    private suspend fun live(profile: ServerProfile, session: Long): LivePing? {
        val sample = monitor.measure(profile, session) ?: return null
        return sample.ms?.let { LivePing(it, sample.host) }
    }

    private suspend fun disconnectOwned(session: Long) {
        if (session <= 0 || !connection.ownsSession(session)) return
        connection.disconnect(expectedSessionId = session, automatic = true)
        withTimeout(25_000) { connection.awaitSessionDisconnected(session) }
        connection.finishProbe(session)
    }
    private suspend fun establish(profile: ServerProfile): Long {
        val id = connection.connect(profile, allowTrustPrompt = false, automatic = true)
        if (id <= 0) return 0
        var ready = false
        try {
            val state = withTimeoutOrNull(ProbePolicy.forProfile(profile).setupMs) {
                connection.connectionState.first { it is ConnectionState.Connected || it is ConnectionState.Error || it is ConnectionState.Disconnected }
            }
            ready = state is ConnectionState.Connected && state.profile.id == profile.id && connection.ownsSession(id)
            return if (ready) id else 0
        } finally { if (!ready) withContext(NonCancellable) { disconnectOwned(id) } }
    }

    fun start(key: String, replaceCurrent: Boolean = false) {
        val selectedMode = mode(key)
        if (selectedMode == SmartPathPolicy.Mode.MANUAL || (!replaceCurrent && !connection.connectionState.value.isDisconnected)) return
        cancel()
        val owner = generation
        job = scope.launch {
            var ownedSession = 0L
            var established = false
            try {
                if (replaceCurrent && !connection.connectionState.value.isDisconnected) {
                    ownedSession = connection.currentSessionId
                    disconnectOwned(ownedSession)
                    ownedSession = 0L
                    ensureActive()
                }
                var current: ServerProfile? = null
                val list = members(key)
                val route = physicalNetwork()
                if (route == null) { _status.value = Status(message = R.string.alpha17_offline); return@launch }
                val offset = (cursor[key] ?: 0).coerceAtMost((list.size - 1).coerceAtLeast(0))
                val rotated = list.drop(offset) + list.take(offset)
                val candidates = pathHistory.order(route, rotated, SystemClock.elapsedRealtime()).take(SmartPathPolicy.MAX_CANDIDATES)
                cursor[key] = if (list.isEmpty()) 0 else (offset + candidates.size) % list.size
                for ((index, candidate) in candidates.withIndex()) {
                    ensureActive()
                    if (owner != generation) return@launch
                    if (route != physicalNetwork()) {
                        clearResults()
                        _status.value = Status(message = R.string.probe_changed)
                        return@launch
                    }
                    _status.value = Status(true, R.string.alpha17_trying, index + 1, candidates.size)
                    val profile = repository.getProfileById(candidate.id) ?: continue
                    ownedSession = establish(profile)
                    if (ownedSession == 0L) { recordSetupFailure(route, profile); continue }
                    val delay = live(profile, ownedSession)
                    if (route != physicalNetwork()) {
                        clearResults()
                        _status.value = Status(message = R.string.probe_changed)
                        return@launch
                    }
                    record(route, profile, delay?.ms)
                    if (delay != null) { current = profile; established = true; break }
                    disconnectOwned(ownedSession); ownedSession = 0
                }
                if (current == null) { _status.value = Status(message = R.string.alpha17_exhausted); return@launch }
                var switchedAt = SystemClock.elapsedRealtime()
                while (owner == generation && connection.ownsSession(ownedSession)) {
                    _status.value = Status(true, R.string.alpha17_monitoring)
                    // A real service failure wakes this immediately. Screen-off idle causes no extra probes.
                    val failed = withTimeoutOrNull(SmartPathPolicy.CYCLE_MS) {
                        connection.connectionState.first { it is ConnectionState.Error || it is ConnectionState.Disconnected }
                    }
                    if (owner != generation || !connection.ownsSession(ownedSession)) break
                    if (physicalNetwork() == null) { _status.value = Status(true, R.string.alpha17_offline); delay(10_000); continue }
                    if (failed == null && !monitor.visible) continue
                    val stamp = physicalNetwork() ?: continue
                    val active = current ?: break
                    val sample = if (failed == null) monitor.measure(active, ownedSession) else null
                    val currentDelay = sample?.health?.medianMs
                    if (stamp != physicalNetwork()) { clearResults(); continue }
                    if (sample != null) {
                        when (val result = sample.result) {
                            is PingResult.Success -> if (result.verified) record(stamp, active, result.latencyMs) else Unit
                            is PingResult.Error -> record(stamp, active, null)
                            else -> Unit
                        }
                    }
                    if (failed == null) {
                        if (sample == null || !sample.health.unstable) { continue }
                        if (selectedMode == SmartPathPolicy.Mode.FAILOVER && sample.health.failed < 3) continue
                    }
                    val needsRecovery = failed != null || (sample?.health?.failed ?: 0) >= 3
                    val options = if (!ProbeBypass.allows(ownedSession)) emptyList() else members(key).filter {
                        it.id != active.id && probe.supports(it) && SmartPathPolicy.independentCandidatesCompatible(active, it) &&
                            (needsRecovery || ProfileCollections.isDns(it) == ProfileCollections.isDns(active))
                    }
                    val start = (cursor[key] ?: 0).coerceAtMost((options.size - 1).coerceAtLeast(0))
                    val rotatedOptions = options.drop(start) + options.take(start)
                    val shortlist = pathHistory.order(stamp, rotatedOptions, SystemClock.elapsedRealtime()).take(SmartPathPolicy.MAX_CANDIDATES)
                    if (options.isNotEmpty()) cursor[key] = (start + shortlist.size) % options.size
                    var replacement: ServerProfile? = null
                    withTimeoutOrNull(45_000L) {
                    for (candidate in shortlist) {
                        val session = ownedSession
                        app.slipnet.util.ConnectionDiagnostics.record(app.slipnet.util.ConnectionDiagnostics.Event.SMART_CANDIDATE, session)
                        val result = probe.measure(candidate, sample?.host ?: TunnelProbe.HOST) {
                            owner == generation && connection.ownsSession(session) && stamp == physicalNetwork() &&
                                ProbeBypass.allows(session)
                        }
                        if (stamp != physicalNetwork()) { clearResults(); break }
                        record(stamp, candidate, result)
                        if (result != null && (needsRecovery || currentDelay != null && SmartPathPolicy.better(currentDelay, result,
                                SystemClock.elapsedRealtime() - switchedAt))) { replacement = candidate; break }
                    }
                    }
                    val chosen = replacement
                    if (chosen != null && owner == generation && stamp == physicalNetwork()) {
                        app.slipnet.util.ConnectionDiagnostics.record(app.slipnet.util.ConnectionDiagnostics.Event.SMART_SWITCH, ownedSession)
                        _status.value = Status(true, R.string.alpha17_switching)
                        established = false
                        disconnectOwned(ownedSession); ownedSession = 0
                        ownedSession = establish(chosen)
                        if (ownedSession == 0L) {
                            ownedSession = establish(active)
                            if (ownedSession != 0L && live(active, ownedSession) != null) {
                                current = active; established = true; switchedAt = SystemClock.elapsedRealtime(); continue
                            }
                            if (ownedSession != 0L) { disconnectOwned(ownedSession); ownedSession = 0L }
                            _status.value = Status(message = R.string.alpha17_exhausted); break
                        }
                        val confirmed = live(chosen, ownedSession)
                        record(stamp, chosen, confirmed?.ms)
                        if (confirmed == null) {
                            disconnectOwned(ownedSession); ownedSession = 0
                            // Restore the previously working path once; never recursively restart an unbounded batch.
                            ownedSession = establish(active)
                            if (ownedSession != 0L && live(active, ownedSession) != null) {
                                current = active; established = true; switchedAt = SystemClock.elapsedRealtime(); continue
                            }
                            if (ownedSession != 0L) { disconnectOwned(ownedSession); ownedSession = 0L }
                            _status.value = Status(message = R.string.alpha17_exhausted)
                            return@launch
                        }
                        current = chosen; established = true; switchedAt = SystemClock.elapsedRealtime()
                    } else if (needsRecovery) {
                        established = false
                        disconnectOwned(ownedSession); ownedSession = 0
                        var recovered: ServerProfile? = null
                        val recoverable = pathHistory.order(stamp, members(key).filter { it.id != active.id }, SystemClock.elapsedRealtime())
                        for (candidate in recoverable.take(SmartPathPolicy.MAX_CANDIDATES)) {
                            ensureActive()
                            if (owner != generation || stamp != physicalNetwork()) break
                            ownedSession = establish(candidate)
                            if (ownedSession == 0L) { recordSetupFailure(stamp, candidate); continue }
                            val measured = live(candidate, ownedSession)
                            record(stamp, candidate, measured?.ms)
                            if (measured != null && stamp == physicalNetwork()) { recovered = candidate; break }
                            disconnectOwned(ownedSession); ownedSession = 0L
                        }
                        if (recovered != null) { current = recovered; established = true; switchedAt = SystemClock.elapsedRealtime(); continue }
                        _status.value = Status(message = R.string.alpha17_exhausted)
                        return@launch
                    }
                }
            } catch (e: CancellationException) { throw e
            } catch (_: Exception) { if (owner == generation) _status.value = Status(message = R.string.alpha17_exhausted)
            } finally {
                // Canceling during setup drains only our own unfinished session; never a later manual owner.
                if (!established) withContext(NonCancellable) { disconnectOwned(ownedSession) }
                if (owner == generation) _status.value = _status.value.copy(running = false)
            }
        }
    }
}
