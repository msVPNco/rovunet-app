using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Rovunet.Core;
using Rovunet.Desktop;
using Rovunet.Platform;

static class OpenReview
{
    const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
    static object? Invoke(MainWindow window,string name,params object[] args)=>
        typeof(MainWindow).GetMethod(name,Flags)!.Invoke(window,args);
    static void Set(MainWindow window,string name,object value)=>
        typeof(MainWindow).GetField(name,Flags)!.SetValue(window,value);
    static AppState State(MainWindow window)=>(AppState)typeof(MainWindow).GetField("data",Flags)!.GetValue(window)!;
    static void Wait(MainWindow window,Task task){
        for(int i=0;i<1000&&!task.IsCompleted;i++){Dispatcher.UIThread.RunJobs();Thread.Sleep(3);}
        if(!task.IsCompleted)throw new TimeoutException("fixture");
        task.GetAwaiter().GetResult();
        Dispatcher.UIThread.RunJobs();window.UpdateLayout();
    }
    static void Close(MainWindow window){Set(window,"exiting",true);window.Close();}
    static string Link(int n,string label,string server="test.invalid")=>
        $"vless://00000000-0000-4000-8000-000000000001@{server}:{400+n}?type=ws&security=tls#"+Uri.EscapeDataString(label);
    static Profile Row(int n,string label,string server="test.invalid"){
        var p=MacProtocols.Single(Link(n,label,server));p.ItemId="key-"+n;return p;
    }
    public static void Run(string root,Action<bool,string> check,Action<Window,string> capture)
    {
        string previous=EnginePaths.Root;EnginePaths.Root=root;
        try{
            CountriesAndBalance(check,capture);
            Opening(check);
            PublicRefresh(check);
            RotationAndChains(check);
            ProtectedAndUnavailable(check);
            SignedRetirement(check);
            DonationSampling(check);
        }finally{EnginePaths.Root=previous;}
    }
    static void DonationSampling(Action<bool,string> check){
        if(OperatingSystem.IsMacOS()){
            foreach(var language in L.Codes)check(MacCountryNames.Display("US",language).Length>1,"mac-country-localized-"+language);
            check(MacCountryNames.Display("DE","es")=="Alemania"&&MacCountryNames.Display("US","fr").Contains("États"),"native-country-names-es-fr");
        }
        var rows=Enumerable.Range(1,7).Select(i=>Row(i,"Fixture "+i)).ToList();
        string Group(Profile p)=>p==rows[^1]?"single":"many";
        var rng=new Random(42);int single=0;bool fair=true;
        for(int i=0;i<2000;i++){
            var choice=AutomaticPathPolicy.DonationOrder(rows,Group,_=>0,rng);
            if(choice[0]==rows[^1])single++;
            fair&=choice.Take(2).DistinctBy(Group).Count()==2&&choice.Distinct().Count()==7;
        }
        check(fair&&single is >=900 and <=1100,"one-and-six-path-donors-get-equal-first-chances");
        check(AutomaticPathPolicy.DonationOrder(rows,Group,p=>p==rows[2]?0:1,rng)[0]==rows[2],"https-healthy-before-unproven");
        var now=DateTimeOffset.UtcNow;
        var state=new AppState();
        state.ObserveDonation(new("a","d",null,49L<<30,now,now.AddDays(-40)));
        state=state.Copy();
        bool rejected=false;
        try{state.ObserveDonation(new("b","d",null,0,now.AddMinutes(2),now.AddDays(-40)));}catch(SafeError){rejected=true;}
        check(rejected&&state.DonationReadings["d"].Used==49L<<30,"item-rotation-cannot-reset-consumption");
        state.ObserveDonation(new("c","d",null,0,now.AddMinutes(2),now.AddMinutes(1)));
        check(state.DonationReadings["d"].Used==0,"signed-new-creation-accepts-real-zero");
        foreach(var (label,expected) in new[]{("🇺🇸 [US] Alpha","US"),("[US] Beta","US"),("آمریکا | Gamma","US"),
            ("United States Delta","US"),("🇩🇪 Berlin","DE"),("Unknown","")})
            check(CountryHint.From(label)==expected,"country-model-"+label);
    }

    static void RotationAndChains(Action<bool,string> check){
        var uri=new Uri("https://panel.invalid/sub/"+new string('a',32)+".json");
        var alias=new Uri("https://panel.invalid/sub/"+new string('f',32)+".windows.json");
        var now=DateTimeOffset.UtcNow;
        string Status(int revision,long used)=>JsonSerializer.Serialize(new{version=1,server_id=new string('b',32),
            account_id=new string('d',32),period_id=new string('e',32),revision,account_status="active",expires_at=(string?)null,
            limit_bytes=90,used_bytes=used,metering_status="complete",sampled_at=now,generated_at=now});
        var initial=SubscriptionMerge.Apply(new(),uri,[Row(1,"A")],"example",null);
        initial.Subscriptions.Single().StatusBody=Status(2,15);
        var active=initial.Profiles.Single();
        initial.SelectedId=active.Id;
        var ssh=Importer.Single(ManualProfiles.Native("ssh","Second","test.invalid",22,"fixture","fixture-password"));
        var chain=ChainProfiles.Parse(ChainProfiles.Create("Local chain",[active,ssh]));
        initial.Profiles.Add(chain);
        var w=new MainWindow(initial,true);w.Show();
        try{
            string feed=JsonSerializer.Serialize(new{version=1,items=new[]{new{id="key-1",link=active.Raw}}});
            var plan=Invoke(w,"PrepareSubscription",alias,MacPanelStatus.ReadFeed(alias,feed),"example",null!,"",
                new SubscriptionClient.Payload(Status(3,19),now,""),new SubscriptionClient.Payload(feed,now,""))!;
            var next=(AppState)plan.GetType().GetProperty("Next")!.GetValue(plan)!;
            check(next.Subscriptions.Single() is {} one&&one.Url==alias.AbsoluteUri&&one.Id==active.SourceId&&
                next.SelectedId==active.Id&&MacLegacyAccountStatus.Read(one.StatusBody).UsedBytes==19,"legacy-rotation-keeps-account-and-usage");
            var retired=SubscriptionMerge.Apply(next,alias,[],"example",null,confirmedEmpty:true).Copy();
            check(retired.Profiles.Single().Raw==chain.Raw&&retired.RetiredLayer(chain)&&retired.RetiredEdits[active.Id].Referenced,
                "dependent-chain-preserved-but-blocked-after-restart");
        }finally{Close(w);}
    }

    static void ProtectedAndUnavailable(Action<bool,string> check){
        foreach(var version in new[]{1,2})foreach(bool windows in new[]{false,true}){
            var uri=new Uri("https://panel.invalid/"+(version==2?"v2/":"")+"sub/"+new string('a',32)+(windows?".windows":"")+".json");
            var s=SubscriptionMerge.Apply(new AppState{Language="en",TunKillSwitch=true},uri,[Row(1,"[US] A"),Row(2,"[US] B")],"source",null);
            var active=s.Profiles[0];var pin=s.Profiles[1];string id=active.SourceId;
            s.Pinned.Add(pin.Id);s.OverrideSources[active.Id]=active.Raw;s.OverrideNames[active.Id]=active.Name;
            s.SelectedId=active.Id;s.CollectionCountryFilters["sub:"+id]="DE";
            var start=DateTimeOffset.UtcNow.AddMinutes(-1);
            string Status(int revision,string state,DateTimeOffset date,char account='b') {
                string server_id=new('c',32),account_id=new(account,32),period_id=new('e',32);
                if(version==1)return JsonSerializer.Serialize(new{version,server_id,account_id,period_id,revision,account_status=state,
                    expires_at=(string?)null,limit_bytes=100,used_bytes=state=="limit_reached"?100:3,metering_status="complete",sampled_at=date,generated_at=date});
                return JsonSerializer.Serialize(new{version,server_id,account_id,period_id,revision,account_status=state,
                    expires_at=(string?)null,expiry_kind="none",limit_kind="finite",limit_bytes=100,confirmed_bytes=state=="limit_reached"?100:3,
                    pending_bytes=state=="limit_reached"?0:97,coverage="partial",measurement="accounted_lower_bound",sampled_at=date,generated_at=date});
            }
            s.Subscriptions.Single().StatusBody=Status(1,"active",start);
            var now=start.AddMinutes(1);
            string? reply=null;
            Task<SubscriptionClient.Payload> Fetch(Uri u,int port,CancellationToken cancel){
                if(u==MacPanelStatus.StatusUri(uri)&&reply!=null)return Task.FromResult(new SubscriptionClient.Payload(reply,now,""));
                throw new SafeError("STATUS_NOT_FOUND");
            }
            var root=Directory.CreateTempSubdirectory();var vault=new UiTestVault();
            var store=new PrivateStore(root.FullName,vault);store.Load<AppState>();store.Save(s);
            var w=new MainWindow(s,true,subscriptionDownload:Fetch);Set(w,"store",store);w.Show();
            try{
                Set(w,"state",new AgentReply{State="connected"});Set(w,"activeId",active.Id);
                void Update()=>Wait(w,(Task)Invoke(w,"UpdateSubscription",id)!);
                foreach(var test in new string?[]{null,Status(2,"active",now),Status(2,"limit_reached",now.AddHours(-1)),Status(2,"expired",now,'f')}){
                    reply=test;Update();
                    check(State(w).Profiles.Count==2&&State(w).SelectedId==active.Id,"not-found-needs-fresh-matching-terminal-"+version+"-"+windows);
                }
                reply=Status(2,"limit_reached",now);Update();
                var disk=new PrivateStore(root.FullName,vault).Load<AppState>();
                check(disk.Profiles.Count==0&&disk.Subscriptions.Single().Id==id&&disk.SelectedId==""&&disk.TunKillSwitch&&
                    ((AgentReply)typeof(MainWindow).GetField("state",Flags)!.GetValue(w)!).State=="disconnected","active-removed-restart-"+version+"-"+windows);
                check(disk.RetiredEdits[pin.Id].Pinned&&disk.RetiredEdits[active.Id].Original==active.Raw&&disk.Refreshes[id].Reason=="LAB_QUOTA",
                    "encrypted-retirement-review-"+version+"-"+windows);
            }finally{Close(w);root.Delete(true);}
        }
    }

    static void SignedRetirement(Action<bool,string> check){
        // This is the actual in-app Free refresh with an isolated ephemeral signer.
        var catalog=typeof(PublicFeed).Assembly.GetType("Rovunet.Desktop.RovunetFreeCatalog",true)!;
        var key=new Org.BouncyCastle.Crypto.Parameters.Ed25519PrivateKeyParameters(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32),0);
        const string url="https://raw.githubusercontent.com/msvpnco/test/fixture/catalog.json";
        var overrides=new Dictionary<string,string>{
            ["OverridePublicKey"]=Convert.ToBase64String(key.GeneratePublicKey().GetEncoded()),["OverrideAddress"]=url,
            ["OverrideAesKey"]=Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32)),["OverrideKeyId"]="fixture"};
        foreach(var (name,value) in overrides)catalog.GetField(name,BindingFlags.NonPublic|BindingFlags.Static)!.SetValue(null,value);
        try{
            var now=DateTimeOffset.UtcNow;
            var state=SubscriptionMerge.Apply(new AppState{Language="en"},new Uri(url),[Row(1,"[FI] First"),Row(2,"[US] Second")],"Rovunet Free",null);
            string source=state.Subscriptions.Single().Id;
            state.FreeCatalogGeneratedAt=now.AddMinutes(-2);state.FreeCatalogDigest=new string('a',64);
            state.Expanded["sub:"+source]=true;
            foreach(var p in state.Profiles)state.DonationPaths[p.Id]=new(p.ItemId,"shared",null,49L<<30,now.AddMinutes(-3));
            state.SelectedId=state.Profiles[0].Id;
            state.Profiles.Add(Row(3,"Manual"));
            var root=Directory.CreateTempSubdirectory();var vault=new UiTestVault();
            var store=new PrivateStore(root.FullName,vault);store.Load<AppState>();store.Save(state);
            string body=JsonSerializer.Serialize(new{version=2,generated_at=now,entries=Array.Empty<object>()})+"\n";
            var bytes=System.Text.Encoding.UTF8.GetBytes(body);
            var signer=new Org.BouncyCastle.Crypto.Signers.Ed25519Signer();
            signer.Init(true,key);signer.BlockUpdate(bytes,0,bytes.Length);
            var signature=Convert.ToBase64String(signer.GenerateSignature());
            bool alter=true;
            Task<SubscriptionClient.Payload> Fetch(Uri u,int port,CancellationToken cancel)=>Task.FromResult(
                new SubscriptionClient.Payload(u.AbsolutePath.EndsWith(".sig")?signature:alter?body+" \n":body,now,""));
            var w=new MainWindow(state,true,subscriptionDownload:Fetch);Set(w,"store",store);w.Show();
            try{
                var all=w.GetVisualDescendants().ToList();
                check(all.OfType<ProgressBar>().Single(x=>x.Name=="DonationUsedMeter").Value==98&&
                    all.OfType<OverflowMarquee>().Any(x=>x.Text.Contains("1 / 50 GiB")&&x.Text.Contains("49 GiB")),"two-paths-one-gib-left-with-one-meter");
                var group=State(w).DonationPaths;
                foreach(var id in group.Keys.ToArray())group[id]=group[id] with{Used=0};
                Invoke(w,"BuildCards");w.UpdateLayout();
                check(w.GetVisualDescendants().OfType<ProgressBar>().Single(x=>x.Name=="DonationUsedMeter").Value==0&&
                    w.GetVisualDescendants().OfType<OverflowMarquee>().Any(x=>x.Text.Contains("50 / 50 GiB")&&x.Text.Contains("0 GiB")),"real-zero-distinct-from-absent");
                foreach(var id in group.Keys.ToArray())group[id]=group[id] with{Used=null,Sample=null};
                Invoke(w,"BuildCards");w.UpdateLayout();
                check(!w.GetVisualDescendants().OfType<ProgressBar>().Any(x=>x.Name=="DonationUsedMeter")&&
                    w.GetVisualDescendants().OfType<TextBlock>().Any(x=>x.Text?.Contains(L.Text("FREE_UNKNOWN"))==true),"no-meter-no-balance-without-sample");
                foreach(var id in group.Keys.ToArray())group[id]=group[id] with{Used=49L<<30,Sample=now.AddMinutes(-3)};
                var original=File.ReadAllBytes(Path.Combine(root.FullName,"profiles.enc"));
                void Update()=>Wait(w,(Task)Invoke(w,"UpdateSubscription",source)!);
                Update();check(State(w).DonationPaths.Count==2&&original.AsSpan().SequenceEqual(File.ReadAllBytes(Path.Combine(root.FullName,"profiles.enc"))),"forged-empty-cannot-remove");
                alter=false;Update();
                var disk=new PrivateStore(root.FullName,vault).Load<AppState>();
                check(disk.Profiles.Single().SourceId==""&&disk.Subscriptions.Single().Id==source&&disk.DonationPaths.Count==0&&
                    disk.Refreshes[source] is {Removed:2,Reason:"LAB_MISSING"},"newer-signed-empty-removes-without-inventing-reason");
            }finally{Close(w);root.Delete(true);}
        }finally{foreach(string name in overrides.Keys)catalog.GetField(name,BindingFlags.NonPublic|BindingFlags.Static)!.SetValue(null,null);}
    }

    static void CountriesAndBalance(Action<bool,string> check,Action<Window,string> capture){
        var state=new AppState{Language="en",Theme="dark",WindowWidth=470,WindowHeight=840,SystemProxy=false,SystemTun=false};
        var a=new Uri("https://alpha.invalid/sample");
        state=SubscriptionMerge.Apply(state,a,[Row(1,"VLESS WS TLS","8.8.8.8"),Row(2,"[PL] VLESS TLS Vision","1.1.1.1"),
            Row(3,"[FI] VLESS WS TLS"),Row(4,"Anonymous","[2001:4860:4860::8888]"),Row(5,"Mahsa")],"Rovunet Free",null);
        var source=state.Subscriptions.Single().Id;
        string key="sub:"+source;
        state.Expanded[key]=true;
        state.Profiles[0].CountryCode="WS"; // old ambiguous import
        state.SelectedId=state.Profiles[1].Id;
        var now=DateTimeOffset.UtcNow;
        foreach(var p in state.Profiles.Take(2))state.DonationPaths[p.Id]=new(p.ItemId,"shared",null,5L<<30,now);
        var unknown=state.Profiles[2];
        state.DonationPaths[unknown.Id]=new(unknown.ItemId,"different",null,null,null);
        var w=new MainWindow(state,true);w.Show();
        try{
            string Code(Profile p)=>(string)Invoke(w,"CountryOf",p)!;
            var rows=State(w).Profiles;var server=rows[0];var label=rows[1];var v6=rows[3];var domain=rows[4];
            var snapshot=JsonSerializer.Serialize(rows);
            check(Code(server)==""&&Code(domain)=="","unknown-before-offline-table");
            foreach(var family in new[]{AddressFamily.InterNetwork,AddressFamily.InterNetworkV6})
                Wait(w,(Task)Invoke(w,"LoadCountries",family)!);
            check(Code(server)=="US"&&Code(v6)=="US","v4-v6-address-labels-and-old-ws");
            check(Code(label)=="PL"&&Code(rows[2])=="FI","declared-label-survives-cdn");
            var texts=w.GetVisualDescendants().OfType<OverflowMarquee>().Select(t=>t.Text).ToList();
            check(texts.Contains("[PL] VLESS TLS Vision")&&texts.Contains("[FI] VLESS WS TLS")&&texts.Contains("VLESS WS TLS")&&!texts.Any(t=>t.StartsWith("[]")),"visible-brackets-and-transport");
            var balances=w.GetVisualDescendants().OfType<TextBlock>().Where(b=>b.Name=="SharedBalance").Select(b=>b.Text??"").ToList();
            check(balances.Count==3&&balances.Count(s=>s.Contains("45 / 50 GiB")&&s.Contains("Shared balance"))==2,"shared-donation-per-row");
            check(balances.Any(s=>s.Contains(L.Text("MAC_SHARED_LIMIT"))&&s.Contains("50 GiB")&&!s.Contains(L.Text("LAB_DONATION"))),"no-usage-sample-is-unknown");
            check(w.GetVisualDescendants().OfType<Border>().Where(b=>b.Name=="PathCard").All(c=>c.Bounds.Height<=65),"compact-with-usage");
            Invoke(w,"RememberCountryPeer",domain,IPAddress.Parse("1.1.1.1"));
            check(Code(domain)=="AU","existing-tcp-peer-infers-domain");
            Invoke(w,"BuildCards");capture(w,"offline-en");
            State(w).CollectionCountryFilters[key]="US";
            var members=(List<Profile>)Invoke(w,"CollectionProbeMembers",key,rows)!;
            check(members.Count==2&&members.All(p=>Code(p)=="US"),"filter-and-test-use-same-country");
            State(w).CollectionCountryFilters.Remove(key);
            Invoke(w,"ResetPathEvidence");
            check(Code(domain)==""&&Code(server)=="US","network-change-forgets-domain-only");
            Invoke(w,"RememberCountryPeer",domain,IPAddress.Loopback);
            check(Code(domain)==""&&snapshot==JsonSerializer.Serialize(rows),"no-private-guess-no-profile-write");
            server.Raw=Link(1,"VLESS WS TLS","1.1.1.1");
            check(Code(server)=="AU","edited-host-invalidates-cache");
            server.Raw=Link(1,"VLESS WS TLS","8.8.8.8");
            L.Language="fa";State(w).Language="fa";w.Width=420;Invoke(w,"Build");capture(w,"offline-fa");
            var current=State(w);
            current.Refreshes[source]=new(now,null,"fixture",0,0,0,"");
            current.DonationPaths[server.Id]=current.DonationPaths[server.Id] with{Used=50L<<30};
            Wait(w,(Task)Invoke(w,"RetireDonations")!);
            check(State(w).Profiles.Count==3&&State(w).DonationPaths.Count==1&&State(w).DonationPaths.ContainsKey(unknown.Id)
                 &&State(w).Refreshes[source] is {Removed:2,Reason:"LAB_QUOTA"},"retire-whole-exhausted-group-only-without-server-clock");
            check(State(w).Profiles.All(p=>p.Id!=label.Id&&p.Id!=server.Id)&&State(w).SelectedId=="","retired-selection-not-reused");
        }finally{Close(w);}
    }

    static void PublicRefresh(Action<bool,string> check){
        var uri=new Uri(PublicFeed.Presets.Single(s=>s.Key=="anonymous").Url);
        string raw=Link(2,"new");
        string mixed=raw+"\n"+raw+"\nunknown://bad\n"+Link(3,"unsafe").Replace("#unsafe","&allowInsecure=true#unsafe");
        var seed=SubscriptionMerge.Apply(new(){Language="en"},uri,[Row(1,"old")],"Anonymous",null);
        var before=seed.Profiles[0].Id;seed.SelectedId=before;string source=seed.Subscriptions.Single().Id;
        var now=DateTimeOffset.UtcNow;
        var w=new MainWindow(seed,true,subscriptionDownload:(_,_,_)=>Task.FromResult(new SubscriptionClient.Payload(mixed,now,"")));
        w.Show();
        try{
            for(int i=0;i<2;i++){
                Invoke(w,"QueueOpenRefresh",now);Wait(w,(Task)Invoke(w,"RunDueRefresh",now)!);
                check(State(w).Profiles.Count==2&&State(w).SelectedId==before&&State(w).Profiles.Last().Raw==raw&&
                      State(w).Refreshes[source].Reason=="LAB_PARTIAL"&&State(w).Refreshes[source].Added==1-i,
                      "mixed-list-only-adds-verified-new-links-once-"+i);
                now=now.AddMinutes(3);
            }
            check(w.OwnedWindows.Count==0&&State(w).TlsExceptions.Count==0,"no-silent-tls-acceptance-or-popup");
        }finally{Close(w);}
    }

    static void Opening(Action<bool,string> check){
        var seed=new AppState{Language="en",SystemTun=false,SystemProxy=false};
        var a=new Uri("https://a.invalid/feed");var b=new Uri("https://b.invalid/feed");
        seed=SubscriptionMerge.Apply(seed,a,Enumerable.Range(1,32).Select(n=>Row(n,"[US] "+n)).ToList(),"USA",null);
        seed=SubscriptionMerge.Apply(seed,b,[Row(1,"Other")],"Other",null);
        var manual=Row(70,"Manual");seed.Profiles.Add(manual);
        string source=seed.Subscriptions[0].Id,other=seed.Subscriptions[1].Id,key="sub:"+source;
        seed.SkipRefreshOnOpen.Add(other);seed.SelectedId=seed.Profiles[0].Id;
        seed.CollectionCountryFilters[key]="DE";seed.Pinned.Add(seed.SelectedId);
        seed.OverrideNames[seed.SelectedId]=seed.Profiles[0].Name;
        seed.OverrideSources[seed.SelectedId]=seed.Profiles[0].Raw;
        seed.Profiles[0]=MacProfileEditing.Replace(seed.Profiles[0],Link(1,"Local name"));
        var root=Directory.CreateTempSubdirectory();
        var vault=new UiTestVault();var file=new PrivateStore(root.FullName,vault);file.Load<AppState>();file.Save(seed);
        var now=DateTimeOffset.UtcNow;var date=now;bool offline=true;int calls=0;
        var delayed=new TaskCompletionSource<SubscriptionClient.Payload>();bool pause=false;
        string Body(int count)=>JsonSerializer.Serialize(new{version=1,items=Enumerable.Range(1,count).Select(i=>new{id="key-"+i,link=Link(i,"[US] "+i)})});
        var body=Body(30);
        Task<SubscriptionClient.Payload> Fetch(Uri address,int port,CancellationToken cancel){
            if(address!=a||port!=0)throw new Exception("unexpected source");
            calls++;
            if(pause)return delayed.Task;
            if(offline)throw new SafeError("FETCH_TIMEOUT");
            return Task.FromResult(new SubscriptionClient.Payload(body,date,""));
        }
        var w=new MainWindow(seed,true,subscriptionDownload:Fetch);Set(w,"store",file);w.Show();
        try{
            void Open()=>Invoke(w,"QueueOpenRefresh",now);
            void Tick()=>Wait(w,(Task)Invoke(w,"RunDueRefresh",now)!);
            AppState Disk()=>new PrivateStore(root.FullName,vault).Load<AppState>();
            Open();Open();
            Set(w,"state",new AgentReply{State="connected",TunActive=true});Tick();check(calls==0,"startup-defers-active-connection");
            Set(w,"state",new AgentReply());Tick();Tick();
            check(calls==1&&Disk().Profiles.Count==34,"offline-no-delete-or-tight-loop");
            offline=false;Invoke(w,"ResumeOpenRefresh",now);Tick();
            var updated=Disk();
            check(calls==2&&updated.Profiles.Count(p=>p.SourceId==source)==30&&updated.Refreshes[source].Removed==2,"automatic-32-to-30-after-network-return");
            check(updated.Subscriptions.First().Id==source&&updated.Profiles.First().Id==seed.SelectedId,"open-preserves-card-and-member-order");
            check(updated.SelectedId==seed.SelectedId&&updated.Pinned.Contains(seed.SelectedId)&&
                updated.Profiles.Single(p=>p.Id==seed.SelectedId).Name=="Local name"&&updated.CollectionCountryFilters[key]=="DE","local-edit-choice-pin-filter-preserved");
            check(updated.Profiles.Count==32&&updated.Profiles.Any(p=>p.Id==manual.Id)&&updated.Profiles.Count(p=>p.SourceId==other)==1,"manual-and-opted-out-source-retained");
            Open();Tick();check(calls==2&&w.OwnedWindows.Count==0,"coalesced-open-no-dialog");
            now=now.AddMinutes(3);date=now;body="not a feed";Open();Tick();
            check(calls==3&&Disk().Profiles.Count==32,"corrupt-update-does-not-delete");
            now=now.AddMinutes(8);pause=true;Open();
            var running=(Task)Invoke(w,"RunDueRefresh",now)!;
            check(!running.IsCompleted&&!(bool)typeof(MainWindow).GetField("busy",Flags)!.GetValue(w)!,"background-download-does-not-block-user");
            Set(w,"state",new AgentReply{State="connected"});delayed.SetResult(new(Body(1),now,""));Wait(w,running);
            check(calls==4&&Disk().Profiles.Count==32&&w.OwnedWindows.Count==0,"late-response-after-connection-cannot-change-paths");
            Set(w,"state",new AgentReply());Invoke(w,"ShowManagement");Dispatcher.UIThread.RunJobs();
            var choices=w.GetVisualDescendants().OfType<CheckBox>().Where(c=>c.Name=="RefreshOnOpen").ToList();
            var buttons=w.GetVisualDescendants().OfType<Button>().ToList();
            check(buttons.Count(b=>b.Name=="EditSubscription")==2&&buttons.Count(b=>b.Name=="DeleteSubscription")==2,"manage-edit-and-delete-per-source");
            check(choices.Count==2&&choices.Count(c=>c.IsChecked==true)==1,"on-open-option-per-source");
        }finally{Close(w);root.Delete(true);}
    }
}
