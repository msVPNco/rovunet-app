package app.slipnet.domain.model

/**
 * Country view of a profile list: how many entries each country has, the same
 * list grouped by country, and the "fastest N" shortlist.
 *
 * Pure and offline. Latency comes from the caller (usually the current probe
 * results), so nothing here decides *how* a profile is measured — only how the
 * measurements are presented. Unknown country stays a real bucket, never merged
 * into another one.
 */
object CountryFacets {
    /** Bucket for profiles whose name says nothing about a country. */
    const val UNKNOWN = ""

    /** How many candidates the expensive verified test is run on. */
    const val FASTEST_COUNT = 5

    data class Facet(
        val code: String,
        val count: Int,
        /** Best latency in this country, or null when nothing answered. */
        val fastestMs: Long?
    )

    data class Group(
        val code: String,
        val members: List<ServerProfile>,
        val fastestMs: Long?
    )

    /** Countries present in [profiles], quickest first; unknown last. */
    fun facets(profiles: List<ServerProfile>, latency: (ServerProfile) -> Long?): List<Facet> =
        profiles.groupBy { codeOf(it) }.map { (code, members) ->
            Facet(code, members.size, members.mapNotNull(latency).minOrNull())
        }.sortedWith(facetOrder)

    /**
     * [profiles] restricted to one bucket: null keeps everything, [UNKNOWN]
     * (the empty string) selects the profiles whose country is not known.
     */
    fun of(profiles: List<ServerProfile>, code: String?): List<ServerProfile> =
        if (code == null) profiles else profiles.filter { codeOf(it) == code }

    /** [profiles] grouped by country in the same order as [facets], members quickest first. */
    fun groups(profiles: List<ServerProfile>, latency: (ServerProfile) -> Long?): List<Group> =
        facets(profiles, latency).map { facet ->
            Group(
                facet.code,
                of(profiles, facet.code).sortedWith(memberOrder(latency)),
                facet.fastestMs
            )
        }

    /**
     * The [count] quickest profiles that answered at all. Entries with no
     * measurement are never invented a place: an empty list means "nothing to
     * verify yet", not "verify nothing".
     */
    fun fastest(profiles: List<ServerProfile>, count: Int = FASTEST_COUNT, latency: (ServerProfile) -> Long?): List<ServerProfile> =
        profiles.mapNotNull { profile -> latency(profile)?.let { profile to it } }
            .sortedWith(compareBy({ it.second }, { it.first.name }, { it.first.id }))
            .take(count.coerceAtLeast(0))
            .map { it.first }

    fun codeOf(profile: ServerProfile): String =
        profile.countryCode.uppercase().takeIf { it.length == 2 && CountryTag.knows(it) } ?: UNKNOWN

    /**
     * Parses the comma list stored with a subscription. Anything malformed or
     * not a known ISO code is dropped, so a bad value can never silently hide
     * every profile; an empty result means "no filter".
     */
    fun parseFilter(value: String): Set<String> = value.split(',')
        .map { it.trim().uppercase() }
        .filter { it.length == 2 && CountryTag.knows(it) }
        .toSet()

    /** Unknown is always last; then the quickest country; then the larger one. */
    private val facetOrder = Comparator<Facet> { a, b ->
        when {
            a.code == UNKNOWN && b.code != UNKNOWN -> 1
            b.code == UNKNOWN && a.code != UNKNOWN -> -1
            else -> compareValuesBy(a, b, { it.fastestMs ?: Long.MAX_VALUE }, { -it.count }, { it.code })
        }
    }

    private fun memberOrder(latency: (ServerProfile) -> Long?) = Comparator<ServerProfile> { a, b ->
        compareValuesBy(a, b, { latency(it) ?: Long.MAX_VALUE }, { it.name }, { it.id })
    }
}
