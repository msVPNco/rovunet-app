package app.slipnet.tunnel

import android.content.Context
import android.os.Build
import app.slipnet.core.TunnelProbe
import kotlinx.coroutines.CompletableDeferred
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.delay
import kotlinx.coroutines.withContext
import kotlinx.coroutines.withTimeoutOrNull
import java.io.File
import java.io.IOException
import java.util.concurrent.TimeUnit

/** The bundled WARP process listens only on loopback. The app owns its lifetime. */
internal class AetherWarp(private val context: Context) {
    companion object {
        private fun executable(context: Context) = File(context.applicationInfo.nativeLibraryDir, "libaether.so")

        fun available(context: Context): Boolean {
            if (Build.VERSION.SDK_INT < Build.VERSION_CODES.Q) return false
            // The upstream armv7 executable is aligned to 4 KiB.
            val supportedPages = android.os.Process.is64Bit() ||
                android.system.Os.sysconf(android.system.OsConstants._SC_PAGESIZE) == 4096L
            return supportedPages && executable(context).canExecute()
        }
    }

    @Volatile private var process: Process? = null

    fun isRunning(): Boolean = process?.isAlive == true

    suspend fun start(frontendPort: Int): Int = withContext(Dispatchers.IO) {
        check(available(context)) { "Aether WARP needs a bundled engine and Android 10 or later" }
        val binary = executable(context)
        check(AetherWarpEngine.matchesPin(binary)) { "Aether WARP engine verification failed" }
        val directory = File(context.noBackupFilesDir, "aether-warp")
        check(directory.isDirectory || directory.mkdir()) { "Could not open private WARP storage" }
        val builder = ProcessBuilder(AetherWarpEngine.command(binary, directory))
            .directory(directory)
            .redirectErrorStream(true)
        builder.environment().apply {
            clear()
            put("HOME", directory.absolutePath)
            put("PATH", "/system/bin")
        }
        val child = synchronized(this@AetherWarp) {
            check(process == null) { "Aether WARP is already running" }
            builder.start().also { process = it }
        }
        var ready = false
        try {
            child.outputStream.close()
            val listener = CompletableDeferred<Int>()
            Thread({
                try {
                    child.inputStream.bufferedReader().useLines { lines ->
                        lines.forEach { line ->
                            AetherWarpEngine.listenerPort(line)?.let { listener.complete(it) }
                        }
                    }
                } catch (_: IOException) {
                    // The launcher or Android may close the pipe during teardown.
                } finally {
                    listener.completeExceptionally(IllegalStateException("Aether WARP stopped before opening its proxy"))
                }
            }, "aether-status").apply { isDaemon = true }.start()
            val port = withTimeoutOrNull(60_000) {
                val bound = listener.await()
                check(bound != frontendPort) { "Aether WARP local port is busy" }
                val targets = listOf(TunnelProbe.HOST, TunnelProbe.FALLBACK_HOST)
                var attempt = 0
                while (child.isAlive && process === child) {
                    try {
                        TunnelProbe.measureCancellable(bound, null, null, targets[attempt++ % targets.size], 2500)
                        return@withTimeoutOrNull bound
                    } catch (_: IOException) {
                        // Allow the engine to finish starting before trying the other endpoint.
                    } catch (_: IllegalStateException) {
                        // A SOCKS refusal or an unexpected HTTP status is also an unsuccessful probe.
                    }
                    delay(400)
                }
                null
            }
            check(port != null && child.isAlive && process === child) {
                "Aether WARP could not verify an internet connection"
            }
            ready = true
            port
        } finally {
            if (!ready) synchronized(this@AetherWarp) {
                if (process === child) stop()
            }
        }
    }

    @Synchronized
    fun stop() {
        val child = process ?: return
        if (child.isAlive) {
            child.destroy()
            if (!child.waitFor(350, TimeUnit.MILLISECONDS)) {
                child.destroyForcibly()
                child.waitFor(350, TimeUnit.MILLISECONDS)
            }
        }
        process = null
    }
}
