using System.Text;
using System.Text.Json;
using Rovunet.Core;
namespace Rovunet.Platform;

public static class ProfileSharing
{
    public static bool Allowed(IEnumerable<Profile> profiles)=>profiles.All(p=>!ProfileEditing.IsNative(p.Raw)||Importer.Fields(p.Raw)[34]=="1");
    public static void Require(IEnumerable<Profile> profiles){if(!Allowed(profiles))throw new SafeError("SHARING_DISABLED");}
    public static string Document(IReadOnlyList<Profile> profiles,bool qr=false){
        if(profiles.Count==0)throw new SafeError("NO_SUPPORTED_IMPORT");Require(profiles);
        string text=qr&&profiles.Count==1?profiles[0].Raw:JsonSerializer.Serialize(new{version=1,items=profiles.Select(p=>new{id=p.ItemId.Length>0?p.ItemId:p.Id,link=p.Raw})});
        if(qr&&Encoding.UTF8.GetByteCount(text)>1800)throw new SafeError("QR_USE_FILE");return text;
    }
}
