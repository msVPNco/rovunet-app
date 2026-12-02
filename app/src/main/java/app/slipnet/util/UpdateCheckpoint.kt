package app.slipnet.util

import android.system.ErrnoException
import android.system.Os
import java.io.File
import java.io.FileOutputStream
import java.io.IOException
import java.io.RandomAccessFile

/** App-private range offsets; publish only after syncing the corresponding data. */
internal class UpdateCheckpoint(private val part: File, private val size: Long, private val hash: String) {
    private val state = File(part.path + ".state")
    private val next = File(state.path + ".next")
    private var offsets = LongArray(0)
    private var saved = LongArray(0)

    // Publishing a checkpoint fsyncs the whole part file while holding this object's lock,
    // so every reader thread waits for it. At the old 2 MiB step a 150 MB download with four
    // segments paid roughly seventy of those syncs and crawled. Checkpoints are now coarse:
    // at least 24 MiB of new data and at least ten seconds between them, with a hard escape
    // at 96 MiB so a stalled sync can never hold progress back indefinitely. Losing the last
    // few MiB of resume state after a crash costs a range re-fetch; the final SHA-256 still
    // covers every byte.
    private var lastFlushAt = 0L
    private val stepBytes = 24L * 1024 * 1024
    private val minIntervalMs = 10_000L

    fun load(maxSegments: Int): Int {
        if (!state.isFile || !part.isFile || state.length() !in 1..4096 || part.length() > size) return 0
        val fields = try { state.readText().trim().split('|') } catch (_: java.io.IOException) { return 0 }
        if (fields.take(3) != listOf("1", size.toString(), hash)) return 0
        val count = fields.size - 3
        if (count != 1 && count != maxSegments) return 0
        val result = LongArray(count)
        val piece = (size + count - 1) / count
        for (i in result.indices) {
            val value = fields[i + 3].toLongOrNull() ?: return 0
            val start = i * piece
            if (value !in start..minOf(size, (i + 1) * piece) || value > start && value > part.length()) return 0
            result[i] = value
        }
        offsets = result
        saved = offsets.copyOf()
        return count
    }

    fun reset(count: Int) {
        unlinkIfPresent(state)
        unlinkIfPresent(part)
        val piece = (size + count - 1) / count
        offsets = LongArray(count) { it * piece }
        saved = offsets.copyOf()
    }

    fun offset(index: Int): Long = offsets[index]

    @Synchronized fun record(index: Int, offset: Long) {
        val previous = offsets[index]
        offsets[index] = offset
        if (offset == previous) return
        val grown = offset - saved[index]
        if (grown < stepBytes) return
        if (grown < 4 * stepBytes &&
            android.os.SystemClock.elapsedRealtime() - lastFlushAt < minIntervalMs) return
        flush()
    }

    @Synchronized fun flush() {
        if (offsets.contentEquals(saved)) return
        RandomAccessFile(part, "rw").use { it.fd.sync() }
        FileOutputStream(next).use {
            val data = (listOf("1", size.toString(), hash) + offsets.map(Long::toString)).joinToString("|")
            it.write(data.toByteArray(Charsets.UTF_8))
            it.fd.sync()
        }
        // Both files have the same parent. POSIX rename replaces the old
        // checkpoint atomically and is available on Android API 24 and 25.
        try {
            Os.rename(next.path, state.path)
        } catch (failure: ErrnoException) {
            throw IOException("Could not publish the update checkpoint", failure)
        }
        saved = offsets.copyOf()
        lastFlushAt = android.os.SystemClock.elapsedRealtime()
    }

    fun clear() {
        unlinkIfPresent(state)
        unlinkIfPresent(next)
        unlinkIfPresent(part)
    }

    private fun unlinkIfPresent(file: File) {
        if (!file.delete() && file.exists()) {
            throw IOException("Could not remove an update file")
        }
    }
}
