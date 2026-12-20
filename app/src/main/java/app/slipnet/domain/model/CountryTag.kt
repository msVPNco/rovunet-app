package app.slipnet.domain.model

import java.util.Locale

/** Country is presentation metadata, not proof of actual tunnel egress.
 * Offline parity with the Windows country parser. */
object CountryTag {
    private val codes = "AD AE AF AG AI AL AM AO AQ AR AS AT AU AW AX AZ BA BB BD BE BF BG BH BI BJ BL BM BN BO BQ BR BS BT BV BW BY BZ CA CC CD CF CG CH CI CK CL CM CN CO CR CU CV CW CX CY CZ DE DJ DK DM DO DZ EC EE EG EH ER ES ET FI FJ FK FM FO FR GA GB GD GE GF GG GH GI GL GM GN GP GQ GR GS GT GU GW GY HK HM HN HR HT HU ID IE IL IM IN IO IQ IR IS IT JE JM JO JP KE KG KH KI KM KN KP KR KW KY KZ LA LB LC LI LK LR LS LT LU LV LY MA MC MD ME MF MG MH MK ML MM MN MO MP MQ MR MS MT MU MV MW MX MY MZ NA NC NE NF NG NI NL NO NP NR NU NZ OM PA PE PF PG PH PK PL PM PN PR PS PT PW PY QA RE RO RS RU RW SA SB SC SD SE SG SH SI SJ SK SL SM SN SO SR SS ST SV SX SY SZ TC TD TF TG TH TJ TK TL TM TN TO TR TT TV TW TZ UA UG UM US UY UZ VA VC VE VG VI VN VU WF WS YE YT ZA ZM ZW".split(" ").toSet()
    private val names = mapOf(
        "united states" to "US",
        "usa" to "US",
        "america" to "US",
        "آمریکا" to "US",
        "امریکا" to "US",
        "ایالات متحده" to "US",
        "united kingdom" to "GB",
        "uk" to "GB",
        "england" to "GB",
        "britain" to "GB",
        "انگلیس" to "GB",
        "بریتانیا" to "GB",
        "لندن" to "GB",
        "germany" to "DE",
        "deutschland" to "DE",
        "آلمان" to "DE",
        "آلمانی" to "DE",
        "netherlands" to "NL",
        "holland" to "NL",
        "هلند" to "NL",
        "هلندی" to "NL",
        "france" to "FR",
        "فرانسه" to "FR",
        "turkey" to "TR",
        "turkiye" to "TR",
        "ترکیه" to "TR",
        "استانبول" to "TR",
        "canada" to "CA",
        "کانادا" to "CA",
        "russia" to "RU",
        "روسیه" to "RU",
        "مسکو" to "RU",
        "india" to "IN",
        "هند" to "IN",
        "japan" to "JP",
        "ژاپن" to "JP",
        "singapore" to "SG",
        "سنگاپور" to "SG",
        "united arab emirates" to "AE",
        "emirates" to "AE",
        "dubai" to "AE",
        "امارات" to "AE",
        "دبی" to "AE",
        "finland" to "FI",
        "فنلاند" to "FI",
        "sweden" to "SE",
        "سوئد" to "SE",
        "norway" to "NO",
        "نروژ" to "NO",
        "denmark" to "DK",
        "دانمارک" to "DK",
        "switzerland" to "CH",
        "سوئیس" to "CH",
        "سوییس" to "CH",
        "austria" to "AT",
        "اتریش" to "AT",
        "ireland" to "IE",
        "ایرلند" to "IE",
        "iceland" to "IS",
        "ایسلند" to "IS",
        "belgium" to "BE",
        "بلژیک" to "BE",
        "italy" to "IT",
        "ایتالیا" to "IT",
        "spain" to "ES",
        "اسپانیا" to "ES",
        "portugal" to "PT",
        "پرتغال" to "PT",
        "greece" to "GR",
        "یونان" to "GR",
        "poland" to "PL",
        "لهستان" to "PL",
        "romania" to "RO",
        "رومانی" to "RO",
        "bulgaria" to "BG",
        "بلغارستان" to "BG",
        "hungary" to "HU",
        "مجارستان" to "HU",
        "czechia" to "CZ",
        "czech republic" to "CZ",
        "چک" to "CZ",
        "جمهوری چک" to "CZ",
        "slovakia" to "SK",
        "اسلواکی" to "SK",
        "slovenia" to "SI",
        "اسلوونی" to "SI",
        "croatia" to "HR",
        "کرواسی" to "HR",
        "serbia" to "RS",
        "صربستان" to "RS",
        "bosnia" to "BA",
        "بوسنی" to "BA",
        "montenegro" to "ME",
        "مونته نگرو" to "ME",
        "macedonia" to "MK",
        "مقدونیه" to "MK",
        "albania" to "AL",
        "آلبانی" to "AL",
        "moldova" to "MD",
        "مولداوی" to "MD",
        "ukraine" to "UA",
        "اوکراین" to "UA",
        "belarus" to "BY",
        "بلاروس" to "BY",
        "lithuania" to "LT",
        "لیتوانی" to "LT",
        "latvia" to "LV",
        "لتونی" to "LV",
        "estonia" to "EE",
        "استونی" to "EE",
        "luxembourg" to "LU",
        "لوکزامبورگ" to "LU",
        "malta" to "MT",
        "مالت" to "MT",
        "cyprus" to "CY",
        "قبرس" to "CY",
        "kazakhstan" to "KZ",
        "قزاقستان" to "KZ",
        "armenia" to "AM",
        "ارمنستان" to "AM",
        "georgia" to "GE",
        "گرجستان" to "GE",
        "azerbaijan" to "AZ",
        "آذربایجان" to "AZ",
        "turkmenistan" to "TM",
        "ترکمنستان" to "TM",
        "uzbekistan" to "UZ",
        "ازبکستان" to "UZ",
        "kyrgyzstan" to "KG",
        "قرقیزستان" to "KG",
        "tajikistan" to "TJ",
        "تاجیکستان" to "TJ",
        "afghanistan" to "AF",
        "افغانستان" to "AF",
        "iraq" to "IQ",
        "عراق" to "IQ",
        "oman" to "OM",
        "عمان" to "OM",
        "qatar" to "QA",
        "قطر" to "QA",
        "kuwait" to "KW",
        "کویت" to "KW",
        "saudi arabia" to "SA",
        "عربستان" to "SA",
        "سعودی" to "SA",
        "jordan" to "JO",
        "اردن" to "JO",
        "lebanon" to "LB",
        "لبنان" to "LB",
        "israel" to "IL",
        "اسرائیل" to "IL",
        "egypt" to "EG",
        "مصر" to "EG",
        "morocco" to "MA",
        "مراکش" to "MA",
        "مغرب" to "MA",
        "tunisia" to "TN",
        "تونس" to "TN",
        "algeria" to "DZ",
        "الجزایر" to "DZ",
        "nigeria" to "NG",
        "نیجریه" to "NG",
        "kenya" to "KE",
        "کنیا" to "KE",
        "south africa" to "ZA",
        "آفریقای جنوبی" to "ZA",
        "brazil" to "BR",
        "برزیل" to "BR",
        "argentina" to "AR",
        "آرژانتین" to "AR",
        "chile" to "CL",
        "شیلی" to "CL",
        "mexico" to "MX",
        "مکزیک" to "MX",
        "australia" to "AU",
        "استرالیا" to "AU",
        "new zealand" to "NZ",
        "نیوزیلند" to "NZ",
        "china" to "CN",
        "چین" to "CN",
        "hong kong" to "HK",
        "هنگ کنگ" to "HK",
        "taiwan" to "TW",
        "تایوان" to "TW",
        "south korea" to "KR",
        "korea" to "KR",
        "کره جنوبی" to "KR",
        "کره" to "KR",
        "malaysia" to "MY",
        "مالزی" to "MY",
        "indonesia" to "ID",
        "اندونزی" to "ID",
        "thailand" to "TH",
        "تایلند" to "TH",
        "vietnam" to "VN",
        "ویتنام" to "VN",
        "philippines" to "PH",
        "فیلیپین" to "PH",
        "pakistan" to "PK",
        "پاکستان" to "PK",
        "bangladesh" to "BD",
        "بنگلادش" to "BD",
        "iran" to "IR",
        "ایران" to "IR"
    ).entries.sortedByDescending { it.key.length }
    private val upperCode = Regex("(?<![\\p{L}])[A-Z]{2}(?![\\p{L}])")
    fun flag(code: String): String = if (code !in codes) "" else
        code.map { String(Character.toChars(0x1f1e6 + it.code - 'A'.code)) }.joinToString("")
    fun panelCountry(name: String): String {
        if (name.length < 10 || name[4] != ' ' || name[5] != '[' || name[8] != ']' || name[9] != ' ') return ""
        val code = name.substring(6,8)
        return code.takeIf { it in codes && name.startsWith("${flag(it)} [$it] ") }.orEmpty()
    }
    fun from(name: String): String {
        val text = name.trim()
        val points = text.codePoints().toArray()
        for (i in 0 until points.size - 1) {
            val a = points[i]; val b = points[i+1]
            if (a in 0x1f1e6..0x1f1ff && b in 0x1f1e6..0x1f1ff) {
                val code = "${('A'.code+a-0x1f1e6).toChar()}${('A'.code+b-0x1f1e6).toChar()}"
                if (code in codes) return code
            }
        }
        upperCode.findAll(text).firstOrNull { it.value in codes }?.let { return it.value }
        for ((label, code) in names) {
            var start = 0
            while (start < text.length) {
                val i = text.indexOf(label, start, ignoreCase = true)
                if (i < 0) break
                val end = i + label.length
                if ((i == 0 || !text[i-1].isLetterOrDigit()) && (end == text.length || !text[end].isLetterOrDigit())) return code
                start = i + label.length
            }
        }
        return ""
    }
    fun display(code: String, locale: Locale): String = if (code !in codes) "" else
        "${flag(code)} $code · ${Locale("", code).getDisplayCountry(locale).ifBlank { code }}"
    fun stripPanel(name: String): String = if (panelCountry(name).isEmpty()) name else name.substring(10)
    fun preservePanel(previous: String, edited: String): String {
        val country = panelCountry(previous)
        return if (country.isEmpty()) edited else "${flag(country)} [$country] ${stripPanel(edited)}"
    }
    fun updatePanelName(local: String, remote: String): String {
        val country = panelCountry(remote)
        return if (country.isEmpty()) stripPanel(local) else "${flag(country)} [$country] ${stripPanel(local)}"
    }
    /** null = all; empty string = unknown. Filtering is a projection; never mutate source. */
    fun matches(name: String, filter: String?): Boolean = filter == null || from(name) == filter
    fun <T> filter(items: List<T>, filter: String?, name: (T) -> String): List<T> =
        if (filter == null) items else items.filter { matches(name(it), filter) }
}
