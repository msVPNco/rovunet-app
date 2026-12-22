// Read only the four distributable AssemblyMetadata strings from the SHA-pinned
// official public installer; do not load/execute assemblies or print values.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Text.Json;
try {
    using var stream=File.OpenRead(args[0]);
    using var pe=new PEReader(stream);
    var md=pe.GetMetadataReader();
    var values=new Dictionary<string,string>();
    foreach(var handle in md.GetAssemblyDefinition().GetCustomAttributes()){
        var a=md.GetCustomAttribute(handle);
        if(a.Constructor.Kind!=HandleKind.MemberReference)continue;
        var ctor=md.GetMemberReference((MemberReferenceHandle)a.Constructor);
        if(ctor.Parent.Kind!=HandleKind.TypeReference)continue;
        var type=md.GetTypeReference((TypeReferenceHandle)ctor.Parent);
        if(md.GetString(type.Namespace)!="System.Reflection"||md.GetString(type.Name)!="AssemblyMetadataAttribute")continue;
        var reader=md.GetBlobReader(a.Value);
        if(reader.ReadUInt16()!=1)continue;
        var key=reader.ReadSerializedString();var value=reader.ReadSerializedString();
        if(key!=null&&value!=null&&key.StartsWith("RovunetFree",StringComparison.Ordinal))values.Add(key,value);
    }
    string Read(string k)=>values.GetValueOrDefault(k,"");
    if(Read("RovunetFreeDebug") is "1" or "true" or "True")throw new InvalidOperationException();
    var aes=Read("RovunetFreeAesKey");var pub=Read("RovunetFreeEd25519PublicKey");
    var url=Read("RovunetFreeCatalogAddress");var id=Read("RovunetFreeKeyId");
    if(Convert.FromBase64String(aes).Length!=32||Convert.FromBase64String(pub).Length is not (32 or 44)||!Uri.TryCreate(url,UriKind.Absolute,out var uri)||uri.Scheme!="https"||uri.Host!="raw.githubusercontent.com"||!uri.AbsolutePath.StartsWith("/msVPNco/",StringComparison.OrdinalIgnoreCase)||!uri.AbsolutePath.EndsWith("/catalog.json",StringComparison.Ordinal)||id.Length==0)throw new InvalidOperationException();
    File.WriteAllText(args[1],JsonSerializer.Serialize(new{key_id=id,aes_key_base64=aes,public_key_base64=pub,catalog_address=url}));
    Console.WriteLine("Official public Free metadata validated (values not printed).");return 0;
} catch {Console.Error.WriteLine("Official public Free metadata unavailable or invalid; no fallback trust material.");return 1;}
