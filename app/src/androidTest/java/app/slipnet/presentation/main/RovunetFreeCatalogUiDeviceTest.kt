package app.slipnet.presentation.main

import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.assertIsDisplayed
import androidx.compose.ui.test.hasTestTag
import androidx.compose.ui.test.junit4.createComposeRule
import androidx.compose.ui.test.onNodeWithTag
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollTo
import androidx.room.Room
import androidx.test.platform.app.InstrumentationRegistry
import app.slipnet.R
import app.slipnet.data.local.database.SlipNetDatabase
import app.slipnet.data.subscription.StatusReviewHarness
import app.slipnet.data.local.datastore.DarkMode
import app.slipnet.presentation.theme.SlipstreamTheme
import app.slipnet.tunnel.AetherWarp
import org.junit.Assert.assertTrue
import org.junit.Rule
import org.junit.Test

class RovunetFreeCatalogUiDeviceTest {
    @get:Rule val compose = createComposeRule()

    @OptIn(ExperimentalTestApi::class)
    @Test fun freeSheetOmitsRetiredCatalogAndKeepsSupportedChoices() {
        val context = InstrumentationRegistry.getInstrumentation().targetContext
        val db = Room.inMemoryDatabaseBuilder(context, SlipNetDatabase::class.java).build()
        try {
            val repo = StatusReviewHarness.repository(context, db)
            var tappedWarp = false
            compose.setContent { SlipstreamTheme(darkMode = DarkMode.DARK) {
                FreeConnectionsSheet(repo, onTor = {}, onWarp = { tappedWarp = true }, onImport = {}, onDismiss = {})
            } }
            compose.waitUntilExactlyOneExists(hasTestTag("free-anonymous"), 12_000)
            for (tag in listOf("free-tor", "free-anonymous", "free-mahsa", "public-source")) {
                compose.onNodeWithTag(tag).performScrollTo().assertIsDisplayed()
            }
            compose.onNodeWithTag("free-rovunet").assertDoesNotExist()
            compose.onNodeWithText(context.getString(R.string.rovunet_free_title)).assertDoesNotExist()
            assertTrue("The Full Android 30 test device must expose WARP", AetherWarp.available(context))
            compose.onNodeWithTag("free-aether-warp").performScrollTo().assertIsDisplayed().performClick()
            compose.runOnIdle { assertTrue(tappedWarp) }
        } finally {
            db.close()
        }
    }
}
