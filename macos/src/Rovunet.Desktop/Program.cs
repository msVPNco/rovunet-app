using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Themes.Fluent;

namespace Rovunet.Desktop;

public static class Program
{
    [STAThread] public static void Main(string[] args)
    {
        // Review smoke uses the exact signed apphost, resolves managed resource links,
        // checks the Free build metadata and verifies every engine against the manifest.
        // It never opens Keychain, profiles, user settings, network or system proxy.
        if(args.Length==1&&args[0]=="--review-package-check"){
            try{
                string[] engines=["xray","naive","rovunet-transports","rovunet-supervisor","slipstream-client","rovunet-awg","rovunet-openvpn","rovunet-tun","rovunet-extra","rovunet-trust","rovunet-slip-trust","tor","lyrebird"];
                foreach(string name in engines)_=Rovunet.Platform.EnginePaths.Require(name);
                if(!RovunetFreeCatalog.Enabled)throw new InvalidOperationException("Official Free metadata absent");
                Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(new{version=Rovunet.Platform.BuildVersion.SemVer,architecture=System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture.ToString(),engines=engines.Length,free_metadata=true}));
            }catch{Console.Error.WriteLine("Review package integrity or metadata check failed.");Environment.ExitCode=1;}
            return;
        }
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }
    public static AppBuilder BuildAvaloniaApp()=>AppBuilder.Configure<App>().UsePlatformDetect()
        .With(new AvaloniaNativePlatformOptions{RenderingMode=[AvaloniaNativeRenderingMode.OpenGl,AvaloniaNativeRenderingMode.Software]})
        .With(new MacOSPlatformOptions {ShowInDock=true,DisableDefaultApplicationMenuItems=true}).LogToTrace();
}
public sealed class App : Application
{
    public override void Initialize(){
        Name="Rovunet";Styles.Add(new FluentTheme());
        if(OperatingSystem.IsMacOS()){
            Styles.Add(new Style(selector=>selector.OfType<TemplatedControl>()){
                Setters={new Setter(TemplatedControl.FontFamilyProperty,FontFamily.Default)}
            });
        }
    }
    public override void OnFrameworkInitializationCompleted()
    {
        if(ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop){desktop.ShutdownMode=ShutdownMode.OnExplicitShutdown;var main=new MainWindow();
            desktop.MainWindow=main;
            desktop.ShutdownRequested+=(_,args)=>{if(!args.Cancel)main.PrepareForShutdown();};}
        base.OnFrameworkInitializationCompleted();
    }
}
