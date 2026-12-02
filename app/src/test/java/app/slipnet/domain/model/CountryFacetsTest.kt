package app.slipnet.domain.model

import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Test

class CountryFacetsTest {
    private fun profile(name: String, country: String, id: Long = 0) =
        ServerProfile(id = id, name = name, countryCode = country)

    @Test
    fun facetsCountEachCountryAndFindItsBestTime() {
        val list = listOf(
            profile("DE one", "DE", 1), profile("DE two", "DE", 2),
            profile("US one", "US", 3), profile("Mystery", "", 4)
        )
        val times = mapOf(1L to 300L, 2L to 120L, 3L to 200L)
        val facets = CountryFacets.facets(list) { times[it.id] }
        assertEquals(listOf("DE", "US", ""), facets.map { it.code })
        assertEquals(2, facets[0].count)
        assertEquals(120L, facets[0].fastestMs)
        assertEquals(null, facets[2].fastestMs)
    }

    @Test
    fun unknownIsAlwaysLastEvenWhenItIsTheQuickest() {
        val list = listOf(profile("Mystery", "", 1), profile("Berlin", "DE", 2))
        val facets = CountryFacets.facets(list) { if (it.id == 1L) 10L else 900L }
        assertEquals(listOf("DE", ""), facets.map { it.code })
    }

    @Test
    fun filterKeepsOneCountryOnly() {
        val list = listOf(profile("a", "DE", 1), profile("b", "US", 2), profile("c", "", 3))
        assertEquals(listOf(1L), CountryFacets.of(list, "DE").map { it.id })
        assertEquals(3, CountryFacets.of(list, null).size)
        // The unknown bucket has its own code and is not "everything".
        assertEquals(listOf(3L), CountryFacets.of(list, CountryFacets.UNKNOWN).map { it.id })
    }

    @Test
    fun fastestSkipsEntriesWithoutAMeasurement() {
        val list = (1..8).map { profile("p$it", "DE", it.toLong()) }
        val times = mapOf(1L to 900L, 2L to 100L, 3L to 500L, 4L to 50L, 5L to 700L)
        val fastest = CountryFacets.fastest(list) { times[it.id] }
        assertEquals(listOf(4L, 2L, 3L, 5L, 1L), fastest.map { it.id })
    }

    @Test
    fun fastestReturnsWhatItHasWhenFewerAnswered() {
        val list = (1..3).map { profile("p$it", "DE", it.toLong()) }
        val fastest = CountryFacets.fastest(list) { if (it.id == 2L) 40L else null }
        assertEquals(listOf(2L), fastest.map { it.id })
        assertTrue(CountryFacets.fastest(emptyList()) { null }.isEmpty())
    }

    @Test
    fun groupsFollowFacetOrderAndSortMembers() {
        val list = listOf(
            profile("DE slow", "DE", 1), profile("DE quick", "DE", 2),
            profile("US", "US", 3), profile("?", "", 4)
        )
        val times = mapOf(1L to 500L, 2L to 100L, 3L to 300L)
        val groups = CountryFacets.groups(list) { times[it.id] }
        assertEquals(listOf("DE", "US", ""), groups.map { it.code })
        assertEquals(listOf(2L, 1L), groups[0].members.map { it.id })
    }

    @Test
    fun codesAreNormalisedAndUnknownCodesFallBackToTheBucket() {
        assertEquals("DE", CountryFacets.codeOf(profile("x", "de")))
        assertEquals(CountryFacets.UNKNOWN, CountryFacets.codeOf(profile("x", "ZZ")))
        assertEquals(CountryFacets.UNKNOWN, CountryFacets.codeOf(profile("x", "DEU")))
    }

    @Test
    fun storedFilterDropsJunkInsteadOfHidingEverything() {
        assertEquals(setOf("DE", "NL"), CountryFacets.parseFilter("de, NL ,ZZ,,"))
        assertEquals(setOf("US"), CountryFacets.parseFilter("US"))
        assertTrue(CountryFacets.parseFilter("").isEmpty())
        assertTrue(CountryFacets.parseFilter("garbage").isEmpty())
    }
}
