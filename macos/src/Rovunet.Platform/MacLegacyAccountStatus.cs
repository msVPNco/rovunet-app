using System.Text.Json.Nodes;
using Rovunet.Core;

namespace Rovunet.Platform;

// Some legacy status1 producers report a measured lower bound while the limit
// is not known. Preserve that null; it is neither zero nor verified unlimited.
// Keep the shared Windows parser unchanged and all other status1 checks strict.
public static class MacLegacyAccountStatus
{
    public static AccountStatus Read(string body)
    {
        try { return AccountStatus.Read(body); }
        catch(SafeError error) when(error.Code=="INVALID_STATUS")
        {
            try {
                if(body.Length>65536)throw new SafeError("INVALID_STATUS");
                var root=JsonNode.Parse(body,documentOptions:new(){MaxDepth=4})?.AsObject()??throw new SafeError("INVALID_STATUS");
                if(!root.ContainsKey("limit_bytes")||root["limit_bytes"]!=null||root["metering_status"]?.GetValue<string>()!="partial"||root["used_bytes"]==null)
                    throw new SafeError("INVALID_STATUS");
                // Validate an otherwise identical document with the existing
                // strict parser. The surrogate cap never leaves this method.
                root["limit_bytes"]=1;
                var valid=AccountStatus.Read(root.ToJsonString());
                return new(){ServerId=valid.ServerId,AccountId=valid.AccountId,PeriodId=valid.PeriodId,
                    State=valid.State,ExpiresAt=valid.ExpiresAt,ExpiryKnown=valid.ExpiryKnown,
                    LimitBytes=null,UsedBytes=valid.UsedBytes,Metering=valid.Metering,
                    SampledAt=valid.SampledAt,GeneratedAt=valid.GeneratedAt,Revision=valid.Revision};
            } catch { throw new SafeError("INVALID_STATUS"); }
        }
    }
}
