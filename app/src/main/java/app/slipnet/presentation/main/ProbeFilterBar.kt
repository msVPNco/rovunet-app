package app.slipnet.presentation.main

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.LazyListScope
import androidx.compose.foundation.lazy.LazyRow
import androidx.compose.foundation.lazy.items
import androidx.compose.material3.FilterChip
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import app.slipnet.R
import app.slipnet.domain.model.CountryFacets
import app.slipnet.domain.model.CountryTag
import app.slipnet.domain.model.ServerProfile

/**
 * Multi-select country chips for the import preview: nothing selected means
 * every country, and the choice is stored with the source so later refreshes
 * keep it. Importing only what the user picked is the default; deleting rows
 * is never implied by this control.
 */
@Composable
internal fun CountryMultiChips(
    facets: List<CountryFacets.Facet>,
    selected: Set<String>,
    onToggle: (String) -> Unit,
    onAll: () -> Unit,
    modifier: Modifier = Modifier
) {
    val unknownLabel = stringResource(R.string.probe_filter_unknown)
    LazyRow(
        modifier = modifier.fillMaxWidth(),
        contentPadding = PaddingValues(vertical = 2.dp),
        horizontalArrangement = Arrangement.spacedBy(6.dp)
    ) {
        item(key = "import-chip:all") {
            FilterChip(
                selected = selected.isEmpty(),
                onClick = onAll,
                label = { Text(stringResource(R.string.probe_filter_all)) }
            )
        }
        items(facets, key = { "import-chip:${it.code}" }) { facet ->
            FilterChip(
                selected = facet.code in selected,
                onClick = { onToggle(facet.code) },
                label = { Text(countryFacetLabel(facet, unknownLabel)) }
            )
        }
    }
}

/** "🇩🇪 DE · 23", or the localised unknown label. Shared by chips and menus. */
internal fun countryFacetLabel(facet: CountryFacets.Facet, unknownLabel: String): String {
    if (facet.code == CountryFacets.UNKNOWN) return "$unknownLabel · ${facet.count}"
    val flag = CountryTag.display(facet.code)
    return (if (flag.isEmpty()) facet.code else "$flag ${facet.code}") + " · ${facet.count}"
}

/** Section header inside an expanded collection when it is grouped by country. */
@Composable
internal fun CountryGroupHeader(code: String, count: Int, fastestMs: Long?) {
    val label = when {
        code == CountryFacets.UNKNOWN -> stringResource(R.string.probe_filter_unknown)
        else -> CountryTag.display(code).ifEmpty { code } + "  " + code
    }
    Row(
        verticalAlignment = Alignment.CenterVertically,
        modifier = Modifier.fillMaxWidth().padding(start = 10.dp, end = 16.dp, top = 10.dp, bottom = 2.dp)
    ) {
        Text(
            text = label,
            style = MaterialTheme.typography.labelLarge,
            fontWeight = FontWeight.SemiBold,
            color = MaterialTheme.colorScheme.onSurfaceVariant
        )
        Spacer(Modifier.weight(1f))
        Text(
            text = if (fastestMs != null) "$count · $fastestMs ms" else "$count",
            style = MaterialTheme.typography.labelMedium,
            color = MaterialTheme.colorScheme.onSurfaceVariant
        )
    }
}

/**
 * Path rows grouped by country. Row keys stay `collection-path:<id>` so the
 * list keeps its scroll and row state when grouping is toggled.
 */
internal fun LazyListScope.countryPathItems(
    groups: List<CountryFacets.Group>,
    content: @Composable (ServerProfile) -> Unit
) {
    groups.forEach { group ->
        item(key = "country-header:${group.code}", contentType = "country-header") {
            CountryGroupHeader(group.code, group.members.size, group.fastestMs)
        }
        items(group.members, key = { "collection-path:${it.id}" }, contentType = { "collection-path" }) { content(it) }
    }
}

/** A single non-interactive hint row, used when a filter has nothing to show. */
@Composable
internal fun ProbeEmptyHint(text: String) {
    Row(Modifier.fillMaxWidth().padding(horizontal = 20.dp, vertical = 12.dp)) {
        Text(text, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
    }
}
