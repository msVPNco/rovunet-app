package app.slipnet.tunnel

import android.net.VpnService
import android.os.SystemClock
import app.slipnet.data.local.datastore.SplitTunnelingMode
import app.slipnet.domain.model.ServerProfile
import app.slipnet.domain.model.TrafficStats
import app.slipnet.util.AppLog as Log
import kotlinx.coroutines.delay

/**
 * Drives the OpenVPN 3 core through its JNI bridge.
 *
 * Unlike the SOCKS-based tunnels this app ships, OpenVPN carries IP packets
 * itself: the core creates the tun interface through [OpenVpnTunBuilder] and
 * there is no tun2socks stage. The core's connect() call blocks, so it runs on
 * a dedicated thread while this object reports progress.
 *
 * Ownership: the native handle is destroyed only by [stop], after the core
 * thread has returned. The worker never frees it, so a natural disconnect and
 * an explicit stop cannot both free the same session.
 */
object OpenVpnBridge {
    private const val TAG = "OpenVpnBridge"

    const val STATE_IDLE = 0
    const val STATE_CONNECTING = 1
    const val STATE_CONNECTED = 2
    const val STATE_FAILED = 3
    const val STATE_STOPPED = 4

    private const val CONNECT_TIMEOUT_MS = 60_000L

    private val lock = Any()
    private var handle = 0L
    private var worker: Thread? = null
    private var generation = 0

    /**
     * True once start() has reported the session connected. The end callback is
     * suppressed before that point, so a fast failure cannot make the service
     * clean up (and free the handle) while start() is still polling it.
     */
    @Volatile
    private var connected = false

    @Volatile
    private var loaded = false
    @Volatile
    private var loadError: String? = null

    /** True when the OpenVPN core is present in this build and can be loaded. */
    fun isAvailable(): Boolean {
        if (loaded) return true
        if (loadError != null) return false
        return try {
            System.loadLibrary("rovunet_openvpn")
            loaded = true
            true
        } catch (t: Throwable) {
            loadError = t.message ?: "librovunet_openvpn.so could not be loaded"
            Log.e(TAG, "OpenVPN core unavailable: $loadError")
            false
        }
    }

    fun unavailableReason(): String = loadError ?: "OpenVPN support is not included in this build"

    /**
     * Prepares and starts the core, returning once the tunnel is connected.
     * [onEnded] fires only if the session ends by itself (server, network or
     * core failure) after a successful start; an explicit [stop] does not call it.
     */
    suspend fun start(
        service: VpnService,
        profile: ServerProfile,
        mtu: Int,
        blockIpv6: Boolean,
        splitEnabled: Boolean,
        splitMode: SplitTunnelingMode,
        splitApps: Collection<String>,
        onEnded: (String?) -> Unit
    ): Result<Unit> {
        if (!isAvailable()) return Result.failure(IllegalStateException(unavailableReason()))
        if (profile.ovpnConfig.isBlank()) {
            return Result.failure(IllegalStateException("This OpenVPN profile has no configuration"))
        }
        stop()

        val tunBuilder = OpenVpnTunBuilder(
            service = service,
            profile = profile,
            mtu = mtu,
            blockIpv6 = blockIpv6,
            splitEnabled = splitEnabled,
            splitMode = splitMode,
            splitApps = splitApps
        )

        val created = nativeCreate(tunBuilder)
        if (created == 0L) {
            return Result.failure(IllegalStateException("OpenVPN core could not be initialized"))
        }
        val prepareError = nativePrepare(created, profile.ovpnConfig, profile.ovpnUsername, profile.ovpnPassword)
        if (prepareError.isNotEmpty()) {
            nativeDestroy(created)
            return Result.failure(IllegalStateException(prepareError))
        }

        // Publish a handle only together with its started worker. A concurrent
        // stop must never free a handle that a not-yet-started worker will use.
        val session = synchronized(lock) { ++generation }
        val thread = Thread({
            val result = try {
                nativeRun(created)
            } catch (t: Throwable) {
                Log.e(TAG, "OpenVPN core thread failed", t)
                1
            }
            val error = if (result != 0) {
                nativeLastError(created).ifBlank { "OpenVPN connection failed" }
            } else {
                null
            }
            logDrained(created)
            val notify = synchronized(lock) { generation == session && connected }
            if (notify) onEnded(error)
        }, "openvpn-core")
        thread.isDaemon = true

        synchronized(lock) {
            if (generation != session || handle != 0L) {
                nativeDestroy(created)
                return Result.failure(IllegalStateException("OpenVPN session was stopped"))
            }
            handle = created
            worker = thread
            connected = false
            thread.start()
        }

        val deadline = SystemClock.elapsedRealtime() + CONNECT_TIMEOUT_MS
        while (SystemClock.elapsedRealtime() < deadline) {
            val failure = synchronized(lock) {
                if (generation != session || handle != created) {
                    return Result.failure(IllegalStateException("OpenVPN session was stopped"))
                }
                when (nativeState(created)) {
                    STATE_CONNECTED -> {
                        connected = true
                        Log.i(TAG, "OpenVPN tunnel connected")
                        return Result.success(Unit)
                    }
                    STATE_FAILED, STATE_STOPPED -> nativeLastError(created).ifBlank { "OpenVPN connection failed" }
                    else -> null
                }
            }
            if (failure != null) {
                stopSession(session)
                return Result.failure(IllegalStateException(failure))
            }
            delay(100)
        }

        stopSession(session)
        return Result.failure(IllegalStateException("OpenVPN connection timed out"))
    }

    /** Stops the running session without notifying the end callback. */
    fun stop() = stopSession(null)

    private fun stopSession(expected: Int?) {
        val current: Long
        val thread: Thread?
        synchronized(lock) {
            if (expected != null && expected != generation) return
            generation += 1
            current = handle
            handle = 0L
            connected = false
            thread = worker
            worker = null
        }
        if (current == 0L) return
        runCatching { nativeStop(current) }
        if (thread != null && thread !== Thread.currentThread()) {
            runCatching { thread.join(5_000) }
        }
        if (thread != null && thread.isAlive) {
            // A slow core still owns this handle after the bounded stop wait.
            Thread({
                thread.join()
                runCatching { nativeDestroy(current) }
            }, "openvpn-cleanup").apply { isDaemon = true }.start()
        } else {
            runCatching { nativeDestroy(current) }
        }
    }

    // Keep a native read and lifetime check under the same lock. stopSession
    // detaches the handle here before stopping/joining outside this lock.
    fun state(): Int = synchronized(lock) {
        if (handle == 0L) STATE_IDLE else nativeState(handle)
    }

    fun stats(): TrafficStats? = synchronized(lock) {
        if (!connected || handle == 0L) return@synchronized null
        TrafficStats.fromOpenVpn(runCatching { nativeStats(handle) }.getOrNull())
    }

    private fun logDrained(current: Long) {
        val lines = runCatching { nativeDrainLogs(current) }.getOrDefault("")
        if (lines.isBlank()) return
        lines.lineSequence().filter { it.isNotBlank() }.forEach { Log.d(TAG, it) }
    }

    // Implemented in app/src/main/cpp/openvpn/openvpn_jni.cpp and bound by name
    // in JNI_OnLoad.
    private external fun nativeCreate(callback: Any): Long
    private external fun nativePrepare(handle: Long, config: String, username: String, password: String): String
    private external fun nativeRun(handle: Long): Int
    private external fun nativeStop(handle: Long)
    private external fun nativeState(handle: Long): Int
    private external fun nativeLastError(handle: Long): String
    private external fun nativeDrainLogs(handle: Long): String
    private external fun nativeStats(handle: Long): LongArray
    private external fun nativeDestroy(handle: Long)
}
