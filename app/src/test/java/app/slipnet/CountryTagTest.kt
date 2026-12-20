package app.slipnet

import app.slipnet.domain.model.CountryTag
import org.junit.Assert.*
import org.junit.Test

class CountryTagTest {
    @Test fun panelAndLegacyNamesMatchWindows() {
        for ((name, code) in listOf("🇩🇪 [DE] VLESS" to "DE", "🇵🇱 [PL] XHTTP" to "PL",
            "🇫🇮 Hysteria" to "FI", "NL - VLESS" to "NL", "آلمان" to "DE",
            "London UK" to "GB", "کره جنوبی" to "KR", "unknown path" to "", "connect in time" to "")) {
            assertEquals(name, code, CountryTag.from(name))
        }
        assertEquals("DE", CountryTag.panelCountry("🇩🇪 [DE] VLESS"))
        assertEquals("", CountryTag.panelCountry("🇩🇪 [PL] VLESS"))
        assertEquals("", CountryTag.panelCountry("[DE] VLESS"))
    }
    @Test fun countryChangePreservesAliasAndProjectionDoesNotMutateSource() {
        val rows = listOf("🇩🇪 [DE] VLESS", "🇵🇱 [PL] SSH", "unlabelled")
        assertEquals(listOf(rows[0]), CountryTag.filter(rows, "DE") { it })
        assertEquals(listOf(rows[2]), CountryTag.filter(rows, "") { it })
        assertEquals(rows, CountryTag.filter(rows, null) { it })
        assertEquals("🇩🇪 [DE] Home", CountryTag.preservePanel(rows[0], "Home"))
        assertEquals("🇵🇱 [PL] Home", CountryTag.updatePanelName("🇩🇪 [DE] Home", rows[1]))
        assertEquals("Home", CountryTag.updatePanelName("🇩🇪 [DE] Home", "unlabelled"))
        assertEquals(3, rows.size)
    }
}
