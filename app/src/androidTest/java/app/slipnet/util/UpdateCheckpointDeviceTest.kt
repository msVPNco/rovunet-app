package app.slipnet.util

import androidx.test.platform.app.InstrumentationRegistry
import java.io.File
import java.io.RandomAccessFile
import org.junit.Assert.*
import org.junit.Test

class UpdateCheckpointDeviceTest {
    @Test fun checkpointReplacesPriorStateAndResumesAcrossInstances() {
        val cache = InstrumentationRegistry.getInstrumentation().targetContext.cacheDir
        val part = File.createTempFile("checkpoint-", ".part", cache)
        val size = 4L * 1024 * 1024
        val hash = "a".repeat(64)
        val first = UpdateCheckpoint(part, size, hash)
        try {
            first.reset(2)
            assertFalse(part.exists())
            RandomAccessFile(part, "rw").use { it.setLength(size) }
            first.record(0, 1024L)
            first.flush()
            first.record(0, 2048L)
            first.record(1, size / 2 + 512L)
            first.flush()
            val resumed = UpdateCheckpoint(part, size, hash)
            assertEquals(2, resumed.load(2))
            assertEquals(2048L, resumed.offset(0))
            assertEquals(size / 2 + 512L, resumed.offset(1))
            assertEquals(0, UpdateCheckpoint(part, size, "b".repeat(64)).load(2))
            resumed.clear()
            assertFalse(part.exists())
            assertFalse(File(part.path + ".state").exists())
        } finally {
            first.clear()
        }
    }
}
