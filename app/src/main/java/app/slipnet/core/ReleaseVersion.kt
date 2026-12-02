package app.slipnet.core

/** Comparison for published numeric versions and alpha/beta/rc tags. */
object ReleaseVersion {
    private val format = Regex("^v?(\\d+)\\.(\\d+)(?:\\.(\\d+))?(?:-(alpha|beta|rc)(?:[.-]?(\\d+(?:\\.\\d+)*))?)?(?:-code(\\d+))?(?:-lite)?$")

    private data class Version(val parts: List<Long>, val code: Long)

    private fun parse(value: String): Version? {
        val match = format.matchEntire(value) ?: return null
        val major = match.groupValues[1].toLongOrNull() ?: return null
        val minor = match.groupValues[2].toLongOrNull() ?: return null
        val patch = (match.groups[3]?.value ?: "0").toLongOrNull() ?: return null
        val stage = when (match.groupValues[4]) { "alpha" -> 0L; "beta" -> 1L; "rc" -> 2L; else -> 3L }
        val revisions = (match.groups[5]?.value ?: "0").split('.').map { it.toLongOrNull() ?: return null }
        val code = (match.groups[6]?.value ?: "0").toLongOrNull() ?: return null
        return Version(listOf(major, minor, patch, stage) + revisions, code)
    }

    fun supports(version: String): Boolean = parse(version) != null

    fun isNewer(remote: String, current: String, installedVersionCode: Long? = null): Boolean {
        val r = parse(remote) ?: return false
        val parsedCurrent = parse(current) ?: return false
        // The installed versionName may omit the GitHub tag's -codeNN suffix.
        if (installedVersionCode != null) {
            require(installedVersionCode > 0) { "Invalid installed version code" }
            if (r.code > 0 && r.code <= installedVersionCode) return false
        }
        val c = if (installedVersionCode == null) parsedCurrent else
            parsedCurrent.copy(code = installedVersionCode)
        for (i in 0 until maxOf(r.parts.size, c.parts.size)) {
            val remotePart = r.parts.getOrElse(i) { 0L }
            val currentPart = c.parts.getOrElse(i) { 0L }
            if (remotePart != currentPart) return remotePart > currentPart
        }
        return r.code > c.code
    }
}
