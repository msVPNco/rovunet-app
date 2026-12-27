namespace Rovunet.Core;

public static class HttpsProbeBody
{
    public static bool ExpectedNoContent(Uri uri,System.Net.HttpStatusCode status) =>
        status==System.Net.HttpStatusCode.NoContent && uri.Scheme==Uri.UriSchemeHttps &&
        uri.AbsolutePath is "/generate_204" or "/gen_204";

    public static async Task<bool> Check(HttpContent content, CancellationToken cancellation)
    {
        // Validate short declared bodies fully and bound traffic on larger probes.
        if(content.Headers.ContentLength==0)return false;
        int target = (int)Math.Min(content.Headers.ContentLength ?? 4096, 4096);
        using var stream = await content.ReadAsStreamAsync(cancellation);
        var buffer = new byte[target];
        try
        {
            if(content.Headers.ContentLength==null){
                // Read until a complete short chunked response or a bounded sample.
                int offset=0;
                while(offset<target){
                    int n=await stream.ReadAsync(buffer.AsMemory(offset),cancellation);
                    if(n==0)return offset>0;
                    offset+=n;
                }
            }else await stream.ReadExactlyAsync(buffer, cancellation);
            return true;
        }
        catch (IOException) { return false; }
    }
}
