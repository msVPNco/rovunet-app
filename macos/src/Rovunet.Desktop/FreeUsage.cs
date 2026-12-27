using System.Globalization;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Rovunet.Core;
using Rovunet.Platform;

namespace Rovunet.Desktop;

public sealed partial class MainWindow
{
    // One signed donation, possibly many countries and routes. Never derive usage
    // from a device counter, a route count or the number of people using a path.
    sealed record FreeGroup(DonationItem Item,List<Profile> Routes);
    List<FreeGroup> SharedGroups(IEnumerable<Profile> profiles) => profiles
        .Where(p=>data.DonationPaths.ContainsKey(p.Id))
        .GroupBy(p=>(p.SourceId,data.DonationPaths[p.Id].Donation))
        .Select(g=>new FreeGroup(data.DonationPaths[g.First().Id],g.ToList())).ToList();

    static string Volume(long n)=>n==0?"0 GiB":n<(1L<<30)?Bytes(n):
        (n/(decimal)(1L<<30)).ToString("0.##",CultureInfo.InvariantCulture)+" GiB";
    static string ReportTime(DateTimeOffset sample)=>L.Text("FREE_REPORT")+"  "+
        "\u2066"+sample.ToLocalTime().ToString("yyyy-MM-dd HH:mm",CultureInfo.InvariantCulture)+"\u2069";

    Control GroupUsage(FreeGroup group,bool compact)
    {
        var item=group.Item;
        var body=new StackPanel{Name="DonationUsage",Spacing=4};
        bool valid=item is { Used:>=0 and <=RovunetFreeCatalog.QuotaBytes,Sample:not null };
        if(!compact){
            var countries=group.Routes.Select(CountryOf).Distinct().Select(CountryChipText);
            body.Children.Add(Label(string.Join(" · ",countries)+"  ·  "+string.Format(L.Text("PATH_COUNT"),group.Routes.Count),12,"Accent"));
        }
        string title=SharedBalance(item);
        if(valid){
            long used=item.Used!.Value;
            // Do not round a partially used donation up to exhausted.
            double pct=100d*used/RovunetFreeCatalog.QuotaBytes;
            string percent=(Math.Floor(pct*10)/10).ToString("0.#",CultureInfo.InvariantCulture)+"%";
            title+="  ·  "+L.Text("MAC_CONFIRMED_USAGE")+" \u2066"+Volume(used)+" ("+percent+")\u2069";
            body.Children.Add(new OverflowMarquee(Label(title,12),18));
            var meter=Meter(pct/100,"DonationUsedMeter",pct>=90?"Yellow":"Accent");
            AutomationProperties.SetName(meter,title);body.Children.Add(meter);
        }else body.Children.Add(Label(title,12,"Yellow"));
        if(!compact){
            var expiry=item.Expires is {} end?L.Text("MAC_EXPIRY")+" "+end.ToLocalTime().ToString("g"):L.Text("MAC_NO_EXPIRY");
            string details=valid?ReportTime(item.Sample!.Value)+" · "+expiry:expiry;
            body.Children.Add(Label(details,11,"Muted"));
        }
        return body;
    }

    void AddFreeSummary(StackPanel body,List<Profile> rows,bool expanded)
    {
        var groups=SharedGroups(rows);
        if(groups.Count==0)return;
        // A collapsed card previews only its active/selected group. No sum of caps.
        var current=groups.FirstOrDefault(g=>g.Routes.Any(p=>p.Id==activeId))??
            groups.FirstOrDefault(g=>g.Routes.Any(p=>p.Id==data.SelectedId))??groups[0];
        var preview=new StackPanel{Spacing=5,Margin=new(12,2,12,6)};
        preview.Children.Add(GroupUsage(current,!expanded));
        var button=ActionButton("FREE_DETAILS",()=>ShowSharedUsage(rows[0].SourceId));
        button.Name="FreeUsageDetails";button.Content=L.Text("FREE_DETAILS")+" ("+groups.Count+")";
        button.HorizontalAlignment=HorizontalAlignment.Stretch;button.MinHeight=28;
        button.BorderBrush=Tone("Outline");button.BorderThickness=new(1);
        button.FontSize=12;button.Padding=new(7,3);button.Margin=new(0);
        preview.Children.Add(button);body.Children.Add(preview);
    }

    void ShowSharedUsage(string source)
    {
        var panel=Page();
        foreach(var group in SharedGroups(data.Profiles.Where(p=>p.SourceId==source)))
            panel.Children.Add(Card(GroupUsage(group,false)));
        Navigate("FREE_DETAILS",panel);
    }
}
