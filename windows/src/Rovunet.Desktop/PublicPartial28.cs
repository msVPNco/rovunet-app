using Rovunet.Core;
namespace Rovunet.Desktop;
public sealed partial class MainWindow
{
    int CommitPublicBatch28(Uri uri,CompatibleImport batch,string name,string? retainedSource=null,FreeCatalogCheckpoint? officialCheckpoint=null)
    {
        if(PublicFeed.Resolve(uri.AbsoluteUri)?.Key=="rovunet"){
            if(PublicFeed.IsPartial(batch))throw new SafeError("INVALID_IMPORT");
            if(batch.Profiles.Count==0&&batch.Total==0){
                var saved=data.Subscriptions.FirstOrDefault(s=>ManagedSource28(s)?.Key=="rovunet"&&(retainedSource==null||s.Id==retainedSource));
                if(saved==null)throw new SafeError("NO_SUPPORTED_IMPORT");
                CommitEmptyOfficialFree20(saved,officialCheckpoint);return 0;
            }
            CommitSubscription20(uri,batch.Profiles,name,retainedSource,officialCheckpoint);return batch.Profiles.Count;
        }
        if(!PublicFeed.IsKnown(uri.AbsoluteUri)&&PublicFeed.IsPartial(batch)&&
           data.Subscriptions.Any(s=>s.Id==(retainedSource??Importer.Fingerprint(uri.AbsoluteUri))))throw new SafeError("INVALID_IMPORT");
        // A public feed is a snapshot, even if some rows use unsupported protocols.
        // Never append to the saved membership or commit an unusable response.
        PublicFeed.ValidateForApply(uri.AbsoluteUri,batch);
        CommitSubscription20(uri,batch.Profiles,name,retainedSource);
        return batch.Profiles.Count;
    }
}
