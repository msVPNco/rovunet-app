package app.slipnet.domain.model

import org.junit.Assert.assertEquals
import org.junit.Test

class CountryTagTest {
    @Test
    fun flagEmojiWins() {
        assertEquals("DE", CountryTag.from("🇩🇪 Berlin-01"))
        assertEquals("US", CountryTag.from("8✨ 🇺🇸 US - VLESS/REALITY"))
    }

    @Test
    fun upperCaseCodeTokenIsRead() {
        assertEquals("US", CountryTag.from("119 - US - VLESS/REALITY"))
        assertEquals("TR", CountryTag.from("TR-Server-2"))
    }

    @Test
    fun lowerCaseWordsAreNeverCodes() {
        assertEquals("", CountryTag.from("balance round robin"))
        assertEquals("", CountryTag.from("in the cloud"))
        assertEquals("", CountryTag.from("lowest latency"))
        // "IT" appears inside a word, not as a token.
        assertEquals("", CountryTag.from("LIMITED edition"))
    }

    @Test
    fun persianNamesAreRecognised() {
        assertEquals("DE", CountryTag.from("سرور آلمان ۱"))
        assertEquals("NL", CountryTag.from("هلند"))
        assertEquals("US", CountryTag.from("آمریکا - ولس"))
    }

    @Test
    fun longestNameWins() {
        assertEquals("KR", CountryTag.from("کره جنوبی"))
        assertEquals("KR", CountryTag.from("کره"))
        assertEquals("ZA", CountryTag.from("آفریقای جنوبی"))
    }

    @Test
    fun unknownStaysUnknown() {
        assertEquals("", CountryTag.from(""))
        assertEquals("", CountryTag.from("Balancer (round-robin)"))
        assertEquals("", CountryTag.from("TROJAN-NODE-1"))
    }

    @Test
    fun protocolPrefixDoesNotHideTheCode() {
        // Feeds write "PROTOCOL-CC"; the two-letter segment is still the country.
        assertEquals("FI", CountryTag.from("TROJAN-FI"))
        assertEquals("NL", CountryTag.from("VLESS-NL-02"))
    }

    @Test
    fun displayGivesFlagOrNothing() {
        assertEquals("🇩🇪", CountryTag.display("DE"))
        assertEquals("", CountryTag.display(""))
        assertEquals("", CountryTag.display("ZZ"))
    }
}
