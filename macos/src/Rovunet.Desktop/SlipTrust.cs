using Rovunet.Core;
using Rovunet.Platform;

namespace Rovunet.Desktop;

public sealed partial class MainWindow
{
    bool reviewingSlipIdentity;
    string StoredSlipCertificate(Profile profile)
    {
        if(!TransportPlan.UsesSlip(profile.Raw))return "";
        if(profile.SourceId.Length>0)return MacSlipTrust.Stored(data,profile,DateTimeOffset.UtcNow);
        return data.SlipCertificates.GetValueOrDefault(profile.Id,data.SlipCertificates.GetValueOrDefault(SlipCertificate.Scope(profile),""));
    }
    async Task EnsureSlipIdentity(Profile profile,CancellationToken cancellation,bool review=false)
    {
        if(!TransportPlan.UsesSlip(profile.Raw))return;
        // A subscribed profile never falls back to unauthenticated discovery,
        // including after a failed companion request or a missing status.
        if(profile.SourceId.Length>0){await EnsurePanelSlipIdentity(profile,cancellation,review);return;}
        string known=StoredSlipCertificate(profile);
        if(known.Length>0&&!review){_=SlipCertificate.ReadPublic(known);return;}
        if(reviewingSlipIdentity)throw new SafeError("MAC_OPERATION_BUSY");
        reviewingSlipIdentity=true;
        try {
            message=L.Text("MAC_SLIP_FETCHING");UpdateStatus();
            string pem=SlipCertificate.ReadPublic(await discoverSlipCertificate(profile,cancellation));
            cancellation.ThrowIfCancellationRequested();
            if(exiting)return;
            // Owner-authorized first-use enrollment. A changed existing identity
            // is rejected rather than silently replacing an established pin.
            if(known.Length>0&&SlipCertificate.ReadPublic(known)!=pem)throw new SafeError("MAC_SLIP_PIN_CHANGED");
            if(known.Length==0){
                var certificate=MacSlipTrust.Certificate(pem,DateTimeOffset.UtcNow);
                if(!await Confirm(L.Text("MAC_SLIP_TOFU_CONFIRM")+"\n\n"+MacSlipTrust.Domain(profile)+"\nSHA256 (DER) "+certificate.DerSha256,cancellation))throw new SafeError("CANCELLED");
            }
            var current=data.Profiles.FirstOrDefault(p=>p.Id==profile.Id);
            if(current==null||current.Raw!=profile.Raw)throw new SafeError("MAC_SCAN_PROFILE_CHANGED");
            Commit(next=>next.SlipCertificates[profile.Id]=pem);
            message=L.Text("MAC_CERT_SAVED_AUTOMATICALLY");messageTone="Green";UpdateStatus();
        }finally{reviewingSlipIdentity=false;}
    }
    async Task EnsurePanelSlipIdentity(Profile profile,CancellationToken cancellation,bool review)
    {
        if(!review&&StoredSlipCertificate(profile).Length>0)return;
        if(reviewingSlipIdentity)throw new SafeError("MAC_OPERATION_BUSY");
        reviewingSlipIdentity=true;
        try{
            string basis=SubscriptionBasis();
            var sub=data.Subscriptions.SingleOrDefault(s=>s.Id==profile.SourceId)??throw new SafeError("MAC_SLIP_STATUS_REQUIRED");
            var source=new Uri(sub.Url);var uri=MacSlipTrust.CompanionUri(source)??throw new SafeError("MAC_SLIP_COMPANION_UNAVAILABLE");
            message=L.Text("MAC_SLIP_FETCHING");UpdateStatus();
            using var deadline=CancellationTokenSource.CreateLinkedTokenSource(cancellation);deadline.CancelAfter(TimeSpan.FromSeconds(12));
            var status=await ReadPanelStatus(source,deadline.Token)??throw new SafeError("MAC_SLIP_STATUS_REQUIRED");
            MacSlipTrust.RequireRecentStatus(status.Body,status.Date);
            var staged=data.Copy();StorePanelStatus(staged,source,status);
            var binding=MacSlipTrust.Bind(staged,profile,status.Body);
            var companion=await subscriptionFetcher(uri,state.HttpPort,deadline.Token);
            var certificate=MacSlipTrust.Read(companion.Body,binding,DateTimeOffset.UtcNow);
            // Validate migration/change policy before showing an enrollment
            // sheet. A normal fetch is not a changed-identity recovery action.
            MacSlipTrust.Enroll(staged,profile,binding,certificate,DateTimeOffset.UtcNow,explicitRecovery:review);
            bool first=!data.PanelSlipPins.Values.Any(p=>p.Binding.SourceId==binding.SourceId&&p.Binding.ItemId==binding.ItemId);
            if((first||review)&&!await Confirm(L.Text(review?"MAC_SLIP_REPLACE_CONFIRM":"MAC_SLIP_ENROLL_CONFIRM")+"\n\n"+
                source.IdnHost+"\n"+binding.Domain+"\nSHA256 (DER) "+certificate.DerSha256,cancellation))throw new SafeError("CANCELLED");
            cancellation.ThrowIfCancellationRequested();if(exiting)return;
            if(SubscriptionBasis()!=basis)throw new SafeError("MAC_SCAN_PROFILE_CHANGED");
            Commit(next=>{StorePanelStatus(next,source,status);MacSlipTrust.Enroll(next,profile,binding,certificate,DateTimeOffset.UtcNow,explicitRecovery:review);});
            message=L.Text("MAC_SLIP_COMPANION_SAVED");messageTone="Green";UpdateStatus();
        }finally{reviewingSlipIdentity=false;}
    }
    async Task SaveReviewedSlipCertificate(Profile profile,string pem)
    {
        var certificate=MacSlipTrust.Certificate(pem,DateTimeOffset.UtcNow);
        if(profile.SourceId.Length==0){Commit(next=>next.SlipCertificates[profile.Id]=certificate.Pem);return;}
        string basis=SubscriptionBasis();var source=new Uri(data.Subscriptions.Single(s=>s.Id==profile.SourceId).Url);
        var status=await ReadPanelStatus(source,CancellationToken.None)??throw new SafeError("MAC_SLIP_STATUS_REQUIRED");
        MacSlipTrust.RequireRecentStatus(status.Body,status.Date);
        var staged=data.Copy();StorePanelStatus(staged,source,status);var binding=MacSlipTrust.Bind(staged,profile,status.Body);
        if(SubscriptionBasis()!=basis)throw new SafeError("MAC_SCAN_PROFILE_CHANGED");
        Commit(next=>{StorePanelStatus(next,source,status);MacSlipTrust.Enroll(next,profile,binding,certificate,DateTimeOffset.UtcNow,explicitRecovery:true);});
    }
    async Task ReviewSlipIdentity(Profile profile){RequireIdle();await Guard(()=>EnsureSlipIdentity(profile,CancellationToken.None,true));}
}
