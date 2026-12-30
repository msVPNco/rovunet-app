package app.slipnet.tunnel

/** VpnService.Builder permits one kind of application list per interface. */
internal fun configureOpenVpnAppRouting(
    ownPackage: String,
    allowOnly: Boolean,
    selected: Collection<String>,
    allow: (String) -> Boolean,
    exclude: (String) -> Unit
): Boolean {
    val otherApps = selected.filterNot { it == ownPackage }.distinct()
    if (allowOnly) {
        // The allow-list implicitly excludes the native transport process.
        // An empty effective selection must never open the VPN to every app.
        var installed = false
        for (app in otherApps) {
            if (allow(app)) installed = true
        }
        return installed
    }
    exclude(ownPackage)
    otherApps.forEach(exclude)
    return true
}
