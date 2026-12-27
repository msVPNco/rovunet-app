using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Rovunet.Core;

public static class CountryHint
{
    static readonly Regex Protocol=new(@"(?<!\p{L})(?:WS|SS)(?!\p{L})",RegexOptions.CultureInvariant);
    static readonly Regex EmptyBrackets=new(@"\[\s*\]",RegexOptions.CultureInvariant);
    static readonly Regex Spaces=new(@"[ \t]{2,}",RegexOptions.CultureInvariant);
    static readonly Regex BracketCode=new(@"\[\s*([A-Z]{2})\s*\]",RegexOptions.CultureInvariant);
    static readonly Regex Flags=new(@"(?:\uD83C[\uDDE6-\uDDFF]){2}",RegexOptions.CultureInvariant);
    public static string From(string title)
    {
        var flags=Flags.Matches(title).Select(m=>CountryTag.From(m.Value)).Where(c=>c.Length>0).Distinct().Take(2).ToArray();
        if(flags.Length>1)return "";
        if(flags.Length==1)return flags[0];
        foreach(Match match in BracketCode.Matches(title))
            if(CountryTag.Knows(match.Groups[1].Value))return match.Groups[1].Value;
        // WS and SS are ambiguous without an explicit country marker.
        return CountryTag.From(Protocol.Replace(title," "));
    }
    public static string Declared(Profile profile)
    {
        // Older imports persisted the WS in "VLESS WS TLS" as Samoa.
        string cached=profile.CountryCode.ToUpperInvariant();
        if(CountryTag.Knows(cached)&&cached is not ("WS" or "SS"))return cached;
        return From(profile.Name);
    }
    public static string Name(string iso,string language)
    {
        if(Names.TryGetValue((language,iso),out var local))return local;
        try{return new RegionInfo(iso).EnglishName;}catch(ArgumentException){return iso;}
    }
    static readonly Dictionary<(string,string),string> Names=new();
    static CountryHint(){
        foreach(var line in new[]{
            "US|United States|آمریکا|США|美国","DE|Germany|آلمان|Германия|德国","CA|Canada|کانادا|Канада|加拿大",
            "FR|France|فرانسه|Франция|法国","NL|Netherlands|هلند|Нидерланды|荷兰","PL|Poland|لهستان|Польша|波兰",
            "GB|United Kingdom|بریتانیا|Великобритания|英国","IR|Iran|ایران|Иран|伊朗","RU|Russia|روسیه|Россия|俄罗斯",
            "FI|Finland|فنلاند|Финляндия|芬兰","TR|Türkiye|ترکیه|Турция|土耳其","JP|Japan|ژاپن|Япония|日本",
            "SG|Singapore|سنگاپور|Сингапур|新加坡","AE|United Arab Emirates|امارات|ОАЭ|阿联酋","CN|China|چین|Китай|中国",
            "CH|Switzerland|سوئیس|Швейцария|瑞士","SE|Sweden|سوئد|Швеция|瑞典","IN|India|هند|Индия|印度",
            "AU|Australia|استرالیا|Австралия|澳大利亚","ES|Spain|اسپانیا|Испания|西班牙","IT|Italy|ایتالیا|Италия|意大利"
        }){
            var v=line.Split('|');int i=0;
            foreach(var lang in new[]{"en","fa","ru","zh-CN"})Names[(lang,v[0])]=v[++i];
        }
    }
    public static string Title(string title,string iso){
        string Clean(string text)=>Spaces.Replace(EmptyBrackets.Replace(text," "), " ").Trim(' ','·','-','|','_');
        if(!CountryTag.Knows(iso))return Clean(title);
        // Keep a panel's [US] tag whole. Removing only its letters used to
        // leave [] in front of every path. Never rewrite the stored name.
        var flag=CountryTag.Display(iso);
        string stripped=Clean(title.Replace(flag,""));
        if(BracketCode.IsMatch(stripped))return stripped;
        foreach(var token in new[]{iso,Name(iso,"en"),Name(iso,"fa"),Name(iso,"ru"),Name(iso,"zh-CN")}.Distinct()){
            if(token is "WS" or "SS"||!stripped.Contains(token,StringComparison.Ordinal))continue;
            stripped=Regex.Replace(stripped,@"(?<![\p{L}\p{N}])"+Regex.Escape(token)+@"(?![\p{L}\p{N}])","",RegexOptions.CultureInvariant);
        }
        stripped=Clean(stripped);
        return stripped.Length==0?Clean(title):stripped;
    }
    public static HashSet<string> Codes(string filter)=>filter.Split(',',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries)
        .Where(c=>c=="?"||CountryTag.Knows(c)).Select(c=>c.ToUpperInvariant()).ToHashSet(StringComparer.Ordinal);
    public static bool Matches(string iso,string filter){
        var codes=Codes(filter);
        return codes.Count==0||codes.Contains(iso.Length==0?"?":iso);
    }
    public static string Toggle(string filter,string iso){
        var codes=Codes(filter);if(!codes.Add(iso))codes.Remove(iso);
        return string.Join(',',codes.Order(StringComparer.Ordinal));
    }
}
