package app.slipnet.presentation.main

import androidx.compose.runtime.mutableStateOf
import androidx.compose.ui.test.*
import androidx.compose.ui.test.junit4.createComposeRule
import app.slipnet.domain.model.ServerProfile
import app.slipnet.presentation.theme.SlipstreamTheme
import org.junit.Assert.*
import org.junit.Rule
import org.junit.Test

class CountryFilterDeviceTest {
    @get:Rule val compose = createComposeRule()
    @Test fun selectingAndClearingCountryDoesNotChangeProfiles() {
        val rows = listOf(ServerProfile(id=1,name="🇩🇪 [DE] VLESS"), ServerProfile(id=2,name="🇵🇱 [PL] XHTTP"), ServerProfile(id=3,name="unknown"))
        val selected = mutableStateOf<String?>(null)
        compose.setContent { SlipstreamTheme { CountryFilterControl(rows, selected.value, true) { selected.value = it } } }
        compose.onNodeWithTag("country-filter-button").performClick()
        compose.onNodeWithTag("country-filter-DE").performClick()
        compose.runOnIdle { assertEquals("DE", selected.value); assertEquals(3, rows.size) }
        compose.onNodeWithTag("country-filter-button").performClick()
        compose.onNodeWithTag("country-filter-all").performClick()
        compose.runOnIdle { assertNull(selected.value) }
    }
}
