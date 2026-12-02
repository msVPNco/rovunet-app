package app.slipnet.util

import android.content.Context
import android.content.pm.PackageManager
import android.os.Build
import app.slipnet.core.UpdateManifest
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.async
import kotlinx.coroutines.awaitAll
import kotlinx.coroutines.coroutineScope
import kotlinx.coroutines.currentCoroutineContext
import kotlinx.coroutines.ensureActive
import kotlinx.coroutines.withContext
import java.io.File
import kotlinx.coroutines.sync.withLock
import java.security.MessageDigest

data class AppUpdate(val versionName: String, val downloadUrl: String, val releaseNotes: String, val sha256: String, val size: Long)

/** Only HTTPS release assets from this repository; no installation without OS confirmation. */
object UpdateChecker {
    const val RELEASES_URL = UpdateManifest.RELEASES_URL
    private const val API = UpdateManifest.API_URL
    const val CHECK_INTERVAL_MS = 6 * 60 * 60 * 1000L

    private suspend fun readText(route: UpdateNetwork.Route, url: String, maxBytes: Int): String =
        route.get(url) { response ->
            check(response.code == 200) { "Update service unavailable" }
            check(response.body.contentLength() <= maxBytes) { "Update response too large" }
            response.body.byteStream().use { input ->
                val output = java.io.ByteArrayOutputStream()
                val buffer = ByteArray(8192)
                while (true) {
                    currentCoroutineContext().ensureActive()
                    route.ensureRoute()
                    val n = input.read(buffer)
                    if (n < 0) break
                    check(output.size() + n <= maxBytes) { "Update response too large" }
                    output.write(buffer, 0, n)
                }
                String(output.toByteArray(), Charsets.UTF_8)
            }
        }
    suspend fun check(context: Context, currentVersionName: String, includePreview: Boolean): AppUpdate? = withContext(Dispatchers.IO) {
        // A desktop release can be global Latest. Scan the shared feed and select
        // only this Android flavour, preserving the explicit preview preference.
        val route = UpdateNetwork.from(context).route()
        val lite = currentVersionName.endsWith("-lite")
        var newest: org.json.JSONObject? = null
        var page = 1
        while (true) {
            val releases = org.json.JSONArray(readText(route, "$API?per_page=30&page=$page", 3_000_000))
            newest = UpdateManifest.newestPublished(releases, newest, lite, includePreview)
            if (releases.length() < 30) break
            check(++page <= 10) { "Release listing incomplete" }
        }
        val body = newest?.toString() ?: return@withContext null
        val installed = context.packageManager.getPackageInfo(context.packageName, 0)
        @Suppress("DEPRECATION")
        val installedCode = if (Build.VERSION.SDK_INT >= 28) installed.longVersionCode else installed.versionCode.toLong()
        val manifest = UpdateManifest.parse(body, currentVersionName, lite, installedCode) ?: return@withContext null
        val digest = manifest.digest.ifEmpty { UpdateManifest.checksum(readText(route, manifest.checksumsUrl, 64_000), manifest.url) }
        AppUpdate(manifest.version, manifest.url, manifest.notes, digest, manifest.size)
    }
    private val downloadMutex = kotlinx.coroutines.sync.Mutex()
    suspend fun download(context: Context, update: AppUpdate, progress: suspend (Int) -> Unit): File =
        downloadMutex.withLock() {
            downloadLocked(context, update, progress)
        }

    private suspend fun downloadLocked(context: Context, update: AppUpdate, progress: suspend (Int) -> Unit): File = withContext(Dispatchers.IO) {
        require(UpdateManifest.trustedAsset(update.downloadUrl) && update.sha256.matches(Regex("[a-f0-9]{64}")) &&
            update.size in 1..400_000_000)
        val route = UpdateNetwork.from(context).route()
        val folder = File(context.cacheDir, "shared/updates").apply { mkdirs() }
        val staging = File(context.filesDir, "updates").apply { mkdirs() }
        val part = File(staging, "${update.sha256}-${update.size}.part")
        val checkpoint = UpdateCheckpoint(part, update.size, update.sha256)
        val apk = File(folder, "Rovunet-update.apk")
        try {
            downloadBody(route, update, part, checkpoint, progress)
            verifyPackage(context, part)
            route.ensureRoute()
            check(part.renameTo(apk)) { "Could not save APK" }
            runCatching { checkpoint.clear() }
            apk
        } catch (error: IllegalStateException) {
            if (error.message in setOf("APK checksum mismatch", "Unexpected APK size", "Unexpected APK encoding",
                    "Invalid APK", "Wrong application package", "APK signing identity mismatch", "APK is not newer")) checkpoint.clear()
            throw error
        } catch (error: SecurityException) {
            checkpoint.clear()
            throw error
        }
    }
    internal suspend fun downloadBody(route: UpdateNetwork.Route, update: AppUpdate, part: File,
        checkpoint: UpdateCheckpoint? = null, progress: suspend (Int) -> Unit) {
        val segments = if (update.size < 16L * 1024 * 1024) 1 else minOf(4, (update.size / (8 * 1024 * 1024L)).toInt())
        val restored = checkpoint?.load(segments) ?: 0
        try {
            if (restored == 1) downloadSingle(route, update, part, progress, checkpoint)
            else {
                val parallel = segments > 1 && downloadParallel(route, update, part, progress, checkpoint, restored > 1)
                if (!parallel) {
                    if (checkpoint != null) checkpoint.reset(1)
                    else if (part.exists()) check(part.delete()) { "Could not reset APK download" }
                    if (segments > 1) progress(0)
                    downloadSingle(route, update, part, progress, checkpoint)
                }
            }
        } finally { checkpoint?.flush() }
        route.ensureRoute()
        check(part.length() == update.size) { "Unexpected APK size" }
            val hash = MessageDigest.getInstance("SHA-256")
            part.inputStream().use { input ->
                val buffer = ByteArray(256 * 1024)
                while (true) {
                    currentCoroutineContext().ensureActive()
                    val count = input.read(buffer); if (count < 0) break
                    hash.update(buffer, 0, count)
                }
            }
            val actual = hash.digest().joinToString("") { "%02x".format(it) }
            check(MessageDigest.isEqual(actual.toByteArray(), update.sha256.toByteArray())) { "APK checksum mismatch" }
            progress(100)
    }
    private suspend fun downloadSingle(route: UpdateNetwork.Route, update: AppUpdate, part: File,
        progress: suspend (Int) -> Unit, checkpoint: UpdateCheckpoint?) {
            val saved = checkpoint?.offset(0) ?: 0L
            if (saved > 0) progress((saved * 100 / update.size).toInt().coerceAtMost(99))
            if (saved == update.size) return
            var complete = false
            var attempts = 0
            var previous = -1
            while (!complete) {
                currentCoroutineContext().ensureActive()
                route.ensureRoute()
                val offset = checkpoint?.offset(0) ?: part.length().takeIf { it in 0 until update.size } ?: 0L
                try {
                    route.get(update.downloadUrl, offset until update.size) { response ->
                        val partial = response.code == 206
                        check(response.code == 200 || partial) { "Download unavailable" }
                        if (partial) check(app.slipnet.core.UpdateNetworkPolicy.rangeStart(
                            response.header("Content-Range"), offset, update.size)) { "Unexpected APK size" }
                        check(response.header("Content-Encoding").let { it == null || it.equals("identity", true) }) { "Unexpected APK encoding" }
                        val append = partial && offset > 0
                        var total = if (append) offset else 0L
                        if (!append && offset > 0) { checkpoint?.reset(1); previous = -1; progress(0) }
                        if (append && part.length() > offset) java.io.RandomAccessFile(part, "rw").use { it.setLength(offset) }
                        java.io.FileOutputStream(part, append).use { out ->
                            response.body.byteStream().use { input ->
                                val buffer = ByteArray(256 * 1024)
                                while (true) {
                                    currentCoroutineContext().ensureActive()
                                    route.ensureRoute()
                                    val count = input.read(buffer)
                                    if (count < 0) break
                                    total += count
                                    check(total <= update.size) { "Unexpected APK size" }
                                    out.write(buffer, 0, count)
                                    checkpoint?.record(0, total)
                                    val percent = (total * 100 / update.size).toInt().coerceAtMost(99)
                                    if (percent != previous) { previous = percent; progress(percent) }
                                }
                            }
                        }
                        if (total != update.size) throw java.io.EOFException("Incomplete APK")
                        complete = true
                    }
                } catch (error: java.io.IOException) {
                    currentCoroutineContext().ensureActive()
                    route.ensureRoute()
                    // Same-session, bounded retries only. Every resumed byte is covered by the final digest.
                    if (++attempts >= 3 || error is javax.net.ssl.SSLException) throw error
                    kotlinx.coroutines.delay(attempts * 750L)
                }
            }
    }

    private class RangeUnavailable : java.io.IOException()

    private suspend fun downloadParallel(route: UpdateNetwork.Route, update: AppUpdate, part: File,
        progress: suspend (Int) -> Unit, checkpoint: UpdateCheckpoint?, resume: Boolean): Boolean {
        val segments = minOf(4, (update.size / (8 * 1024 * 1024L)).toInt())
        val piece = (update.size + segments - 1) / segments
        val lock = kotlinx.coroutines.sync.Mutex()
        var bytes = if (resume) (0 until segments).sumOf { checkpoint!!.offset(it) - it * piece } else 0L
        var percent = -1
        if (bytes > 0) progress((bytes * 100 / update.size).toInt().coerceAtMost(99))
        suspend fun received(count: Int) = lock.withLock {
            bytes += count
            val next = (bytes * 100 / update.size).toInt().coerceAtMost(99)
            if (next != percent) { percent = next; progress(next) }
        }

        suspend fun copy(response: okhttp3.Response, start: Long, last: Long, save: (Long) -> Unit) {
            check(response.header("Content-Encoding").let { it == null || it.equals("identity", true) }) { "Unexpected APK encoding" }
            val expected = last - start + 1
            check(response.body.contentLength().let { it == -1L || it == expected }) { "Unexpected APK size" }
            java.io.RandomAccessFile(part, "rw").use { file ->
                file.seek(start)
                response.body.byteStream().use { input ->
                    val buffer = ByteArray(256 * 1024)
                    var offset = start
                    while (offset <= last) {
                        currentCoroutineContext().ensureActive()
                        val count = input.read(buffer, 0, minOf(buffer.size.toLong(), last - offset + 1).toInt())
                        if (count < 0) throw java.io.EOFException("Incomplete APK")
                        file.write(buffer, 0, count)
                        offset += count
                        save(offset)
                        received(count)
                    }
                    check(input.read() == -1) { "Unexpected APK size" }
                }
            }
        }
        suspend fun segment(index: Int, start: Long, last: Long, first: okhttp3.Response? = null) {
            var offset = if (resume) checkpoint!!.offset(index) else start
            if (offset > last) return
            repeat(3) { attempt ->
                suspend fun accept(response: okhttp3.Response) {
                    if (response.code in listOf(200, 416, 429)) throw RangeUnavailable()
                    if (response.code in 500..599) throw java.io.IOException("Download unavailable")
                    check(response.code == 206 && app.slipnet.core.UpdateNetworkPolicy.rangeStart(
                        response.header("Content-Range"), offset, update.size, last)) { "Unexpected APK size" }
                    copy(response, offset, last) { offset = it; checkpoint?.record(index, it) }
                }
                try {
                    if (attempt == 0 && first != null) accept(first)
                    else route.get(update.downloadUrl, offset..last) { accept(it) }
                    return
                } catch (error: java.io.IOException) {
                    currentCoroutineContext().ensureActive()
                    route.ensureRoute()
                    if (error is RangeUnavailable || error is javax.net.ssl.SSLException || attempt == 2 || offset > last) throw error
                    kotlinx.coroutines.delay(250L * (attempt + 1))
                }
            }
        }

        suspend fun workers(first: okhttp3.Response? = null) = coroutineScope {
            (0 until segments).map { index ->
                async(Dispatchers.IO) {
                    segment(index, index * piece, minOf(update.size, (index + 1) * piece) - 1,
                        first.takeIf { index == 0 })
                }
            }.awaitAll()
        }
        return try {
            if (resume) {
                workers()
                true
            } else route.get(update.downloadUrl, 0L until piece) { first ->
                when (first.code) {
                    200 -> {
                        checkpoint?.reset(1)
                        copy(first, 0L, update.size - 1) { checkpoint?.record(0, it) }
                        true
                    }
                    416, 429 -> false
                    206 -> {
                        checkpoint?.reset(segments)
                        workers(first)
                        true
                    }
                    else -> false
                }
            }
        } catch (_: RangeUnavailable) {
            false
        } catch (_: java.io.EOFException) {
            if (checkpoint != null) throw java.io.EOFException("Incomplete APK")
            false
        }
    }

    fun errorResource(error: Throwable): Int = when {
        error.message in setOf("Update route changed", "Update route unavailable") -> app.slipnet.R.string.update_error_route
        error is java.net.UnknownHostException || error is java.net.SocketTimeoutException ||
            error is java.net.ConnectException || error.message in setOf("Update service unavailable", "Download unavailable") -> app.slipnet.R.string.update_error_network
        error.message in setOf("Wrong application package", "APK signing identity mismatch") -> app.slipnet.R.string.update_error_identity
        error.message in setOf("Incomplete APK", "APK checksum mismatch", "Invalid APK", "Unexpected APK size", "Unexpected APK encoding") -> app.slipnet.R.string.update_error_integrity
        error.message == "Could not save APK" || error is java.io.FileNotFoundException -> app.slipnet.R.string.update_error_storage
        else -> app.slipnet.R.string.update_failed
    }
    @Suppress("DEPRECATION")
    private fun verifyPackage(context: Context, file: File) {
        val pm = context.packageManager
        val flags = if (Build.VERSION.SDK_INT >= 28) PackageManager.GET_SIGNING_CERTIFICATES else PackageManager.GET_SIGNATURES
        val archive = pm.getPackageArchiveInfo(file.absolutePath, flags) ?: error("Invalid APK")
        val installed = pm.getPackageInfo(context.packageName, flags)
        check(archive.packageName == context.packageName) { "Wrong application package" }
        val oldVersion = if (Build.VERSION.SDK_INT >= 28) installed.longVersionCode else installed.versionCode.toLong()
        val newVersion = if (Build.VERSION.SDK_INT >= 28) archive.longVersionCode else archive.versionCode.toLong()
        check(newVersion > oldVersion) { "APK is not newer" }
        fun signers(info: android.content.pm.PackageInfo): Set<String> {
            val signatures = if (Build.VERSION.SDK_INT >= 28) info.signingInfo?.apkContentsSigners else info.signatures
            return signatures.orEmpty().map { signature -> MessageDigest.getInstance("SHA-256").digest(signature.toByteArray()).joinToString("") { "%02x".format(it) } }.toSet()
        }
        val expected = signers(installed)
        check(expected.isNotEmpty() && signers(archive) == expected) { "APK signing identity mismatch" }
    }
}
