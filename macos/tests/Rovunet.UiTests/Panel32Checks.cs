using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using Rovunet.Core;
using Rovunet.Desktop;
using Rovunet.Platform;

static class Panel32Checks
{
    public static void Run(Action<bool,string> check,string output)
    {
        string folder=Path.Combine(AppContext.BaseDirectory,"Fixtures","Panel32");
        var matrix=new List<object>();
        foreach(string file in new[]{"unlimited.json","time-only.json","volume-only.json","both.json"}){
            string body=File.ReadAllText(Path.Combine(folder,file));
            using var doc=JsonDocument.Parse(body);var items=doc.RootElement.GetProperty("items").EnumerateArray().ToArray();
            var review=MacPanelStatus.ReadFeed(new Uri("https://panel.fixture.invalid/sub/aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.json"),body);
            check(review.Total==items.Length,"panel32-product-import-accounts-for-all-"+file);
            var accepted=review.Profiles.Select(p=>p.ItemId).ToHashSet();
            foreach(var item in items){
                string id=item.GetProperty("id").GetString()!,link=item.GetProperty("link").GetString()!;
                var single=ImportReview.Read(JsonSerializer.Serialize(new{version=1,items=new[]{new{id,link}}}),reviewTlsRequests:true);
                var issue=single.Issues.SingleOrDefault();
                string result=single.Profiles.Count==1?"accepted":issue?.Code is "UNSUPPORTED_FORMAT" or "MAC_OPTION_NOT_READY" or "ENGINE_NOT_READY" or "CUSTOM_TRANSPORT_NOT_READY"?"unsupported":"rejected";
                matrix.Add(new{fixture=file,id,result,reason=issue?.Code??"",option=issue?.Option??""});
                check(single.Total==1&&accepted.Contains(id)==(single.Profiles.Count==1),"panel32-per-item-result-"+file+"-"+id);
                if(single.Profiles.Count==1)check(single.Profiles[0].Raw==link,"panel32-lossless-sharing-text-"+file+"-"+id);
            }
            check(review.Profiles.Select(p=>p.ItemId).SequenceEqual(items.Select(i=>i.GetProperty("id").GetString()!).Where(accepted.Contains)),"panel32-product-keeps-ID-order-"+file);
            if(review.Profiles.Count>0){
                var uri=new Uri("https://panel.fixture.invalid/sub/aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.json");
                var initial=SubscriptionMerge.Apply(new(),uri,review.Profiles,"Fixture",null);
                string source=initial.Subscriptions.Single().Id,id=initial.Profiles[0].Id;
                initial.SelectedId=id;initial.Pinned.Add(id);initial.OverrideSources[id]=initial.Profiles[0].Raw;initial.OverrideNames[id]=initial.Profiles[0].Name;
                initial.SlipCertificates[id]="retained-old-pin-marker";
                var alias=new Uri("https://panel.fixture.invalid/sub/aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.windows.json");
                // stableSource is supplied only after an authenticated identity witness;
                // this merge test does not infer identity from URL resemblance.
                var updated=SubscriptionMerge.Apply(initial,alias,review.Profiles,"Fixture",null,stableSource:source);
                var restart=JsonSerializer.Deserialize<AppState>(JsonSerializer.Serialize(updated))!;
                check(restart.Subscriptions.Count==1&&restart.Profiles.Select(p=>p.Id).SequenceEqual(initial.Profiles.Select(p=>p.Id))&&restart.SelectedId==id&&restart.Pinned.Contains(id)&&restart.OverrideSources.ContainsKey(id)&&restart.SlipCertificates[id]=="retained-old-pin-marker","panel32-merge-alias-restart-keeps-identities-choice-override-pin-"+file);
                string before=JsonSerializer.Serialize(initial);
                try{_=MacPanelStatus.ReadFeed(uri,"{\"version\":1,\"items\":[]}");}catch(SafeError){}
                check(JsonSerializer.Serialize(initial)==before,"panel32-bad-refresh-does-not-mutate-original-"+file);
            }
        }
        File.WriteAllText(Path.Combine(output,"panel32-item-results.json"),JsonSerializer.Serialize(matrix,new JsonSerializerOptions{WriteIndented=true}));
        using var fixtures=JsonDocument.Parse(File.ReadAllText(Path.Combine(folder,"status2-parser.json")));
        foreach(var row in fixtures.RootElement.GetProperty("cases").EnumerateArray()){
            bool accepted;try{_=PanelAccount2.Read(row.GetProperty("body").GetRawText());accepted=true;}catch(SafeError){accepted=false;}
            check(accepted==row.GetProperty("expected_parse").GetBoolean(),"panel32-independent-status-fixture-"+row.GetProperty("case").GetString());
        }
        var legacy=MacLegacyAccountStatus.Read(File.ReadAllText(Path.Combine(folder,"legacy-v1-unlimited.json")));
        check(legacy.UsedBytes==null&&legacy.LimitBytes==null&&legacy.Metering=="not_metered","panel32-legacy-unlimited-null-null-not-metered");
        var sample=fixtures.RootElement.GetProperty("cases")[0].GetProperty("body").GetRawText();
        var node=JsonNode.Parse(sample)!.AsObject();node["confirmed_bytes"]=9007199254740993L;node["pending_bytes"]=17;node["coverage"]="partial";node["measurement"]="accounted_lower_bound";
        var status=PanelAccount2.Read(node.ToJsonString());
        check(status.LimitKind=="unlimited"&&status.ConfirmedBytes==9007199254740993L&&status.PendingBytes==17,"panel32-unlimited-with-exact-consumption-and-pending");
        var bytes=typeof(MainWindow).GetMethod("Bytes",BindingFlags.NonPublic|BindingFlags.Static)!;
        foreach(var (amount,expected) in new[]{(0L,"0 B"),(1023L,"1023 B"),(1024L,"1.0 KiB"),(1048576L,"1.0 MiB"),(1073741824L,"1.0 GiB"),(26843545600L,"25.0 GiB"),(long.MaxValue,"8589934592.0 GiB")})
            check((string)bytes.Invoke(null,new object[]{amount})! ==expected,"panel32-binary-unit-"+amount);
        check(status.ConfirmedBytes==9007199254740993L,"panel32-display-does-not-round-stored-int64");
        var window=new MainWindow(new AppState{Language="en"},true);
        string text=(string)typeof(MainWindow).GetMethod("FormatPanelUsage2",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(window,new object[]{status,true,false})!;
        check(text.Contains("≥")&&text.Contains("GiB")&&!text.Contains("remaining",StringComparison.OrdinalIgnoreCase),"panel32-partial-display-lower-bound-not-exact-remaining");
        typeof(MainWindow).GetField("exiting",BindingFlags.NonPublic|BindingFlags.Instance)!.SetValue(window,true);window.Close();
    }
}
