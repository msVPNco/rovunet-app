using System.Reflection;
using System.Text.Json;
using Avalonia.Media;
using Avalonia;

namespace Rovunet.Desktop;

public static class L
{
    /// <summary>One UI language: code, name written in that language, and its direction.</summary>
    public sealed record Option(string Code, string Name, bool Rtl);

    /// <summary>
    /// Every language the app offers, matching the Windows client and the Android build.
    /// The four original languages come first, in the order the pickers have always shown.
    /// </summary>
    public static readonly Option[] Options =
    [
        new("fa","فارسی",true), new("en","English",false), new("ru","Русский",false), new("zh-CN","简体中文",false),
        new("ar","العربية",true), new("tr","Türkçe",false), new("my","မြန်မာ",false), new("ur","اردو",true),
        new("hi","हिन्दी",false), new("bn","বাংলা",false), new("es","Español",false), new("fr","Français",false),
        new("pt","Português",false), new("vi","Tiếng Việt",false), new("id","Bahasa Indonesia",false), new("th","ไทย",false)
    ];

    public static IReadOnlyList<string> Codes => Options.Select(o=>o.Code).ToArray();
    public static string NameOf(string code) => Options.FirstOrDefault(o=>o.Code==code)?.Name ?? code;
    public static bool IsRtl(string code) => Options.FirstOrDefault(o=>o.Code==code)?.Rtl ?? false;

    static readonly Dictionary<string,Dictionary<string,string>> all=Load();
    static Dictionary<string,Dictionary<string,string>> Load()
    {
        var result=new Dictionary<string,Dictionary<string,string>>();var assembly=Assembly.GetExecutingAssembly();
        foreach(string code in Options.Select(o=>o.Code)){
            var words=new Dictionary<string,string>();
            foreach(string name in assembly.GetManifestResourceNames().Where(n=>n.EndsWith("."+code+".json",StringComparison.Ordinal)).OrderBy(n=>n.Contains("MacLocales")?1:0)){
                using var stream=assembly.GetManifestResourceStream(name)!;foreach(var pair in JsonSerializer.Deserialize<Dictionary<string,string>>(stream)!)words[pair.Key]=pair.Value;
            }
            result[code]=words;
        }
        return result;
    }
    public static string Language {get;set;}="fa";
    public static string Text(string key)=>all.GetValueOrDefault(Language,all["en"]).GetValueOrDefault(key,all["en"].GetValueOrDefault(key,key));
    public static FlowDirection Direction=>IsRtl(Language)?FlowDirection.RightToLeft:FlowDirection.LeftToRight;
    public static FontFamily TechnicalFont=>new(OperatingSystem.IsMacOS()?"Menlo":"Consolas, monospace");
    public static FontFamily Font=>OperatingSystem.IsMacOS()?FontFamily.Default:new(Language switch{
        "fa" or "ar" or "ur"=>"avares://Rovunet/Assets#Vazirmatn",
        "zh-CN"=>"PingFang SC, Microsoft YaHei UI",
        "hi" or "bn"=>"Nirmala UI, Segoe UI",
        "my"=>"Myanmar Text, Segoe UI",
        "th"=>"Leelawadee UI, Segoe UI",
        _=>"Segoe UI, Helvetica Neue"});
}
