package app.slipnet.data.local.database

import androidx.sqlite.db.SupportSQLiteDatabase
import app.slipnet.data.local.DeviceSecrets
import org.json.JSONObject
import java.security.MessageDigest
import java.util.concurrent.CancellationException

internal object ProfileSecrets {
    private const val PURPOSE = "profile-credentials-v1"
    // Columns sealed into secretEnvelope. The OpenVPN profile may embed private
    // keys, so it is sealed exactly like the SSH private key.
    private val columns = listOf("ssh_password", "ssh_private_key", "ssh_key_passphrase", "socks_password", "naive_password", "coreLink", "vless_uuid", "lock_password_hash", "ovpn_config", "ovpn_password")
    // Columns that existed when the 46 -> 47 envelope migration ran. New sealed
    // columns are added later by their own migration and are absent from the
    // table at that point, so this list must not grow.
    private val legacyColumns = columns.take(8)

    private fun envelope(values: List<String>): String {
        val json = JSONObject()
        columns.forEachIndexed { i, name -> if (values[i].isNotEmpty()) json.put(name, values[i]) }
        return if (json.length() == 0) "" else DeviceSecrets.seal(json.toString(), PURPOSE)
    }

    fun seal(row: ProfileEntity): ProfileEntity {
        app.slipnet.domain.model.SlipstreamIdentity.certificate(row.slipstreamCertificate)
        val sealed = envelope(listOf(row.sshPassword, row.sshPrivateKey, row.sshKeyPassphrase, row.socksPassword, row.naivePassword, row.coreLink, row.vlessUuid, row.lockPasswordHash, row.ovpnConfig, row.ovpnPassword))
        return withoutSecrets(row).copy(secretEnvelope = sealed)
    }

    fun withoutSecrets(row: ProfileEntity): ProfileEntity =
        row.copy(sshPassword = "",
            sshPrivateKey = "",
            sshKeyPassphrase = "",
            socksPassword = "",
            naivePassword = "",
            coreLink = "",
            vlessUuid = "",
            lockPasswordHash = "",
            ovpnConfig = "",
            ovpnPassword = "", secretEnvelope = "")

    fun token(row: ProfileEntity): String = android.util.Base64.encodeToString(
        MessageDigest.getInstance("SHA-256").digest(row.secretEnvelope.toByteArray(Charsets.UTF_8)),
        android.util.Base64.NO_WRAP
    )

    fun open(row: ProfileEntity): Result<ProfileEntity> {
        if (row.secretEnvelope.isEmpty()) return Result.success(row)
        return try {
            val json = JSONObject(DeviceSecrets.open(row.secretEnvelope, PURPOSE))
            require(json.length() > 0 && json.keys().asSequence().all { it in columns && json.get(it) is String })
            Result.success(row.copy(
                sshPassword = json.optString("ssh_password"), sshPrivateKey = json.optString("ssh_private_key"),
                sshKeyPassphrase = json.optString("ssh_key_passphrase"), socksPassword = json.optString("socks_password"),
                naivePassword = json.optString("naive_password"), coreLink = json.optString("coreLink"),
                vlessUuid = json.optString("vless_uuid"), lockPasswordHash = json.optString("lock_password_hash"),
                ovpnConfig = json.optString("ovpn_config"), ovpnPassword = json.optString("ovpn_password"),
                secretEnvelope = ""
            ))
        } catch (cancelled: CancellationException) {
            throw cancelled
        } catch (error: Exception) {
            Result.failure(error)
        }
    }

    fun migrate(db: SupportSQLiteDatabase) {
        db.execSQL("ALTER TABLE server_profiles ADD COLUMN secretEnvelope TEXT NOT NULL DEFAULT ''")
        db.query("PRAGMA secure_delete=ON").use { cursor ->
            check(cursor.moveToFirst() && cursor.getInt(0) == 1) { "Cannot enable secure deletion during profile migration" }
        }
        val select = legacyColumns.joinToString(",")
        val erase = legacyColumns.joinToString(",") { "$it=''" }
        var after = Long.MIN_VALUE
        while (true) {
            val rows = mutableListOf<Pair<Long, String>>()
            db.query("SELECT id,$select FROM server_profiles WHERE id > ? ORDER BY id LIMIT 32", arrayOf(after)).use { cursor ->
                while (cursor.moveToNext()) {
                    // The SELECT lists only legacyColumns; the later sealed columns
                    // did not exist yet, so they are read as empty, not out of bounds.
                    val fields = columns.indices.map { i ->
                        if (i < legacyColumns.size) cursor.getString(i + 1).orEmpty() else ""
                    }
                    rows += cursor.getLong(0) to envelope(fields)
                }
            }
            if (rows.isEmpty()) return
            for ((id, sealed) in rows) {
                if (sealed.isNotEmpty()) db.execSQL("UPDATE server_profiles SET secretEnvelope=?, $erase WHERE id=?", arrayOf<Any>(sealed, id))
            }
            after = rows.last().first
        }
    }
}
