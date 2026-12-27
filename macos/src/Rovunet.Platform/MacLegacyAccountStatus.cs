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
                // On an unavailable SQLite ledger the panel sends explicit
                // JSON null for the reading. Validate all other fields using
                // the strict v1 shape, preserving both nulls in the result.
                if(root["metering_status"]?.GetValue<string>()=="unavailable"&&
                    root.ContainsKey("limit_bytes")&&root.ContainsKey("used_bytes")&&root["used_bytes"]==null){
                    long? cap=root["limit_bytes"]?.GetValue<long>();
                    if(cap<=0)throw new SafeError("INVALID_STATUS");
                    root["metering_status"]="not_metered";root["limit_bytes"]=null;
                    var inactive=AccountStatus.Read(root.ToJsonString());
                    if(inactive.State=="limit_reached")throw new SafeError("INVALID_STATUS");
                    return new(){ServerId=inactive.ServerId,AccountId=inactive.AccountId,PeriodId=inactive.PeriodId,
                        State=inactive.State,ExpiresAt=inactive.ExpiresAt,ExpiryKnown=inactive.ExpiryKnown,
                        LimitBytes=cap,UsedBytes=null,Metering="unavailable",SampledAt=inactive.SampledAt,
                        GeneratedAt=inactive.GeneratedAt,Revision=inactive.Revision};
                }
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
