package app.slipnet.domain.model

data class TrafficStats(
    val bytesSent: Long = 0,
    val bytesReceived: Long = 0,
    val packetsSent: Long = 0,
    val packetsReceived: Long = 0,
    val rttMs: Long = 0,
    val uploadSpeed: Long = 0,
    val downloadSpeed: Long = 0
) {
    val totalBytes: Long
        get() = bytesSent + bytesReceived

    val totalPackets: Long
        get() = packetsSent + packetsReceived

    fun formatBytesSent(): String = formatBytes(bytesSent)
    fun formatBytesReceived(): String = formatBytes(bytesReceived)
    fun formatTotalBytes(): String = formatBytes(totalBytes)

    /** A missing baseline, counter reset or zero interval cannot produce a speed spike. */
    fun withRatesSince(previous: TrafficStats?, elapsedMs: Long): TrafficStats {
        if (previous == null || elapsedMs <= 0L) return copy(uploadSpeed = 0L, downloadSpeed = 0L)
        fun rate(bytes: Long, before: Long) =
            ((bytes - before).coerceAtLeast(0L).toDouble() * 1000.0 / elapsedMs).toLong()
        return copy(
            uploadSpeed = rate(bytesSent, previous.bytesSent),
            downloadSpeed = rate(bytesReceived, previous.bytesReceived)
        )
    }

    companion object {
        val EMPTY = TrafficStats()

        /** OpenVPN 3 JNI returns transport bytes in, then bytes out. */
        fun fromOpenVpn(counters: LongArray?): TrafficStats? {
            if (counters == null || counters.size != 2 || counters[0] < 0 || counters[1] < 0) return null
            return TrafficStats(bytesSent = counters[1], bytesReceived = counters[0])
        }

        fun formatBytes(bytes: Long): String {
            return when {
                bytes < 1024 -> "$bytes B"
                bytes < 1024 * 1024 -> String.format("%.1f KB", bytes / 1024.0)
                bytes < 1024 * 1024 * 1024 -> String.format("%.1f MB", bytes / (1024.0 * 1024.0))
                else -> String.format("%.2f GB", bytes / (1024.0 * 1024.0 * 1024.0))
            }
        }

        fun formatSpeed(bytesPerSecond: Long): String {
            return "${formatBytes(bytesPerSecond)}/s"
        }
    }
}
