using Rovunet.Core;

namespace Rovunet.Platform;

public static class MacPanelStatus
{
    public static bool IsV2Feed(Uri source)=>source.Query.Length==0&&source.Fragment.Length==0&&
        System.Text.RegularExpressions.Regex.IsMatch(source.AbsolutePath,"\\A/v2/sub/[0-9a-f]{32}(?:\\.windows)?\\.json\\z")&&CanonicalPath(source);
    static bool CanonicalPath(Uri uri){
        string original=uri.OriginalString;int start=original.IndexOf("://",StringComparison.Ordinal)+3;
        int slash=original.IndexOf('/',start);if(slash<0)return false;
        string path=original[slash..].Split('?', '#')[0];return path==uri.AbsolutePath&&!path.Contains('%');
    }
    // Only map the two private feed aliases. Keep the exact HTTPS authority and query.
    public static Uri? StatusUri(Uri source)
    {
        _=SubscriptionUrls.Validate(source.AbsoluteUri);
        var path=source.AbsolutePath;
        if(path.StartsWith("/v2/sub/",StringComparison.Ordinal))return IsV2Feed(source)?new UriBuilder(source){Path=path[..^5]+".status.json"}.Uri:null;
        string prefix=path.StartsWith("/v2/sub/",StringComparison.Ordinal)?"/v2/sub/":"/sub/";
        if(!path.StartsWith(prefix,StringComparison.Ordinal)||!path.EndsWith(".json",StringComparison.Ordinal))return null;
        var token=path[prefix.Length..^5];
        if(token.EndsWith(".windows",StringComparison.Ordinal))token=token[..^8];
        if(token.Length==0||token.Any(c=>!char.IsAsciiLetterOrDigit(c)&&c is not '-' and not '_'))return null;
        return new UriBuilder(source){Path=path[..^5]+".status.json"}.Uri;
    }

    public static ImportReview ReadFeed(Uri source,string body)
    {
        if(source.AbsolutePath.StartsWith("/v2/sub/",StringComparison.Ordinal)){
            if(!IsV2Feed(source))throw new SafeError("INVALID_IMPORT");
            try{
                using var document=System.Text.Json.JsonDocument.Parse(body.TrimStart('\uFEFF'),new(){MaxDepth=16});
                if(document.RootElement.ValueKind!=System.Text.Json.JsonValueKind.Object||!document.RootElement.TryGetProperty("version",out _))
                    throw new SafeError("INVALID_IMPORT");
            }catch(System.Text.Json.JsonException){throw new SafeError("INVALID_IMPORT");}
        }
        return ImportReview.Read(body,reviewTlsRequests:true);
    }

    public static bool SameAuthority(Uri first,Uri second)=>second.IsAbsoluteUri&&second.Scheme=="https"&&
        second.UserInfo.Length==0&&first.Port==second.Port&&string.Equals(first.IdnHost,second.IdnHost,StringComparison.OrdinalIgnoreCase);

    public static StatusView Evaluate(AccountStatus status,StatusReceipt? receipt,string session,DateTimeOffset now,TimeSpan elapsed)
    {
        return new StatusSnapshot {
            Status=status,ReceivedAt=receipt?.Received??now,ServerDate=receipt?.ServerDate,
            Error=receipt==null||receipt.Session!=session?"STATUS_STALE":""
        }.Evaluate(now,elapsed);
    }
}
