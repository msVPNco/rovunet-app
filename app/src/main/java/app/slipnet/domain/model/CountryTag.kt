package app.slipnet.domain.model

/**
 * Offline country label for a profile, derived from what the feed already says
 * about it. Nothing here resolves DNS, contacts a service, or guesses from the
 * server address: a label we cannot justify stays empty ("unknown") and the UI
 * shows it as such.
 *
 * Order: regional-indicator flag, then an upper-case ISO code token, then a
 * country name in Persian or English.
 */
object CountryTag {
    /** ISO 3166-1 alpha-2 codes we accept from a name. */
    private const val CODES =
        "AD AE AF AG AI AL AM AO AQ AR AS AT AU AW AX AZ BA BB BD BE BF BG BH BI BJ BL BM BN BO BQ BR BS BT BV BW BY BZ " +
        "CA CC CD CF CG CH CI CK CL CM CN CO CR CU CV CW CX CY CZ DE DJ DK DM DO DZ EC EE EG EH ER ES ET FI FJ FK FM FO FR " +
        "GA GB GD GE GF GG GH GI GL GM GN GP GQ GR GS GT GU GW GY HK HM HN HR HT HU ID IE IL IM IN IO IQ IR IS IT JE JM JO JP " +
        "KE KG KH KI KM KN KP KR KW KY KZ LA LB LC LI LK LR LS LT LU LV LY MA MC MD ME MF MG MH MK ML MM MN MO MP MQ MR MS MT " +
        "MU MV MW MX MY MZ NA NC NE NF NG NI NL NO NP NR NU NZ OM PA PE PF PG PH PK PL PM PN PR PS PT PW PY QA RE RO RS RU RW " +
        "SA SB SC SD SE SG SH SI SJ SK SL SM SN SO SR SS ST SV SX SY SZ TC TD TF TG TH TJ TK TL TM TN TO TR TT TV TW TZ UA UG " +
        "UM US UY UZ VA VC VE VG VI VN VU WF WS YE YT ZA ZM ZW"

    private val codes: Set<String> = CODES.split(' ').filter { it.length == 2 }.toSet()

    private val codePoints = 0x1F1E6..0x1F1FF
    private const val LETTER_A = 'A'.code

    /**
     * Lower-case aliases seen in panel remarks and public feeds. Longer keys win,
     * so "کره جنوبی" is not read as "کره". Matching is whole-word and Unicode-aware.
     */
    private val names: Map<String, String> = mutableMapOf<String, String>().apply {
        fun add(code: String, vararg labels: String): Unit {
            for (label in labels) put(label.lowercase(), code)
        }
        add("US", "united states", "usa", "america", "آمریکا", "امریکا", "ایالات متحده")
        add("GB", "united kingdom", "uk", "england", "britain", "انگلیس", "بریتانیا", "لندن")
        add("DE", "germany", "deutschland", "آلمان", "آلمانی")
        add("NL", "netherlands", "holland", "هلند", "هلندی")
        add("FR", "france", "فرانسه")
        add("TR", "turkey", "turkiye", "ترکیه", "استانبول")
        add("CA", "canada", "کانادا")
        add("RU", "russia", "روسیه", "مسکو")
        add("IN", "india", "هند")
        add("JP", "japan", "ژاپن")
        add("SG", "singapore", "سنگاپور", "سنگاپور")
        add("AE", "united arab emirates", "emirates", "dubai", "امارات", "دبی")
        add("FI", "finland", "فنلاند")
        add("SE", "sweden", "سوئد")
        add("NO", "norway", "نروژ")
        add("DK", "denmark", "دانمارک")
        add("CH", "switzerland", "سوئیس", "سوییس")
        add("AT", "austria", "اتریش")
        add("IE", "ireland", "ایرلند")
        add("IS", "iceland", "ایسلند")
        add("BE", "belgium", "بلژیک")
        add("IT", "italy", "ایتالیا")
        add("ES", "spain", "اسپانیا")
        add("PT", "portugal", "پرتغال")
        add("GR", "greece", "یونان")
        add("PL", "poland", "لهستان")
        add("RO", "romania", "رومانی")
        add("BG", "bulgaria", "بلغارستان")
        add("HU", "hungary", "مجارستان")
        add("CZ", "czechia", "czech republic", "چک", "جمهوری چک")
        add("SK", "slovakia", "اسلواکی")
        add("SI", "slovenia", "اسلوونی")
        add("HR", "croatia", "کرواسی")
        add("RS", "serbia", "صربستان")
        add("BA", "bosnia", "بوسنی")
        add("ME", "montenegro", "مونته نگرو")
        add("MK", "macedonia", "مقدونیه")
        add("AL", "albania", "آلبانی")
        add("MD", "moldova", "مولداوی")
        add("UA", "ukraine", "اوکراین")
        add("BY", "belarus", "بلاروس")
        add("LT", "lithuania", "لیتوانی")
        add("LV", "latvia", "لتونی")
        add("EE", "estonia", "استونی")
        add("LU", "luxembourg", "لوکزامبورگ")
        add("MT", "malta", "مالت")
        add("CY", "cyprus", "قبرس")
        add("KZ", "kazakhstan", "قزاقستان")
        add("AM", "armenia", "ارمنستان")
        add("GE", "georgia", "گرجستان")
        add("AZ", "azerbaijan", "آذربایجان")
        add("TM", "turkmenistan", "ترکمنستان")
        add("UZ", "uzbekistan", "ازبکستان")
        add("KG", "kyrgyzstan", "قرقیزستان")
        add("TJ", "tajikistan", "تاجیکستان")
        add("AF", "afghanistan", "افغانستان")
        add("IQ", "iraq", "عراق")
        add("OM", "oman", "عمان")
        add("QA", "qatar", "قطر")
        add("KW", "kuwait", "کویت")
        add("SA", "saudi arabia", "عربستان", "سعودی")
        add("JO", "jordan", "اردن")
        add("LB", "lebanon", "لبنان")
        add("IL", "israel", "اسرائیل")
        add("EG", "egypt", "مصر")
        add("MA", "morocco", "مراکش", "مغرب")
        add("TN", "tunisia", "تونس")
        add("DZ", "algeria", "الجزایر")
        add("NG", "nigeria", "نیجریه")
        add("KE", "kenya", "کنیا")
        add("ZA", "south africa", "آفریقای جنوبی")
        add("BR", "brazil", "برزیل")
        add("AR", "argentina", "آرژانتین")
        add("CL", "chile", "شیلی")
        add("MX", "mexico", "مکزیک")
        add("AU", "australia", "استرالیا")
        add("NZ", "new zealand", "نیوزیلند")
        add("CN", "china", "چین")
        add("HK", "hong kong", "هنگ کنگ")
        add("TW", "taiwan", "تایوان")
        add("KR", "south korea", "korea", "کره جنوبی", "کره")
        add("MY", "malaysia", "مالزی")
        add("ID", "indonesia", "اندونزی")
        add("TH", "thailand", "تایلند")
        add("VN", "vietnam", "ویتنام")
        add("PH", "philippines", "فیلیپین")
        add("PK", "pakistan", "پاکستان")
        add("BD", "bangladesh", "بنگلادش")
        add("IR", "iran", "ایران")
    }

    private val matchers: List<Pair<Regex, String>> by lazy {
        names.entries.sortedByDescending { it.key.length }.map { (label, code) ->
            Regex("(?<![\\p{L}\\p{N}])" + Regex.escape(label) + "(?![\\p{L}\\p{N}])", RegexOption.IGNORE_CASE) to code
        }
    }

    /** ISO code for [name], or "" when the name says nothing we can rely on. */
    fun from(name: String): String {
        val text = name.trim()
        if (text.isEmpty()) return ""
        flagIn(text)?.let { return it }
        upperCodeIn(text)?.let { return it }
        for ((pattern, code) in matchers) if (pattern.containsMatchIn(text)) return code
        return ""
    }

    /** Two adjacent regional indicators, e.g. 🇩🇪. */
    private fun flagIn(text: String): String? {
        val points = text.codePoints().toArray()
        for (i in 0 until points.size - 1) {
            val first = points[i]
            val second = points[i + 1]
            if (first in codePoints && second in codePoints) {
                val code = "" + (first - codePoints.first + LETTER_A).toChar() + (second - codePoints.first + LETTER_A).toChar()
                if (code in codes) return code
            }
        }
        return null
    }

    /**
     * An upper-case two-letter token. Lower-case is ignored on purpose: "in" and
     * "it" are ordinary words, while feeds write server codes in capitals.
     */
    private fun upperCodeIn(text: String): String? {
        val match = Regex("(?<![A-Za-z])([A-Z]{2})(?![A-Za-z])").findAll(text)
            .map { it.groupValues[1] }
            .firstOrNull { it in codes }
        return match
    }

    /** Flag emoji for a code, or the code itself when we have no label. */
    fun display(code: String): String {
        if (code.length != 2 || code !in codes) return ""
        return String(Character.toChars(codePoints.first + (code[0].code - LETTER_A))) +
            String(Character.toChars(codePoints.first + (code[1].code - LETTER_A)))
    }

    fun knows(code: String): Boolean = code in codes
}
