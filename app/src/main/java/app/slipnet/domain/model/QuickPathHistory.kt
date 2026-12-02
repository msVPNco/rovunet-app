package app.slipnet.domain.model

/** Bounded local outcomes scoped to a physical route and configuration. Positive evidence requires verified HTTPS. */
internal class QuickPathHistory {
    private data class Key(val network: String, val profileId: Long)
    private data class Sample(val at: Long, val latency: Long?)
    private data class Entry(val settings: ServerProfile, val samples: List<Sample>)
    private data class Rank(val profile: ServerProfile, val reliability: Double, val latency: Long)
    private val entries = LinkedHashMap<Key, Entry>()

    fun record(network: String, profile: ServerProfile, latency: Long?, now: Long) {
        val key = Key(network, profile.id)
        val settings = ProfileDuplicates.key(profile)
        val prior = samples(entries.remove(key), settings, now)
        entries[key] = Entry(settings, (prior + Sample(now, latency?.takeIf { it > 0 })).takeLast(12))
        if (entries.size > 512) entries.remove(entries.keys.first())
    }

    fun order(network: String, profiles: List<ServerProfile>, now: Long): List<ServerProfile> =
        profiles.mapNotNull { profile ->
            val entry = entries[Key(network, profile.id)]
            val history = if (entry == null) emptyList() else samples(entry, ProfileDuplicates.key(profile), now)
            val failures = history.asReversed().takeWhile { it.latency == null }.size
            if (failures > 0 && now - history.last().at < 15_000L * (1L shl (failures - 1).coerceAtMost(4))) {
                null
            } else {
                val successes = history.mapNotNull(Sample::latency).sorted()
                Rank(profile, if (history.isEmpty()) 0.5 else successes.size.toDouble() / history.size,
                    successes.getOrNull(successes.size / 2) ?: Long.MAX_VALUE)
            }
        }.sortedWith(compareBy<Rank> { ProfileCollections.isDns(it.profile) }
            .thenByDescending { it.reliability }.thenBy { it.latency }).map(Rank::profile)

    private fun samples(entry: Entry?, settings: ServerProfile, now: Long): List<Sample> =
        if (entry?.settings == settings) entry.samples.filter { now - it.at in 0..86_400_000L } else emptyList()
}
