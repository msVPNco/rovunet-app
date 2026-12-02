package app.slipnet.tunnel

import android.content.Context
import java.io.File
import java.security.MessageDigest

/** Public tunnel identity only. Never substitutes a Caddy certificate or disables verification. */
object SlipstreamCertificate {
    private fun directory(context: Context): File =
        File(context.filesDir, "slipstream-certificates").apply {
            check(isDirectory || mkdirs()) { "Cannot create Slipstream certificate store" }
        }

    internal fun enrolledPath(context: Context, domain: String): File {
        val authority = domain.trim().trimEnd('.').lowercase(java.util.Locale.ROOT)
        require(authority.isNotBlank()) { "Missing Slipstream authority" }
        val scope = MessageDigest.getInstance("SHA-256").digest(authority.toByteArray(Charsets.UTF_8))
            .joinToString("") { "%02x".format(it) }
        return File(directory(context), "authority-$scope.pem")
    }

    fun materialize(context: Context, pem: String, domain: String): String {
        val certificate = app.slipnet.domain.model.SlipstreamIdentity.certificate(pem)
        if (certificate == null) {
            require(pem.isBlank()) { "Invalid Slipstream certificate" }
            val enrolled = enrolledPath(context, domain)
            require(enrolled.isFile && enrolled.length() in 1..65_536) { "Slipstream certificate required" }
            val previous = app.slipnet.domain.model.SlipstreamIdentity.certificate(enrolled.readText())
                as? java.security.cert.X509Certificate
            requireNotNull(previous) { "Invalid Slipstream certificate" }.checkValidity()
            return enrolled.absolutePath
        }
        (certificate as java.security.cert.X509Certificate).checkValidity()
        val directory = directory(context)
        val digest = MessageDigest.getInstance("SHA-256").digest(certificate.encoded).joinToString("") { "%02x".format(it) }
        val file = File(directory, "$digest.pem")
        val temporary = File.createTempFile("certificate-", ".pem", directory)
        try {
            temporary.writeText(pem, Charsets.UTF_8)
            check(temporary.renameTo(file)) { "Cannot store Slipstream certificate" }
        } finally { temporary.delete() }
        return file.absolutePath
    }
}
