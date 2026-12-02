package app.slipnet.data.subscription

import org.junit.Assert.*
import org.junit.Test

class PrivateFeedRedirectTest {
    @Test fun managedFeedRedirectMustRemainOnTheSameHttpsOrigin() {
        val address = "https://panel.example.test/sub/0123456789abcdef0123456789abcdef.json"
        assertTrue(PrivateStatusPolicy.feedRedirectAllowed(address, "https://PANEL.example.test:443/new/feed"))
        assertFalse(PrivateStatusPolicy.feedRedirectAllowed(address, "https://other.example.test/feed"))
        assertFalse(PrivateStatusPolicy.feedRedirectAllowed(address, "https://panel.example.test:8443/feed"))
        assertFalse(PrivateStatusPolicy.feedRedirectAllowed(address, "http://panel.example.test/feed"))
        assertFalse(PrivateStatusPolicy.feedRedirectAllowed(address, "https://name@panel.example.test/feed"))
    }
}
