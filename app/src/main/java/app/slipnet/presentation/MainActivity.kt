package app.slipnet.presentation

import android.Manifest
import android.content.Intent
import android.content.pm.PackageManager
import android.net.VpnService
import android.os.Build
import android.os.Bundle
import androidx.activity.ComponentActivity
import androidx.activity.compose.setContent
import androidx.activity.enableEdgeToEdge
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Surface
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.ui.Modifier
import androidx.core.content.ContextCompat
import androidx.navigation.compose.rememberNavController
import app.slipnet.data.local.datastore.Accent
import app.slipnet.data.local.datastore.DarkMode
import app.slipnet.data.local.datastore.PreferencesDataStore
import app.slipnet.presentation.navigation.NavGraph
import app.slipnet.presentation.theme.SlipstreamTheme
import app.slipnet.service.VpnConnectionManager
import dagger.hilt.android.AndroidEntryPoint
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import javax.inject.Inject

@AndroidEntryPoint
class MainActivity : ComponentActivity() {

    @Inject
    lateinit var preferencesDataStore: PreferencesDataStore

    @Inject
    lateinit var connectionManager: VpnConnectionManager

    private val _deepLinkUri = MutableStateFlow<String?>(null)
    val deepLinkUri: StateFlow<String?> = _deepLinkUri.asStateFlow()

    fun consumeDeepLink() {
        _deepLinkUri.value = null
    }

    private var pendingVpnAction: (() -> Unit)? = null

    private val vpnPermissionLauncher = registerForActivityResult(
        ActivityResultContracts.StartActivityForResult()
    ) { result ->
        if (result.resultCode == RESULT_OK) {
            pendingVpnAction?.invoke()
        }
        pendingVpnAction = null
    }

    private val notificationPermissionLauncher = registerForActivityResult(
        ActivityResultContracts.RequestPermission()
    ) { isGranted ->
        // Notification permission result - continue regardless
    }

    override fun attachBaseContext(newBase: android.content.Context) {
        super.attachBaseContext(app.slipnet.presentation.theme.AppLanguages.wrap(newBase))
    }

    override fun onCreate(savedInstanceState: Bundle?) {
        enableEdgeToEdge()
        super.onCreate(savedInstanceState)

        handleDeepLink(intent)

        setContent {
            val darkMode by preferencesDataStore.darkMode.collectAsState(initial = DarkMode.SYSTEM)
            val accent by preferencesDataStore.accent.collectAsState(initial = Accent.DEFAULT)
            val firstLaunchDone by preferencesDataStore.firstLaunchDone.collectAsState(initial = null)
            // The chosen language is held in composition state: without it the only way to
            // re-read AppLanguages.read() was recreate(), which restarted the whole Activity
            // and flashed the startup cover. RovunetLocale already republishes resources when
            // the preference changes, so the screen switches in place.
            val chosenLanguage = androidx.compose.runtime.remember {
                androidx.compose.runtime.mutableStateOf<String?>(null)
            }
            val ready = languageReady(
                chosenLanguage.value ?: app.slipnet.presentation.theme.AppLanguages.read(this), firstLaunchDone)
            androidx.compose.runtime.LaunchedEffect(ready) {
                if (ready) {
                    // Let the first frame of the main screen settle before a system dialog
                    // dims it; requesting during the switch is what made it flicker.
                    kotlinx.coroutines.delay(600)
                    requestNotificationPermissionIfNeeded()
                }
            }

            app.slipnet.presentation.theme.RovunetLocale {
                SlipstreamTheme(darkMode = darkMode, accent = accent) {
                    Surface(
                        modifier = Modifier.fillMaxSize(),
                        color = MaterialTheme.colorScheme.background
                    ) {
                        // Crossfade instead of a hard swap: the cover, the language list and
                        // the main screen no longer cut over with a blank frame.
                        val stage = when {
                            ready -> 2
                            firstLaunchDone == null -> 0
                            else -> 1
                        }
                        androidx.compose.animation.Crossfade(
                            targetState = stage,
                            animationSpec = androidx.compose.animation.core.tween(220),
                            label = "startup-stage"
                        ) { current ->
                            when (current) {
                                2 -> { val navController = rememberNavController(); NavGraph(navController = navController) }
                                0 -> app.slipnet.presentation.main.StartupCover()
                                else -> LanguageWelcome { code ->
                                    app.slipnet.presentation.theme.AppLanguages.select(this, code)
                                    chosenLanguage.value = code
                                }
                            }
                        }
                    }
                }
            }
        }
    }

    override fun onNewIntent(intent: Intent) {
        super.onNewIntent(intent)
        handleDeepLink(intent)
    }

    private fun handleDeepLink(intent: Intent?) {
        val uri = intent?.data?.toString()
        if (uri != null && (app.slipnet.data.export.ConfigSchemes.accepts(uri))) {
            _deepLinkUri.value = uri
        }
    }

    private fun requestNotificationPermissionIfNeeded() {
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU) {
            if (ContextCompat.checkSelfPermission(
                    this,
                    Manifest.permission.POST_NOTIFICATIONS
                ) != PackageManager.PERMISSION_GRANTED
            ) {
                notificationPermissionLauncher.launch(Manifest.permission.POST_NOTIFICATIONS)
            }
        }
    }

    fun requestVpnPermissionAndConnect(onPermissionGranted: () -> Unit) {
        val vpnIntent = VpnService.prepare(this)
        if (vpnIntent != null) {
            pendingVpnAction = onPermissionGranted
            vpnPermissionLauncher.launch(vpnIntent)
        } else {
            onPermissionGranted()
        }
    }

    fun hasVpnPermission(): Boolean {
        return VpnService.prepare(this) == null
    }
}
