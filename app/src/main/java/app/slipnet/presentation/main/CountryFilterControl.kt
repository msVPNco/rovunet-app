package app.slipnet.presentation.main

import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.material3.DropdownMenu
import androidx.compose.material3.DropdownMenuItem
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.Text
import androidx.compose.runtime.*
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalConfiguration
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.res.stringResource
import app.slipnet.R
import app.slipnet.domain.model.CountryTag
import app.slipnet.domain.model.ServerProfile
import java.util.Locale

@Composable
internal fun CountryFilterControl(profiles: List<ServerProfile>, country: String?, enabled: Boolean, onSelect: (String?) -> Unit) {
    var expanded by remember { mutableStateOf(false) }
    val counts = remember(profiles) { profiles.groupingBy { CountryTag.from(it.name) }.eachCount() }
    val locale = LocalConfiguration.current.locales[0] ?: Locale.getDefault()
    val all = stringResource(R.string.country_all)
    val unknown = stringResource(R.string.country_unknown)
    fun label(value: String?): String = when {
        value == null -> all
        value.isEmpty() -> unknown
        else -> CountryTag.display(value, locale)
    }
    Box(Modifier.fillMaxWidth()) {
        OutlinedButton(onClick = { expanded = true }, enabled = enabled,
            modifier = Modifier.testTag("country-filter-button").fillMaxWidth()) {
            Text(stringResource(R.string.country_filter_label, label(country)))
        }
        DropdownMenu(expanded = expanded && enabled, onDismissRequest = { expanded = false }) {
            val options = listOf<String?>(null) + (counts.keys + listOfNotNull(country)).distinct()
                .sortedWith(compareBy<String> { it.isEmpty() }.thenBy { CountryTag.display(it, locale) })
            for (option in options) DropdownMenuItem(
                text = {
                    val mark = if (option == country) "✓ " else ""
                    val count = if (option == null) profiles.size else counts[option] ?: 0
                    val optionText = stringResource(R.string.country_option_count, label(option), count)
                    Text(mark + optionText)
                },
                onClick = { expanded = false; onSelect(option) },
                modifier = Modifier.testTag("country-filter-${option ?: "all"}"))
        }
    }
}
