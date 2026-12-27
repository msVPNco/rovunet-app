using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Rovunet.Core;
using Rovunet.Desktop;
using Rovunet.Platform;

if(!OperatingSystem.IsMacOS()||args.Length is <1 or >2)return 2;
NativeCheck.DisconnectCase=args.Contains("--disconnect");NativeCheck.Large=args.Length==2&&args[1]=="--burst500";NativeCheck.Stress=args.Length==2&&args[1]=="--stress";NativeCheck.ShutdownCase=args.Length==2&&args[1]=="--quit";NativeCheck.Burst=NativeCheck.Large||NativeCheck.Stress||args.Length==2&&args[1]=="--burst";NativeCheck.Output=Path.GetFullPath(args[0]);Directory.CreateDirectory(NativeCheck.Output);
return AppBuilder.Configure<NativeCheck>().UsePlatformDetect()
    .With(new AvaloniaNativePlatformOptions{RenderingMode=[AvaloniaNativeRenderingMode.OpenGl,AvaloniaNativeRenderingMode.Software]})
    .StartWithClassicDesktopLifetime(args);

sealed class NativeCheck:Application
{
    public static bool DisconnectCase,Burst,ShutdownCase,Stress,Large;
    public static string Output="";
    static readonly BindingFlags Fields=BindingFlags.Instance|BindingFlags.NonPublic;
    public override void Initialize(){
        Styles.Add(new FluentTheme());
        Styles.Add(new Style(s=>s.OfType<TemplatedControl>()){Setters={new Setter(TemplatedControl.FontFamilyProperty,FontFamily.Default)}});
    }
    public override void OnFrameworkInitializationCompleted(){
        if(ApplicationLifetime is IClassicDesktopStyleApplicationLifetime life){
            var seed=new AppState{Language="fa",Theme="dark",Expanded=new(){{"ui-fixture",true}},CloseToTray=false,WindowWidth=560,WindowHeight=680};
            for(int i=0;i<(Large?500:Burst?120:24);i++){
                var p=Importer.Single("vless://00000000-0000-4000-8000-000000000001@fixture.invalid:443?security=tls#"+Uri.EscapeDataString("کانفیگ آزمایشی با عنوان طولانی برای اندازه‌گیری حرکت نوشته‌ها در پنجرهٔ مک "+i));
                if(Burst){p.CountryCode=(i%5) switch {0=>"US",1=>"DE",2=>"FR",3=>"CA",_=>""};p.Name="مسیر آزمایشی "+(i+1);p.ItemId=i.ToString();}
                p.CollectionId="ui-fixture";p.CollectionName="آزمایش رابط";seed.Profiles.Add(p);
            }
            seed.SelectedId=seed.Profiles[0].Id;
            var window=new MainWindow(seed,true,testProbe:Burst?Sample:null){Title="Rovunet · آزمون رابط"};
            bool initialized=false;life.MainWindow=window;window.Opened+=async(_,_)=>{if(initialized)return;initialized=true;
                try{if(ShutdownCase){ShutdownCase=false;
                    await Task.Delay(150);
                    var close=typeof(Window).GetMethod("OnClosing",Fields)!;
                    seed.CloseToTray=true;
                    var tray=new TrayIcon();
                    typeof(MainWindow).GetField("tray",Fields)!.SetValue(window,tray);
                    bool Cancelled(WindowCloseReason reason){
                        var e=(WindowClosingEventArgs)Activator.CreateInstance(typeof(WindowClosingEventArgs),
                            BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public,null,[reason,false],null)!;
                        close.Invoke(window,[e]);return e.Cancel;
                    }
                    bool hide=Cancelled(WindowCloseReason.WindowClosing)&&!window.IsVisible;
                    window.Show();await Task.Delay(150);
                    bool blocked=Cancelled(WindowCloseReason.OSShutdown);
                    Console.WriteLine(JsonSerializer.Serialize(new{redButtonHides=hide,shutdownBlocked=blocked}));
                    if(blocked||!hide)throw new Exception("shutdown behavior");
                    if(!life.TryShutdown())throw new Exception("application quit cancelled");
                    return;
                }
                if(DisconnectCase)await TestDisconnect(window,seed);else if(Burst)await RunBurst(window,seed);else await Run(window,seed);life.Shutdown(0);}catch(Exception e){typeof(MainWindow).GetField("exiting",Fields)!.SetValue(window,true);Console.Error.WriteLine(e.GetBaseException().GetType().Name+": "+e.GetBaseException().Message);life.Shutdown(1);}
            };
        }
        base.OnFrameworkInitializationCompleted();
    }
    static async Task TestDisconnect(MainWindow w,AppState seed){
        var type=typeof(MainWindow);
        object? Call(string name,params object?[] args)=>type.GetMethod(name,Fields)!.Invoke(w,args);
        void Set(string name,object value)=>type.GetField(name,Fields)!.SetValue(w,value);
        long Epoch()=>(long)type.GetField("networkEpoch",Fields)!.GetValue(w)!;
        long before=Epoch();
        for(int i=0;i<32;i++)Call("OnNetworkChange",null,EventArgs.Empty);
        await Dispatcher.UIThread.InvokeAsync(()=>{},DispatcherPriority.Background);
        long updates=Epoch()-before;
        // A pipe peer consumes the request, never acknowledges it and needs time
        // to unwind after EOF. No profiles, helper or network access.
        using var worker=Process.Start(new ProcessStartInfo("/bin/sh"){
            UseShellExecute=false,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,
            ArgumentList={"-c","/bin/cat >/dev/null; /bin/sleep 0.8"}
        })!;
        var agent=(AgentClient)Activator.CreateInstance(typeof(AgentClient),Fields,null,[worker],null)!;
        Set("client",agent);Set("activeId",seed.SelectedId);Set("state",new AgentReply{State="connected",Verified=true});
        var probe=agent.Send(new(){Action="probe"});
        await Task.Delay(60);
        var clock=Stopwatch.StartNew();
        int ticks=0;
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(30)};
        timer.Tick+=(_,_)=>ticks++;timer.Start();
        using var rescue=new CancellationTokenSource();
        var watchdog=Task.Run(async()=>{
            try{await Task.Delay(3500,rescue.Token);worker.StandardInput.Close();}
            catch(OperationCanceledException){}
        });
        var stop=(Task)Call("DisconnectCore")!;
        bool cleared=(string?)Call("ConnectionStatusKey")=="DISCONNECTING";
        bool shared=ReferenceEquals(stop,Call("DisconnectCore"));
        await stop;timer.Stop();rescue.Cancel();await watchdog;
        try{await probe;}catch(SafeError){}
        long elapsed=clock.ElapsedMilliseconds;
        bool detached=type.GetField("client",Fields)!.GetValue(w)==null;
        Console.WriteLine(JsonSerializer.Serialize(new{elapsed,ticks,updates,cleared,detached,shared}));
        if(elapsed>=2600||ticks<6||updates!=1||!cleared||!detached||!shared)throw new Exception("stop stalled or repeated network invalidation");
        Call("OnNetworkChange",null,EventArgs.Empty);
        await Dispatcher.UIThread.InvokeAsync(()=>{},DispatcherPriority.Background);
        if(Epoch()!=before+2)throw new Exception("subsequent change was lost");
        Set("exiting",true);
        Call("OnNetworkChange",null,EventArgs.Empty);
        await Dispatcher.UIThread.InvokeAsync(()=>{},DispatcherPriority.Background);
        if(Epoch()!=before+2)throw new Exception("network event handled after exit");
    }
    static async Task<Measurement> Sample(Profile profile,bool quick,CancellationToken cancel){
        int i=int.Parse(profile.ItemId);
        await Task.Delay((i%4) switch{0=>8,1=>12,2=>50,_=>80},cancel);
        bool ok=i%2==0;
        return new(false,ok?25+i:0,DateTimeOffset.UtcNow,"tcp",ok?1:0,1);
    }
    static async Task RunBurst(MainWindow w,AppState seed){
        var mw=typeof(MainWindow);
        object? Call(string n,params object?[] args)=>mw.GetMethod(n,Fields)!.Invoke(w,args);
        await Task.Delay(350);
        if(Stress){
            var scroller=(ScrollViewer)mw.GetField("homeScroll",Fields)!.GetValue(w)!;
            var test=w.GetVisualDescendants().OfType<Button>().Single(b=>b.Name=="CollectionTest");
            test.Focus();
            var round=(Task)Call("TestCollection",seed.Profiles,1,true,false)!;
            scroller.Offset=new(0,460);
            await Task.Delay(45);
            if(!test.IsEnabled||!test.IsFocused||scroller.Offset.Y<300)throw new Exception("test focus or scroll changed");
            Call("StopCollectionTest");await round;
            Call("SetCountryFilter","US,DE");
            await Task.Delay(90);
            int count=w.GetVisualDescendants().OfType<Border>().Count(b=>b.Name=="PathCard");
            if(count!=48)throw new Exception("filter scope "+count);
            Call("SetCountryFilter","");
            await Task.Delay(120);
            scroller.Offset=default;
        }
        long prev=Stopwatch.GetTimestamp();double max=0;
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(16)};
        void Tick(){long now=Stopwatch.GetTimestamp();max=Math.Max(max,Stopwatch.GetElapsedTime(prev,now).TotalMilliseconds);prev=now;}
        timer.Tick+=(_,_)=>Tick();timer.Start();
        var watch=Stopwatch.StartNew();
        var task=(Task)Call("TestCollection",seed.Profiles,1,true,false)!;
        await task; Tick();watch.Stop();timer.Stop();
        var state=(AppState)mw.GetField("data",Fields)!.GetValue(w)!;
        if(state.QuickMeasurements.Count!=(Large?500:120))throw new InvalidOperationException("row count");
        await Task.Delay(350);
        using var img=new RenderTargetBitmap(new PixelSize((int)w.Bounds.Width,(int)w.Bounds.Height),new Vector(96,96));
        img.Render(w);img.Save(Path.Combine(Output,"burst.png"),PngBitmapEncoderOptions.Default);
        Console.WriteLine(JsonSerializer.Serialize(new{elapsed=watch.ElapsedMilliseconds,maxTickGapMs=max,attempted=state.QuickMeasurements.Count,passed=state.QuickMeasurements.Values.Count(m=>m.Passes>0)}));
        if(Large){
            var before=w.GetVisualDescendants().OfType<Border>().Count(b=>b.Name=="PathCard");
            var more=w.GetVisualDescendants().OfType<Button>().First(b=>b.Name=="ShowMoreCountryPaths");
            more.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(200);
            int after=w.GetVisualDescendants().OfType<Border>().Count(b=>b.Name=="PathCard");
            if(before>61||after<=before||state.QuickMeasurements.Count!=500)throw new Exception("incomplete large queue");
            Console.WriteLine($"PASS visible {before} to {after}, measured all 500");
        }
        if(Stress){
            // Gallery only. No agent, routes, user data or network requests.
            w.Width=1120;w.Height=860;
            string selected=seed.SelectedId;
            var now=DateTimeOffset.UtcNow;
            state.Measurements[selected]=new(true,64,now,"https",1,1);
            Call("MarkSample",selected,state.Measurements[selected]);
            mw.GetField("activeId",Fields)!.SetValue(w,selected);
            mw.GetField("state",Fields)!.SetValue(w,new AgentReply{State="connected",Verified=true,TrafficAvailable=true,UploadedBytes=2293760,DownloadedBytes=106954752});
            mw.GetField("measuredTraffic",Fields)!.SetValue(w,"↑ 42 KiB/s   ↓ 1.6 MiB/s");
            var series=(Queue<(DateTimeOffset,double,double)>)mw.GetField("trafficHistory",Fields)!.GetValue(w)!;
            for(int i=60;i>=0;i--)
                series.Enqueue((now.AddSeconds(-i),43008+130000*Math.Abs(Math.Sin(i*.73)),1677722+620000*Math.Sin(i*.42)+170000*Math.Sin(i*1.94)));
            foreach(int n in new[]{72,70,62,68,64})Call("Track",selected,new Measurement(true,n,now,"https",1,1),"fixture");
            Call("BuildCards");Call("UpdateStatus");
            await Task.Delay(450);
            using var preview=new RenderTargetBitmap(new PixelSize((int)w.Bounds.Width,(int)w.Bounds.Height),new Vector(96,96));
            preview.Render(w);preview.Save(Path.Combine(Output,"monitor-demo.png"),PngBitmapEncoderOptions.Default);
            Console.WriteLine("PASS scroll, focus, stop, filter 48/120, restart, synthetic monitor");
        }
        mw.GetField("exiting",Fields)!.SetValue(w,true);
    }
    static async Task Run(MainWindow w,AppState seed){
        var mw=typeof(MainWindow);object? Call(string n,params object?[] args)=>mw.GetMethod(n,Fields)!.Invoke(w,args);
        mw.GetField("activeId",Fields)!.SetValue(w,seed.SelectedId);
        mw.GetField("state",Fields)!.SetValue(w,new AgentReply{State="connected",HttpPort=18080,SocksPort=10808});
        Call("Build");w.Activate();await Task.Delay(900);
        var timer=(DispatcherTimer)typeof(OverflowMarquee).GetField("timer",BindingFlags.Static|BindingFlags.NonPublic)!.GetValue(null)!;
        var active=typeof(OverflowMarquee).GetField("active",BindingFlags.Static|BindingFlags.NonPublic)!.GetValue(null)!;
        int ticks=0,layouts=0,changes=0;timer.Tick+=(_,_)=>ticks++;w.LayoutUpdated+=(_,_)=>layouts++;
        foreach(var banner in w.GetVisualDescendants().OfType<OverflowMarquee>())
            if(banner.Child?.RenderTransform is TranslateTransform move)move.PropertyChanged+=(_,e)=>{if(e.Property==TranslateTransform.XProperty)changes++;};
        using var proc=Process.GetCurrentProcess();var runs=new List<object>();
        async Task Measure(string label){
            proc.Refresh();var cpu=proc.TotalProcessorTime;var start=Stopwatch.GetTimestamp();var utc=DateTimeOffset.UtcNow;var t=ticks;var l=layouts;var c=changes;
            await Task.Delay(6000);proc.Refresh();var elapsed=Stopwatch.GetElapsedTime(start).TotalSeconds;
            runs.Add(new{label,utc,elapsed,focused=w.IsActive,visible=w.IsVisible,minimized=w.WindowState==WindowState.Minimized,clock=timer.IsEnabled,reducedMotion=OverflowMarquee.GetReducedMotion(w),membership=(int)active.GetType().GetProperty("Count")!.GetValue(active)!,ticks=ticks-t,layouts=layouts-l,transformChanges=changes-c,cpuPercentOfOneCore=(proc.TotalProcessorTime-cpu).TotalSeconds*100/elapsed,rssBytes=proc.WorkingSet64,physicalFootprintBytes=Footprint()});
        }
        await Measure("moving-A1");OverflowMarquee.SetReducedMotion(w,true);await Measure("reduced-motion-B1");OverflowMarquee.SetReducedMotion(w,false);await Measure("moving-A2");OverflowMarquee.SetReducedMotion(w,true);await Measure("reduced-motion-B2");OverflowMarquee.SetReducedMotion(w,false);
        w.WindowState=WindowState.Minimized;await Task.Delay(600);await Measure("minimized");w.WindowState=WindowState.Normal;w.Activate();await Task.Delay(700);await Measure("restored");
        var captures=new List<object>();
        async Task Snap(Window target,string name){
            await Task.Delay(450);var handle=target.TryGetPlatformHandle()!;
            string file=Path.Combine(Output,name+".png");
            using var image=new RenderTargetBitmap(new PixelSize((int)target.Bounds.Width,(int)target.Bounds.Height),new Vector(96,96));
            image.Render(target);image.Save(file,PngBitmapEncoderOptions.Default);
            captures.Add(new{name,backend="native macOS window visual rendered in process",handle=handle.HandleDescriptor,width=target.Bounds.Width,height=target.Bounds.Height,focused=target.IsActive,bytes=new FileInfo(file).Length});

        }
        Call("ShowSettings");await Snap(w,"settings-fa-native");
        Call("ShowSearch");await Snap(w,"search-empty-fa-native");w.GetVisualDescendants().OfType<TextBox>().Single(b=>b.Name=="ProfileSearch").Text="کانفیگ";await Snap(w,"search-run-fa-native");
        var confirmation=(Task<bool>)Call("Confirm",string.Format(L.Text("MAC_TLS_EXCEPTION_CONFIRM"),"پروفایل آزمایشی"),CancellationToken.None,new string('a',64))!;
        await Task.Delay(200);var modal=w.OwnedWindows.Single();modal.Width=320;modal.Height=400;await Snap(modal,"tls-320-fa-native");
        modal.Close(false);if(await confirmation)throw new Exception("unexpected confirmation");
        var info=new{fixture="24 synthetic profiles, same window/renderer/font/session; fixture UI has no active agent, no traffic",assembly=typeof(MainWindow).Assembly.Location,sha256=Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(typeof(MainWindow).Assembly.Location))),runs,captures};
        File.WriteAllText(Path.Combine(Output,"native-ui.json"),JsonSerializer.Serialize(info,new JsonSerializerOptions{WriteIndented=true}));mw.GetField("exiting",Fields)!.SetValue(w,true);
    }
    static long? Footprint(){
        // rusage_info_v2 starts with uuid followed by 64-bit counters.
        nint buf=Marshal.AllocHGlobal(1024);
        try{return proc_pid_rusage(Environment.ProcessId,2,buf)==0?Marshal.ReadInt64(buf,72):null;}finally{Marshal.FreeHGlobal(buf);}
    }
    [DllImport("/usr/lib/libproc.dylib")] static extern int proc_pid_rusage(int pid,int flavor,nint buffer);
}
