import pathlib
import shutil
import sys

root=pathlib.Path(sys.argv[1])
src=root/"macos"/"src"/"Rovunet.Desktop"

def edit(path, old, new):
    p=pathlib.Path(path)
    text=p.read_text(encoding="utf-8-sig")
    if text.count(old)!=1:
        raise ValueError(f"{path.name}: expected one match for {old[:75]}")
    p.write_text(text.replace(old,new), encoding="utf-8")

shutil.copyfile(root/"RovunetFreeCatalog.cs", src/"RovunetFreeCatalog.cs")
p=src/"Rovunet.Desktop.csproj"
edit(p,'    <PackageReference Include="ZXing.Net" Version="0.16.11" />','''    <PackageReference Include="ZXing.Net" Version="0.16.11" />
    <Reference Include="BouncyCastle.Cryptography"><HintPath>../../../BouncyCastle.Cryptography.dll</HintPath></Reference>
    <AssemblyAttribute Include="System.Reflection.AssemblyMetadataAttribute">
      <_Parameter1>RovunetFreeEd25519PublicKey</_Parameter1>
      <_Parameter2>$(RovunetFreePublicKey)</_Parameter2>
    </AssemblyAttribute>
    <AssemblyAttribute Include="System.Reflection.AssemblyMetadataAttribute">
      <_Parameter1>RovunetFreeAesKey</_Parameter1>
      <_Parameter2>$(RovunetFreeAesKey)</_Parameter2>
    </AssemblyAttribute>
    <AssemblyAttribute Include="System.Reflection.AssemblyMetadataAttribute">
      <_Parameter1>RovunetFreeCatalogAddress</_Parameter1>
      <_Parameter2>$(RovunetFreeCatalogAddress)</_Parameter2>
    </AssemblyAttribute>
    <AssemblyAttribute Include="System.Reflection.AssemblyMetadataAttribute">
      <_Parameter1>RovunetFreeKeyId</_Parameter1>
      <_Parameter2>$(RovunetFreeKeyId)</_Parameter2>
    </AssemblyAttribute>''')
p=src/"PublicFeed.cs"
edit(p,'''    public static readonly Preset[] Presets =
    [
        new("mahsa", "Mahsa", MahsaUrl, false),
        new("anonymous", "Anonymous", "https://raw.githubusercontent.com/4n0nymou3/multi-proxy-config-fetcher/refs/heads/main/configs/proxy_configs.txt", false),
    ];''','''    static readonly Preset[] ExistingPresets =
    [
        new("mahsa", "Mahsa", MahsaUrl, false),
        new("anonymous", "Anonymous", "https://raw.githubusercontent.com/4n0nymou3/multi-proxy-config-fetcher/refs/heads/main/configs/proxy_configs.txt", false),
    ];
    public static readonly Preset[] Presets = RovunetFreeCatalog.Enabled
        ? [..ExistingPresets, new("rovunet", "Rovunet Free", RovunetFreeCatalog.Url, false)]
        : ExistingPresets;''')
edit(p,'        string path=uri.AbsolutePath.Replace','        if(RovunetFreeCatalog.IsOfficialAddress(uri.AbsoluteUri))return "rovunet";\n        string path=uri.AbsolutePath.Replace')
edit(p,' is "mahsa" or "anonymous" or "patterniha";',' is "mahsa" or "anonymous" or "patterniha" or "rovunet";')
edit(p,'"patterniha"=>"Patterniha",_=>""','"patterniha"=>"Patterniha","rovunet"=>"Rovunet Free",_=>""')
edit(p,'"patterniha"=>L.Text("MAC_SOURCE_PATTERNIHA"),_=>""','"patterniha"=>L.Text("MAC_SOURCE_PATTERNIHA"),"rovunet"=>"Rovunet Free",_=>""')
edit(p,'        // Map legacy identity before the first request.', '''        if(key=="rovunet")
            return await RovunetFreeCatalog.Fetch((uri, stop, port)=>download==null
                ? SubscriptionClient.Fetch(uri,port,cancellation:stop)
                : download(uri,port,stop),cancellation,proxyPort);
        // Map legacy identity before the first request.''')
p=src/"MainWindow.cs"
edit(p,'MinHeight=44,Margin=new(14,1,8,1)','MinHeight=40,Margin=new(8,3,6,3)')
edit(p,'Label(first.CollectionName.Length>0?first.CollectionName:first.Name,17),24','Label(first.CollectionName.Length>0?first.CollectionName:first.Name,15),20')
edit(p,'members.Count),12,"Muted"),18','members.Count),11,"Muted"),16')
edit(p,'?"MANAGE_COLLECTIONS":"FOLDER"),26);folder.Margin=new(0,0,10,0)','?"MANAGE_COLLECTIONS":"FOLDER"),21);folder.Margin=new(0,0,7,0)')
edit(p,'open.Padding=new(6,0);header.Children.Add(open);','open.Padding=new(4,0);open.MinHeight=40;header.Children.Add(open);')
edit(p,'            actions.Children.Add(More(()=>FilteredCollectionMenu(members,allMembers)));Grid.SetColumn(actions,1);header.Children.Add(actions);body.Children.Add(header);','''            if(first.SourceId.Length>0){
                var update=SubscriptionUpdateButton(first.SourceId);
                update.Content=VectorIcon("M20,11 A8,8 0 1 0 18,17 M20,5 V11 H14",17);
                update.Padding=new(0);actions.Children.Add(update);
            }
            actions.Children.Add(More(()=>FilteredCollectionMenu(members,allMembers)));
            foreach(var button in actions.Children.OfType<Button>()){
                button.MinWidth=36;button.Width=36;button.MinHeight=40;button.Height=40;
            }
            Grid.SetColumn(actions,1);header.Children.Add(actions);body.Children.Add(header);''')
edit(p,'''var summary=new OverflowMarquee(summaryLabel,20);summary.Margin=new(18,0,14,4);body.Children.Add(summary);if(testing)''','''var summary=new OverflowMarquee(summaryLabel,17){Margin=new(12,0,10,3)};
            if(testing||GroupMeasurements(members).Count>0)body.Children.Add(summary);
            if(testing)''')
edit(p,'''            if(first.SourceId.Length>0){var quota=new StackPanel{Margin=new(14,0,14,4)};var sub=data.Subscriptions.FirstOrDefault(s=>s.Id==first.SourceId);var usageRow=new Grid{ColumnDefinitions=new("*,Auto")};usageRow.Children.Add(AccountDetails(sub)??Label(PanelUsageText(sub),11,"Muted",true));var update=SubscriptionUpdateButton(first.SourceId);Grid.SetColumn(update,1);usageRow.Children.Add(update);quota.Children.Add(usageRow);body.Children.Add(quota);}''','''            if(first.SourceId.Length>0){
                var sub=data.Subscriptions.FirstOrDefault(s=>s.Id==first.SourceId);
                if(expanded&&AccountDetails(sub) is {} details)body.Children.Add(details);
                else if(AccountSummary(sub) is {} account){
                    var quota=new OverflowMarquee(Label(account.Volume+" · "+account.Time,11,account.Warning?"Red":"Muted",true),17);
                    quota.Margin=new(12,0,10,4);body.Children.Add(quota);
                }else if(sub is { StatusBody.Length:>0 }){
                    var quota=new OverflowMarquee(Label(PanelUsageText(sub).Replace('\\n',' '),11,"Muted",true),17);
                    quota.Margin=new(12,0,10,4);body.Children.Add(quota);
                }
            }''')
edit(p,'new(16,0,16,12),Spacing=0','new(8,0,8,7),Spacing=0')
edit(p,'var card=Card(body,22,new(0,0,0,10));card.Padding=new(0);card.Background=palette.Glass("Collection");cards.Children.Add(card);','var card=Card(body,13,new(0,0,0,6));card.Name="CollectionCard";card.Padding=new(0);card.BoxShadow=default;card.Background=palette.Glass("Collection");cards.Children.Add(card);')
