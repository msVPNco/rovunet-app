using System.Globalization;
using Rovunet.Core;
namespace Rovunet.Desktop;
public sealed partial class MainWindow
{
    internal sealed record DonationView24(string title,string balance,string at,string expiry,double? percent,string country);
    internal static DonationView24 FreeView24(Profile p)
    {
        const long limit=50L<<30;
        string time=p.FreeDeadline is {} end?end.UtcDateTime.ToString("yyyy-MM-dd HH:mm 'UTC'",CultureInfo.InvariantCulture):L.Text("UNLIMITED_TIME");
        string title=string.Format(L.Text("FREE_SHARED_LIMIT"),50);
        static string Size(long bytes)=>bytes==0?"0 GiB":bytes<(1L<<20)?"<1 MiB":bytes<(1L<<30)
            ?(bytes>>20)+" MiB"
            :(decimal.Floor(bytes*100m/(1L<<30))/100m).ToString("0.##",CultureInfo.InvariantCulture)+" GiB";
        if(p.FreeQuotaGiB!=50 || p.FreeUsedBytes is not long used || used<0 || used>limit || p.FreeUsageAt is not {} stamp)
            return new(title,L.Text("FREE_BALANCE_UNKNOWN"),"",time,null,p.CountryCode);
        double value=(double)(decimal.Floor(used*1000m/limit)/10m);
        return new(title,string.Format(L.Text("FREE_USED_REMAINING"),Size(used), Size(limit-used))+" · "+
            value.ToString("0.#",CultureInfo.InvariantCulture)+"%",
            L.Text("FREE_USAGE_TIME")+" "+stamp.UtcDateTime.ToString("yyyy-MM-dd HH:mm 'UTC'",CultureInfo.InvariantCulture),
            time,value,p.CountryCode);
    }
    static IEnumerable<DonationView24> FreeViews24(IEnumerable<Profile> members)
    {
        var groups=members.Where(p=>p.FreeDonation.Length>0).GroupBy(p=>p.FreeDonation,StringComparer.Ordinal)
            .OrderBy(g=>g.Key,StringComparer.Ordinal).ToList();
        int i=0;
        foreach(var group in groups){
            var view=FreeView24(group.First());
            yield return view with{title=(groups.Count>1?"#"+(++i)+" · ":"")+view.title,
                country=group.All(p=>p.CountryCode==view.country)?view.country:""};
        }
    }
}
