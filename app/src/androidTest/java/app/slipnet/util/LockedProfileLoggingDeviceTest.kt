package app.slipnet.util

import android.os.ParcelFileDescriptor
import androidx.test.platform.app.InstrumentationRegistry
import java.util.UUID
import org.junit.Assert.*
import org.junit.Test

class LockedProfileLoggingDeviceTest {
    @Test fun lockedProfileDiagnosticsAreSuppressedBeforeLogcat() {
        val instrumentation = InstrumentationRegistry.getInstrumentation()
        val marker = UUID.randomUUID().toString()
        val prior = AppLog.redactSensitive
        try {
            AppLog.redactSensitive = false
            AppLog.w("ProxyWebSocket", "visible-$marker")
            AppLog.redactSensitive = true
            AppLog.w("ProxyWebSocket", "private-$marker", IllegalStateException("stack-$marker"))
            val result = instrumentation.uiAutomation.executeShellCommand("logcat -d -s ProxyWebSocket:W")
            val log = ParcelFileDescriptor.AutoCloseInputStream(result).bufferedReader().use { it.readText() }
            assertTrue(log.contains("visible-$marker"))
            assertFalse(log.contains("private-$marker"))
            assertFalse(log.contains("stack-$marker"))
        } finally {
            AppLog.redactSensitive = prior
        }
    }
}
