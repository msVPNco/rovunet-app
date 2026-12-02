package app.slipnet.presentation

import android.content.res.Configuration
import android.view.View
import androidx.test.platform.app.InstrumentationRegistry
import app.slipnet.R
import app.slipnet.presentation.theme.AppLanguages
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNotEquals
import org.junit.Assert.assertTrue
import org.junit.Test

class AndroidLanguagesDeviceTest {
    @Test fun twelveLocalesUsePackagedResourcesAndCorrectLayoutDirection() {
        val context = InstrumentationRegistry.getInstrumentation().targetContext
        val languages = "ar tr my ur hi bn es fr pt vi id th".split(" ")
        val english = AppLanguages.localized(context, Configuration(context.resources.configuration),
            requireNotNull(AppLanguages.locale("en"))).resources
        for (language in languages) {
            val locale = requireNotNull(AppLanguages.locale(language))
            val localized = AppLanguages.localized(context, Configuration(context.resources.configuration), locale).resources
            assertEquals(language, localized.configuration.locales[0].toLanguageTag().substringBefore('-'))
            assertEquals(language, if (language in setOf("ar", "ur")) View.LAYOUT_DIRECTION_RTL else View.LAYOUT_DIRECTION_LTR,
                localized.configuration.layoutDirection)
            for (key in listOf(R.string.offline_guide_start, R.string.subscription_import_action, R.string.rovunet_free_unverified)) {
                assertNotEquals("missing localized text for $language/$key", english.getString(key), localized.getString(key))
            }
            assertTrue(localized.getQuantityString(R.plurals.connection_paths, 3, 3).any(Char::isDigit))
        }
    }
}
