package app.slipnet.presentation.main

import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.assertIsDisplayed
import androidx.compose.ui.test.hasSetTextAction
import androidx.compose.ui.test.hasTestTag
import androidx.compose.ui.test.hasAnyAncestor
import androidx.compose.ui.test.isDialog
import androidx.compose.ui.test.junit4.createComposeRule
import androidx.compose.ui.test.onNodeWithTag
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollTo
import androidx.room.Room
import androidx.test.platform.app.InstrumentationRegistry
import app.slipnet.data.local.database.SlipNetDatabase
import app.slipnet.data.subscription.StatusReviewHarness
import app.slipnet.data.local.datastore.DarkMode
import app.slipnet.presentation.theme.SlipstreamTheme
import org.junit.Rule
import org.junit.Test

class RovunetFreeCatalogUiDeviceTest {
    @get:Rule val compose = createComposeRule()

    @OptIn(ExperimentalTestApi::class)
    @Test fun dedicatedCardOpensTrustedCatalogSetup() {
        val context = InstrumentationRegistry.getInstrumentation().targetContext
        val db = Room.inMemoryDatabaseBuilder(context, SlipNetDatabase::class.java).build()
        try {
            val repo = StatusReviewHarness.repository(context, db)
            compose.setContent { SlipstreamTheme(darkMode = DarkMode.DARK) {
                FreeConnectionsSheet(repo, onTor = {}, onImport = {}, onDismiss = {})
            } }
            val card = compose.onNodeWithTag("free-rovunet")
            compose.waitUntilExactlyOneExists(hasTestTag("free-rovunet"), 12_000)
            card.performScrollTo().assertIsDisplayed().performClick()
            val manual = hasTestTag("rovunet-free-manual") and hasAnyAncestor(isDialog())
            compose.waitUntilExactlyOneExists(manual, 12_000)
            compose.onNode(hasTestTag("rovunet-free-quick") and hasAnyAncestor(isDialog()))
                .performScrollTo().assertIsDisplayed()
            compose.onNode(manual).performScrollTo().assertIsDisplayed().performClick()
            compose.waitForIdle()
            val fields = compose.onAllNodes(hasSetTextAction() and hasAnyAncestor(isDialog()))
            compose.waitUntil(12_000) { fields.fetchSemanticsNodes().size >= 2 }
            fields[0].assertIsDisplayed()
            fields[1].assertIsDisplayed()
        } finally {
            db.close()
        }
    }
}
