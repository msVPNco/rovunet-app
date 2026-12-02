package app.slipnet.tunnel

import android.net.VpnService
import android.os.Build
import app.slipnet.domain.model.ServerProfile
import app.slipnet.data.local.datastore.SplitTunnelingMode
import app.slipnet.util.AppLog as Log

/**
 * Receives the OpenVPN core's tun-builder callbacks and turns them into a
 * [VpnService.Builder]. The addresses, routes and DNS servers come from the
 * server's pushed options, so the interface must be built while connecting
 * rather than before it.
 */
class OpenVpnTunBuilder(
    private val service: VpnService,
    private val profile: ServerProfile,
    private val mtu: Int,
    private val blockIpv6: Boolean,
    private val splitEnabled: Boolean,
    private val splitMode: SplitTunnelingMode,
    private val splitApps: Collection<String>
) {
    private var builder: VpnService.Builder? = null
    private var tunFd = -1
    private var sessionName: String = "Rovunet VPN"
    private var allowIpv6 = !blockIpv6
    private var hasIpv6Address = false

    // Operation codes must match the Op enum in app/src/main/cpp/openvpn/openvpn_jni.cpp.
    @Suppress("UNUSED_PARAMETER")
    fun cb(op: Int, first: String?, second: String?, i1: Int, i2: Int, b1: Boolean, b2: Boolean): Boolean {
        return try {
            when (op) {
                OP_NEW -> {
                    builder = service.Builder()
                        .setSession(sessionName)
                        .setBlocking(false)
                        .setMtu(mtu)
                    true
                }
                OP_SET_MTU -> {
                    builder?.setMtu(if (i1 > 0) i1 else mtu)
                    true
                }
                OP_ADD_ADDRESS -> {
                    val address = first.orEmpty()
                    // A net30 topology addresses a /30 subnet; the interface itself
                    // takes a host address.
                    builder?.addAddress(address, if (b2) 32 else i1)
                    if (b1) hasIpv6Address = true
                    true
                }
                OP_ADD_ROUTE -> {
                    addRoute(first.orEmpty(), i1, b1)
                    true
                }
                OP_EXCLUDE_ROUTE -> {
                    excludeRoute(first.orEmpty(), i1, b1)
                    true
                }
                OP_REROUTE_GW -> {
                    if (b1) addRoute("0.0.0.0", 0, false)
                    // A default IPv6 route without an IPv6 interface address makes
                    // VpnService.Builder.establish() fail, so only add it when the
                    // server actually pushed an IPv6 ifconfig.
                    if (b2 && hasIpv6Address) addRoute("::", 0, true)
                    true
                }
                OP_SET_DNS -> {
                    first.orEmpty().split(',').filter { it.isNotBlank() }.forEach { server ->
                        if (server.contains(':') && !allowIpv6) return@forEach
                        builder?.addDnsServer(server.trim())
                    }
                    true
                }
                OP_SET_SESSION -> {
                    sessionName = first.orEmpty().ifBlank { sessionName }
                    true
                }
                OP_ALLOW_FAMILY -> {
                    if (i1 == AF_INET6) allowIpv6 = b1 && !blockIpv6
                    true
                }
                OP_TEARDOWN -> true
                else -> true
            }
        } catch (e: Exception) {
            Log.w(TAG, "OpenVPN tun builder rejected op $op: ${e.message}")
            false
        }
    }

    private fun addRoute(address: String, prefix: Int, ipv6: Boolean) {
        if (address.isBlank()) return
        if (ipv6 && !allowIpv6) return
        builder?.addRoute(address, prefix)
    }

    private fun excludeRoute(address: String, prefix: Int, ipv6: Boolean) {
        if (address.isBlank() || (ipv6 && !allowIpv6)) return
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU) {
            runCatching {
                val inet = java.net.InetAddress.getByName(address)
                builder?.excludeRoute(android.net.IpPrefix(inet, prefix))
            }
        }
    }

    /**
     * Creates the VPN interface and hands the descriptor to the core, which owns
     * it from that point on.
     */
    fun establish(): Int {
        val current = builder ?: return -1
        return try {
            current.addDisallowedApplication(service.packageName)
            applySplitTunneling(current)
            val descriptor = current.establish() ?: return -1
            tunFd = descriptor.detachFd()
            Log.i(TAG, "OpenVPN interface established for ${profile.name}")
            tunFd
        } catch (e: Exception) {
            Log.e(TAG, "Failed to establish OpenVPN interface", e)
            -1
        }
    }

    private fun applySplitTunneling(builder: VpnService.Builder) {
        if (!splitEnabled || splitApps.isEmpty()) return
        when (splitMode) {
            SplitTunnelingMode.DISALLOW -> splitApps.forEach { pkg ->
                if (pkg == service.packageName) return@forEach
                runCatching { builder.addDisallowedApplication(pkg) }
            }
            SplitTunnelingMode.ALLOW -> {
                var allowed = 0
                splitApps.forEach { pkg ->
                    if (pkg == service.packageName) return@forEach
                    runCatching { builder.addAllowedApplication(pkg) }.onSuccess { allowed++ }
                }
                // Allowing specific apps already excludes this one, which is what the
                // transport needs. With no usable package the exclusion above stands.
                if (allowed == 0) Log.w(TAG, "Split tunneling allow-list was empty")
            }
        }
    }

    /** Last descriptor handed to the core, or -1. Diagnostics only. */
    fun fd(): Int = tunFd

    companion object {
        private const val TAG = "OpenVpnTunBuilder"
        private const val AF_INET6 = 10

        private const val OP_NEW = 1
        private const val OP_SET_MTU = 2
        private const val OP_ADD_ADDRESS = 3
        private const val OP_ADD_ROUTE = 4
        private const val OP_EXCLUDE_ROUTE = 5
        private const val OP_REROUTE_GW = 6
        private const val OP_SET_DNS = 7
        private const val OP_SET_SESSION = 8
        private const val OP_ALLOW_FAMILY = 9
        private const val OP_TEARDOWN = 10
    }
}
