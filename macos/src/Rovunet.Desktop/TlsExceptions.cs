using Rovunet.Core;
using Rovunet.Platform;

namespace Rovunet.Desktop;

public sealed partial class MainWindow
{
    async Task ToggleTlsException(Profile profile)
    {
        await Guard(async()=>{
            RequireIdle();if(busy||collectionStop!=null)throw new SafeError("MAC_TLS_EXCEPTION_IDLE");
            if(!MacTlsPolicy.Supports(profile.Raw))throw new SafeError("MAC_TLS_EXCEPTION_INVALID");
            if(MacTlsPolicy.Approved(data,profile)){
                Commit(d=>d.TlsExceptions.Remove(profile.Id));message=L.Text("MAC_TLS_VERIFICATION_ON");messageTone="Green";BuildCards();UpdateStatus();return;
            }
            string fingerprint=Importer.Fingerprint(profile.Raw);busy=true;message=L.Text("MAC_TLS_INSPECT_CERT");UpdateStatus();
            try {
                // Invoking the existing per-profile certificate command is the
                // enrollment action. The owner requested no extra confirmation.
                string pin=MacTlsPolicy.NormalizePin(await inspectTlsCertificate(profile,CancellationToken.None));
                var current=data.Profiles.SingleOrDefault(p=>p.Id==profile.Id);
                if(current==null||Importer.Fingerprint(current.Raw)!=fingerprint)throw new SafeError("MAC_TLS_EXCEPTION_INVALID");
                if(data.TlsExceptions.TryGetValue(profile.Id,out var old)&&old.CertificateSha256!=pin)throw new SafeError("MAC_SLIP_PIN_CHANGED");
                Commit(d=>d.TlsExceptions[profile.Id]=new(fingerprint,pin));message=L.Text("MAC_CERT_SAVED_AUTOMATICALLY")+" · "+L.Text("MAC_TLS_EXCEPTION_ACTIVE");messageTone="Muted";GoHome();
            }finally{busy=false;BuildCards();UpdateStatus();}
        });
    }
}
