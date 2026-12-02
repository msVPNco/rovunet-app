package app.slipnet.presentation

import app.slipnet.presentation.theme.AppLanguages
import org.junit.Assert.*
import org.junit.Test

class AppLanguagesTest {
    @Test fun bothPickersOfferEachVerifiedLocaleOnce() {
        assertEquals(AppLanguages.options.keys, AppLanguages.welcomeOrder.toSet())
        assertEquals(AppLanguages.options.size, AppLanguages.welcomeOrder.size)
        val existing = listOf("fa", "en", "ru", "zh")
        val added = "ar tr my ur hi bn es fr pt vi id th".split(" ")
        assertEquals(existing + added, AppLanguages.welcomeOrder)
        for (language in AppLanguages.options.keys) {
            assertNotNull(AppLanguages.locale(language))
            assertTrue(languageReady(language, firstLaunchDone = false))
        }
        assertEquals("zh-Hans", AppLanguages.locale("zh")?.toLanguageTag())
    }

    @Test fun incompleteLocalesCannotBypassFirstLaunch() {
        for (code in listOf(null, "system", "invalid", "de", "ja")) {
            assertNull(AppLanguages.locale(code))
            assertFalse(languageReady(code, firstLaunchDone = false))
            assertTrue(languageReady(code, firstLaunchDone = true))
        }
    }
}
