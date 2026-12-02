package app.slipnet.domain.model

internal data class CollectionProbeSummary(
    val verified: Int,
    val tcp: Int,
    val handshakes: Int,
    val failed: Int,
    val incomplete: Int
) {
    val passed: Int get() = verified + tcp + handshakes

    companion object {
        fun from(results: List<PingResult>, pathCount: Int, now: Long): CollectionProbeSummary {
            var verified = 0
            var tcp = 0
            var handshakes = 0
            var failed = 0
            for (result in results) {
                if (!ProbeCache.fresh(result, now)) continue
                when {
                    result is PingResult.Error -> failed++
                    result is PingResult.Success && result.verified -> verified++
                    result is PingResult.Success && result.handshake -> handshakes++
                    result is PingResult.Success && result.quick -> tcp++
                }
            }
            return CollectionProbeSummary(verified, tcp, handshakes, failed,
                pathCount - verified - tcp - handshakes - failed)
        }
    }
}
