using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Text;
using Rovunet.Core;

namespace Rovunet.Platform;

// Use the language chosen in the window, independently of macOS's system locale.
// Cache names only. This lookup neither resolves hosts nor touches route data.
public static class MacCountryNames
{
    const string CF="/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
    const uint Utf8=0x08000100;
    static readonly ConcurrentDictionary<(string Iso,string Language),string> names=new();
    public static string Display(string iso,string language)
    {
        if(!CountryTag.Knows(iso))return "";
        return names.GetOrAdd((iso,language),key=>{
            var fallback=CountryHint.Name(key.Iso,key.Language);
            if(!OperatingSystem.IsMacOS()||key.Language=="en"||
                fallback!=CountryHint.Name(key.Iso,"en"))return fallback;
            nint lang=0,region=0,locale=0,display=0,library=0;
            try{
                if(!NativeLibrary.TryLoad(CF,out library)||!NativeLibrary.TryGetExport(library,"kCFLocaleCountryCode",out var field))return fallback;
                lang=CFStringCreateWithCString(0,key.Language.Replace('-','_'),Utf8);
                region=CFStringCreateWithCString(0,key.Iso,Utf8);
                if(lang==0||region==0)return fallback;
                locale=CFLocaleCreate(0,lang);if(locale==0)return fallback;
                display=CFLocaleCopyDisplayNameForPropertyValue(locale,Marshal.ReadIntPtr(field),region);
                var buf=new byte[512];
                if(display==0||!CFStringGetCString(display,buf,buf.Length,Utf8))return fallback;
                int n=Array.IndexOf(buf,(byte)0);
                return n>0?Encoding.UTF8.GetString(buf,0,n):fallback;
            }catch(EntryPointNotFoundException){return fallback;}
            finally{
                foreach(var ptr in new[]{display,locale,region,lang})if(ptr!=0)CFRelease(ptr);
                if(library!=0)NativeLibrary.Free(library);
            }
        });
    }
    [DllImport(CF)] static extern nint CFStringCreateWithCString(nint allocator,[MarshalAs(UnmanagedType.LPUTF8Str)]string text,uint encoding);
    [DllImport(CF)] static extern nint CFLocaleCreate(nint allocator,nint name);
    [DllImport(CF)] static extern nint CFLocaleCopyDisplayNameForPropertyValue(nint locale,nint field,nint value);
    [DllImport(CF)] [return:MarshalAs(UnmanagedType.I1)] static extern bool CFStringGetCString(nint text,byte[] buf,nint size,uint encoding);
    [DllImport(CF)] static extern void CFRelease(nint value);
}
