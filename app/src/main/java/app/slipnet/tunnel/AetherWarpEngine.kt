package app.slipnet.tunnel

import java.io.File
import java.security.MessageDigest

internal object AetherWarpEngine {
    private val pins = setOf(
        "116ba398d5fd83fd95732293a233ba5a5c25753620f1678ccbd096501cef72a1",
        "5848b79c6a691f088cd09989031ea5dce1108ab35f40ac6085d7ecbfe32530a6",
        "a58d55fbb3d0bf518783bc8705b14095a6596aeee13cecb14db17b0061bef6b0"
    )

    fun command(binary: File, directory: File): List<String> {
        return listOf(
            binary.absolutePath,
            "--masque", "--h2", "--turbo", "-4", "--tls-verify",
            "--bind", "127.0.0.1:0", "--log-level", "info",
            "--config", File(directory, "aether.toml").absolutePath,
            "--masque-config", File(directory, "masque.toml").absolutePath
        )
    }

    private val listenerLine = Regex("""^\[[^\]]*\bINFO\s+aether::socks\]\s+\[\+\] socks5 server listening on 127\.0\.0\.1:([1-9][0-9]{0,4})$""")

    fun listenerPort(line: String): Int? =
        listenerLine.matchEntire(line)?.groupValues?.get(1)?.toIntOrNull()?.takeIf { it <= 65535 }

    fun matchesPin(file: File): Boolean {
        val digest = MessageDigest.getInstance("SHA-256")
        file.inputStream().use { input ->
            val block = ByteArray(64 * 1024)
            while (true) {
                val size = input.read(block)
                if (size < 0) break
                digest.update(block, 0, size)
            }
        }
        return digest.digest().joinToString("") { "%02x".format(it) } in pins
    }
}
