namespace Rovunet.Core;

/// <summary>
/// Offline country label for a profile, derived from what the feed already says
/// about it. Nothing here resolves DNS, contacts a service, or guesses from the
/// server address: a label we cannot justify stays empty ("unknown") and the UI
/// shows it as such.
///
/// Order: regional-indicator flag, then an upper-case ISO code token, then a
/// country name in Persian or English. Mirrors the Android CountryTag so both
/// clients group a feed the same way.
/// </summary>
public static class CountryTag
{
    const string Codes =
        "AD AE AF AG AI AL AM AO AQ AR AS AT AU AW AX AZ BA BB BD BE BF BG BH BI BJ BL BM BN BO BQ BR BS BT BV BW BY BZ " +
        "CA CC CD CF CG CH CI CK CL CM CN CO CR CU CV CW CX CY CZ DE DJ DK DM DO DZ EC EE EG EH ER ES ET FI FJ FK FM FO FR " +
        "GA GB GD GE GF GG GH GI GL GM GN GP GQ GR GS GT GU GW GY HK HM HN HR HT HU ID IE IL IM IN IO IQ IR IS IT JE JM JO JP " +
        "KE KG KH KI KM KN KP KR KW KY KZ LA LB LC LI LK LR LS LT LU LV LY MA MC MD ME MF MG MH MK ML MM MN MO MP MQ MR MS MT " +
        "MU MV MW MX MY MZ NA NC NE NF NG NI NL NO NP NR NU NZ OM PA PE PF PG PH PK PL PM PN PR PS PT PW PY QA RE RO RS RU RW " +
        "SA SB SC SD SE SG SH SI SJ SK SL SM SN SO SR SS ST SV SX SY SZ TC TD TF TG TH TJ TK TL TM TN TO TR TT TV TW TZ UA UG " +
        "UM US UY UZ VA VC VE VG VI VN VU WF WS YE YT ZA ZM ZW";

    static readonly HashSet<string> codes = Codes.Split(' ').Where(c => c.Length == 2).ToHashSet(StringComparer.Ordinal);

    /// <summary>Country names and aliases seen in panel remarks and public feeds.</summary>
    static readonly Dictionary<string,string> names = new(StringComparer.OrdinalIgnoreCase)
    {
        ["united states"]="US",["usa"]="US",["america"]="US",["آمریکا"]="US",["امریکا"]="US",["ایالات متحده"]="US",
        ["united kingdom"]="GB",["uk"]="GB",["england"]="GB",["britain"]="GB",["انگلیس"]="GB",["بریتانیا"]="GB",["لندن"]="GB",
        ["germany"]="DE",["deutschland"]="DE",["آلمان"]="DE",["آلمانی"]="DE",
        ["netherlands"]="NL",["holland"]="NL",["هلند"]="NL",["هلندی"]="NL",
        ["france"]="FR",["فرانسه"]="FR",
        ["turkey"]="TR",["turkiye"]="TR",["ترکیه"]="TR",["استانبول"]="TR",
        ["canada"]="CA",["کانادا"]="CA",
        ["russia"]="RU",["روسیه"]="RU",["مسکو"]="RU",
        ["india"]="IN",["هند"]="IN",
        ["japan"]="JP",["ژاپن"]="JP",
        ["singapore"]="SG",["سنگاپور"]="SG",
        ["united arab emirates"]="AE",["emirates"]="AE",["dubai"]="AE",["امارات"]="AE",["دبی"]="AE",
        ["finland"]="FI",["فنلاند"]="FI",
        ["sweden"]="SE",["سوئد"]="SE",
        ["norway"]="NO",["نروژ"]="NO",
        ["denmark"]="DK",["دانمارک"]="DK",
        ["switzerland"]="CH",["سوئیس"]="CH",["سوییس"]="CH",
        ["austria"]="AT",["اتریش"]="AT",
        ["ireland"]="IE",["ایرلند"]="IE",
        ["iceland"]="IS",["ایسلند"]="IS",
        ["belgium"]="BE",["بلژیک"]="BE",
        ["italy"]="IT",["ایتالیا"]="IT",
        ["spain"]="ES",["اسپانیا"]="ES",
        ["portugal"]="PT",["پرتغال"]="PT",
        ["greece"]="GR",["یونان"]="GR",
        ["poland"]="PL",["لهستان"]="PL",
        ["romania"]="RO",["رومانی"]="RO",
        ["bulgaria"]="BG",["بلغارستان"]="BG",
        ["hungary"]="HU",["مجارستان"]="HU",
        ["czechia"]="CZ",["czech republic"]="CZ",["چک"]="CZ",["جمهوری چک"]="CZ",
        ["slovakia"]="SK",["اسلواکی"]="SK",
        ["slovenia"]="SI",["اسلوونی"]="SI",
        ["croatia"]="HR",["کرواسی"]="HR",
        ["serbia"]="RS",["صربستان"]="RS",
        ["bosnia"]="BA",["بوسنی"]="BA",
        ["montenegro"]="ME",["مونته نگرو"]="ME",
        ["macedonia"]="MK",["مقدونیه"]="MK",
        ["albania"]="AL",["آلبانی"]="AL",
        ["moldova"]="MD",["مولداوی"]="MD",
        ["ukraine"]="UA",["اوکراین"]="UA",
        ["belarus"]="BY",["بلاروس"]="BY",
        ["lithuania"]="LT",["لیتوانی"]="LT",
        ["latvia"]="LV",["لتونی"]="LV",
        ["estonia"]="EE",["استونی"]="EE",
        ["luxembourg"]="LU",["لوکزامبورگ"]="LU",
        ["malta"]="MT",["مالت"]="MT",
        ["cyprus"]="CY",["قبرس"]="CY",
        ["kazakhstan"]="KZ",["قزاقستان"]="KZ",
        ["armenia"]="AM",["ارمنستان"]="AM",
        ["georgia"]="GE",["گرجستان"]="GE",
        ["azerbaijan"]="AZ",["آذربایجان"]="AZ",
        ["turkmenistan"]="TM",["ترکمنستان"]="TM",
        ["uzbekistan"]="UZ",["ازبکستان"]="UZ",
        ["kyrgyzstan"]="KG",["قرقیزستان"]="KG",
        ["tajikistan"]="TJ",["تاجیکستان"]="TJ",
        ["afghanistan"]="AF",["افغانستان"]="AF",
        ["iraq"]="IQ",["عراق"]="IQ",
        ["oman"]="OM",["عمان"]="OM",
        ["qatar"]="QA",["قطر"]="QA",
        ["kuwait"]="KW",["کویت"]="KW",
        ["saudi arabia"]="SA",["عربستان"]="SA",["سعودی"]="SA",
        ["jordan"]="JO",["اردن"]="JO",
        ["lebanon"]="LB",["لبنان"]="LB",
        ["israel"]="IL",["اسرائیل"]="IL",
        ["egypt"]="EG",["مصر"]="EG",
        ["morocco"]="MA",["مراکش"]="MA",["مغرب"]="MA",
        ["tunisia"]="TN",["تونس"]="TN",
        ["algeria"]="DZ",["الجزایر"]="DZ",
        ["nigeria"]="NG",["نیجریه"]="NG",
        ["kenya"]="KE",["کنیا"]="KE",
        ["south africa"]="ZA",["آفریقای جنوبی"]="ZA",
        ["brazil"]="BR",["برزیل"]="BR",
        ["argentina"]="AR",["آرژانتین"]="AR",
        ["chile"]="CL",["شیلی"]="CL",
        ["mexico"]="MX",["مکزیک"]="MX",
        ["australia"]="AU",["استرالیا"]="AU",
        ["new zealand"]="NZ",["نیوزیلند"]="NZ",
        ["china"]="CN",["چین"]="CN",
        ["hong kong"]="HK",["هنگ کنگ"]="HK",
        ["taiwan"]="TW",["تایوان"]="TW",
        ["south korea"]="KR",["korea"]="KR",["کره جنوبی"]="KR",["کره"]="KR",
        ["malaysia"]="MY",["مالزی"]="MY",
        ["indonesia"]="ID",["اندونزی"]="ID",
        ["thailand"]="TH",["تایلند"]="TH",
        ["vietnam"]="VN",["ویتنام"]="VN",
        ["philippines"]="PH",["فیلیپین"]="PH",
        ["pakistan"]="PK",["پاکستان"]="PK",
        ["bangladesh"]="BD",["بنگلادش"]="BD",
        ["iran"]="IR",["ایران"]="IR"
    };

    static readonly (string Label,string Code)[] matchers = names.Keys
        .OrderByDescending(k => k.Length)
        .Select(k => (k, names[k]))
        .ToArray();

    /// <summary>Exact panel-generated label: flag plus bracketed ISO code. It is metadata for display, not proof of actual egress.</summary>
    public static string PanelCountry(string? name)
    {
        if(name is null || name.Length<10 || name[4]!=' ' || name[5]!='[' || name[8]!=']' || name[9]!=' ')return "";
        string code=name.Substring(6,2);
        return Knows(code)&&name.StartsWith(Display(code)+" ["+code+"] ",StringComparison.Ordinal)?code:"";
    }

    /// <summary>ISO code for a profile name, or "" when the name says nothing we can rely on.</summary>
    public static string From(string name)
    {
        var text = (name ?? "").Trim();
        if (text.Length == 0) return "";
        var flag = FlagIn(text);
        if (flag != null) return flag;
        var upper = UpperCodeIn(text);
        if (upper != null) return upper;
        foreach (var (label, code) in matchers)
            if (ContainsWord(text, label)) return code;
        return "";
    }

    /// <summary>Two adjacent regional indicators, e.g. the flag emoji for Germany.</summary>
    static string? FlagIn(string text)
    {
        var points = text.EnumerateRunes().Select(r => r.Value).ToArray();
        for (int i = 0; i < points.Length - 1; i++)
        {
            int first = points[i], second = points[i + 1];
            if (first is >= 0x1F1E6 and <= 0x1F1FF && second is >= 0x1F1E6 and <= 0x1F1FF)
            {
                var code = "" + (char)('A' + first - 0x1F1E6) + (char)('A' + second - 0x1F1E6);
                if (codes.Contains(code)) return code;
            }
        }
        return null;
    }

    /// <summary>
    /// An upper-case two-letter token. Lower-case is ignored on purpose: "in" and
    /// "it" are ordinary words, while feeds write server codes in capitals.
    /// </summary>
    static string? UpperCodeIn(string text)
    {
        for (int i = 0; i + 1 < text.Length; i++)
        {
            char a = text[i], b = text[i + 1];
            if (a is not (>= 'A' and <= 'Z') || b is not (>= 'A' and <= 'Z')) continue;
            bool beforeOk = i == 0 || !char.IsLetter(text[i - 1]);
            bool afterOk = i + 2 >= text.Length || !char.IsLetter(text[i + 2]);
            if (beforeOk && afterOk && codes.Contains(new string([a, b]))) return new string([a, b]);
        }
        return null;
    }

    /// <summary>Whole-word, Unicode-aware match: "کره جنوبی" is not read as "کره".</summary>
    static bool ContainsWord(string text, string label)
    {
        int index = 0;
        while ((index = text.IndexOf(label, index, StringComparison.OrdinalIgnoreCase)) >= 0)
        {
            bool beforeOk = index == 0 || !char.IsLetterOrDigit(text[index - 1]);
            int end = index + label.Length;
            bool afterOk = end >= text.Length || !char.IsLetterOrDigit(text[end]);
            if (beforeOk && afterOk) return true;
            index += 1;
        }
        return false;
    }

    /// <summary>Flag emoji for a code, or "" when we have no label.</summary>
    public static string Display(string code)
    {
        if (code.Length != 2 || !codes.Contains(code)) return "";
        return string.Concat(code.ToUpperInvariant().Select(c => char.ConvertFromUtf32(0x1F1E6 + (c - 'A'))));
    }

    public static bool Knows(string code) => code.Length == 2 && codes.Contains(code.ToUpperInvariant());

    /// <summary>Country name in the user's language; falls back to the code.</summary>
    public static string NameOf(string code, System.Globalization.CultureInfo culture)
    {
        if (!Knows(code)) return "";
        try
        {
            var region = new System.Globalization.RegionInfo(code.ToUpperInvariant());
            return region.DisplayName.Length > 0 ? region.DisplayName : code.ToUpperInvariant();
        }
        catch (ArgumentException) { return code.ToUpperInvariant(); }
    }
}
