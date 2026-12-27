using System.Runtime.InteropServices;

namespace Rovunet.Platform;

// Use the main app login item on Ventura and later. No launch script,
// privileged helper, saved path or per-user plist. Only a user click writes.
public static class MacLoginItem
{
    const string ObjC="/usr/lib/libobjc.A.dylib";
    const string ServiceManagement="/System/Library/Frameworks/ServiceManagement.framework/ServiceManagement";
    static readonly Lazy<bool> available=new(()=>OperatingSystem.IsMacOSVersionAtLeast(13)&&
        Environment.ProcessPath?.EndsWith(".app/Contents/MacOS/Rovunet",StringComparison.Ordinal)==true&&
        NativeLibrary.TryLoad(ServiceManagement,out _));

    [DllImport(ObjC)] static extern nint objc_getClass(string name);
    [DllImport(ObjC)] static extern nint sel_registerName(string name);
    [DllImport(ObjC,EntryPoint="objc_msgSend")] static extern nint Get(nint obj,nint selector);
    [DllImport(ObjC,EntryPoint="objc_msgSend")] static extern byte Change(nint obj,nint selector,nint error);
    [DllImport(ObjC,EntryPoint="objc_msgSend")] static extern void Open(nint obj,nint selector);
    static nint Service=>available.Value?Get(objc_getClass("SMAppService"),sel_registerName("mainAppService")):0;
    static nint Status(nint service)=>Get(service,sel_registerName("status"));

    public static bool? Enabled {
        get{
            nint service=Service;
            if(service==0)return null;
            return Status(service) switch{1=>true,0 or 2=>false,_=>null};
        }
    }

    public static bool Set(bool enable)
    {
        nint service=Service;
        if(service==0)return false;
        nint status=Status(service);
        if((status==1)==enable)return true;
        if(status!=2)Change(service,sel_registerName(enable?"registerAndReturnError:":"unregisterAndReturnError:"),0);
        status=Status(service);
        if(status==2 || (status==1)!=enable)
            Open(objc_getClass("SMAppService"),sel_registerName("openSystemSettingsLoginItems"));
        return (status==1)==enable;
    }
}
