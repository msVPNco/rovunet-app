using Rovunet.Platform;
using System.Globalization;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Crypto.Signers;
using Rovunet.Core;

namespace Rovunet.Desktop;

/// <summary>
/// Rovunet Free v2 client, implementing free/v2/CONTRACT.md the same way the
/// Android client does:
///   catalog.json      raw UTF-8 {version:2, generated_at, entries[]}
///   catalog.sig       base64 Ed25519 detached signature over the exact bytes,
///                     including the trailing newline
///   configs/&lt;id&gt;.json  one AES-256-GCM envelope per entry
///   unsigned revoked.json cannot authorize removing a saved profile
///
/// The signature is verified before any entry is read; each envelope must match
/// its signed entry, its SHA-256 and its GCM tag with the prescribed AAD. The
/// public key is pinned by the build, never taken from the downloaded index.
/// Nothing here logs a decrypted link.
/// </summary>
internal static class RovunetFreeCatalog
{
    internal const int QuotaGiB = 50;
    internal const int MaxCatalogBytes = 2 * 1024 * 1024;
    internal const int MaxEnvelopeBytes = 200 * 1024;

    static readonly Regex IdPattern = new("^[0-9a-f]{32}$", RegexOptions.CultureInvariant);
    static readonly Regex KeyIdPattern = new("^[a-z0-9][a-z0-9_-]{0,63}$", RegexOptions.CultureInvariant);
    static readonly Regex CatalogPath = new(
        "^/msvpnco/[A-Za-z0-9_.-]+/(?:[A-Za-z0-9_-]+/)+(?:catalog|revoked)\\.(?:json|sig)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    static readonly Regex ConfigPath = new(
        "^/msvpnco/[A-Za-z0-9_.-]+/(?:[A-Za-z0-9_-]+/)+configs/[0-9a-f]{32}\\.json$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    static readonly byte[] SpkiPrefix = [0x30, 0x2a, 0x30, 0x05, 0x06, 0x03, 0x2b, 0x65, 0x70, 0x03, 0x21, 0x00];

    static string Metadata(string key) => Assembly.GetExecutingAssembly()
        .GetCustomAttributes<AssemblyMetadataAttribute>()
        .FirstOrDefault(a => a.Key == key)?.Value ?? "";

    // Test seam for the offline harnesses that link this file into their own
    // assembly. The shipped application never assigns these, so its trust
    // anchor is always the value compiled into the build.
    internal static string? OverrideAddress = null;
    internal static string? OverridePublicKey = null;
    internal static string? OverrideAesKey = null;
    internal static string? OverrideKeyId = null;

    /// <summary>
    /// Debug builds may read the shared debug values from a local, gitignored file
    /// instead of compiling them into the binary, so no package ever carries the
    /// key. Release builds compile this path out and never look at the file.
    /// </summary>
    internal static string DebugSecretsPath { get; set; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Rovunet", "DebugSecrets", "free-v2.local.json");

    static readonly Lazy<(string KeyId, string Aes, string Public, string Address)> DebugSecrets = new(ReadDebugSecrets);

    static (string KeyId, string Aes, string Public, string Address) ReadDebugSecrets()
    {
#if DEBUG
        try
        {
            string path = DebugSecretsPath;
            if (File.Exists(path) && new FileInfo(path).Length is > 0 and <= 8192)
            {
                using var document = JsonDocument.Parse(File.ReadAllText(path));
                string Value(string name) => document.RootElement.TryGetProperty(name, out var node) &&
                                             node.ValueKind == JsonValueKind.String
                    ? (node.GetString() ?? "").Trim() : "";
                return (Value("key_id"), Value("aes_key_base64"), Value("public_key_base64"), Value("catalog_address"));
            }
        }
        catch (Exception error) when (error is IOException or JsonException or UnauthorizedAccessException
                                          or ArgumentException or NotSupportedException) { }
#endif
        return ("", "", "", "");
    }

    static string Pick(params string?[] values)
    {
        foreach (var value in values) if (!string.IsNullOrWhiteSpace(value)) return value.Trim();
        return "";
    }

    /// <summary>Address compiled into this build; empty when the operator did not publish one.</summary>
    internal static string Url => Pick(OverrideAddress, DebugSecrets.Value.Address, Metadata("RovunetFreeCatalogAddress"));

    internal const string LegacyUrl = "https://raw.githubusercontent.com/msVPNco/rovunet-app/feature/free-v2-encrypted-single-configs/free/v2/catalog.json";

    internal static bool IsOfficialAddress(string address) =>
        Enabled && (address == Url || address == LegacyUrl);

    static string PublicKeyText => Pick(OverridePublicKey, DebugSecrets.Value.Public, Metadata("RovunetFreeEd25519PublicKey"));

    // The key id names which AES key an envelope was sealed with. When the build
    // pins one, envelopes that name a different key are skipped instead of being
    // tried against the wrong secret; empty means the contract key is unregistered.
    static string KeyIdText => Pick(OverrideKeyId, DebugSecrets.Value.KeyId, Metadata("RovunetFreeKeyId"));

    /// <summary>The quick path needs all three pinned values; otherwise it stays hidden.</summary>
    internal static bool Enabled
    {
        get
        {
            // The trust values come from the build (public Release package) or from
            // the owner's local Debug secrets file; with neither, the source is
            // hidden instead of fetching a catalog the client cannot verify.
            try { return Url.Length > 0 && PublicKey().Length == 32 && AesKey().Length == 32; }
            catch { return false; }
        }
    }

    static byte[] PublicKey()
    {
        byte[] raw;
        try { raw = Convert.FromBase64String(PublicKeyText); }
        catch (FormatException) { throw new SafeError("ROVUNET_FREE_UNVERIFIED"); }
        return raw.Length switch
        {
            32 => raw,
            44 when raw.AsSpan(0, SpkiPrefix.Length).SequenceEqual(SpkiPrefix) => raw[SpkiPrefix.Length..],
            _ => throw new SafeError("ROVUNET_FREE_UNVERIFIED")
        };
    }

    static byte[] AesKey()
    {
        try
        {
            byte[] key = Convert.FromBase64String(Pick(OverrideAesKey, DebugSecrets.Value.Aes, Metadata("RovunetFreeAesKey")));
            return key.Length == 32 ? key : throw new SafeError("ROVUNET_FREE_UNVERIFIED");
        }
        catch (FormatException) { throw new SafeError("ROVUNET_FREE_UNVERIFIED"); }
    }

    // ---------------------------------------------------------------- addresses

    internal static string CatalogAddress(string value) => RequireAddress(value, CatalogPath);

    internal static string ConfigAddress(string value) => RequireAddress(value, ConfigPath);

    static string RequireAddress(string value, Regex allowed)
    {
        if (!Uri.TryCreate(value.Trim(), UriKind.Absolute, out var uri) ||
            uri.Scheme != "https" || !string.Equals(uri.Authority, "raw.githubusercontent.com", StringComparison.Ordinal) ||
            uri.Query.Length != 0 || uri.Fragment.Length != 0 || !allowed.IsMatch(uri.AbsolutePath))
            throw new SafeError("ROVUNET_FREE_UNVERIFIED");
        return uri.AbsoluteUri;
    }

    // ------------------------------------------------------------------ entries

    internal sealed record Entry(string Id, string DonationId, string CreatedAt, string? ExpiresAt,
        DateTimeOffset? Expires, string KeyId, string Path, string Sha256, long? Used=null, DateTimeOffset? Sample=null);
    internal const long QuotaBytes=(long)QuotaGiB<<30;
    static void Unique(JsonElement o){
        var keys=new HashSet<string>(StringComparer.Ordinal);
        if(o.ValueKind!=JsonValueKind.Object||o.EnumerateObject().Any(f=>!keys.Add(f.Name)))
            throw new SafeError("ROVUNET_FREE_UNVERIFIED");
    }

    // -------------------------------------------------------------------- fetch

    // Debug-only seam: receives "<id prefix>:<stage>" per catalog entry so the
    // live harness can say why a config was skipped. Never carries a link, key,
    // hash or plaintext, and the shipped application leaves it unset.
    internal static Action<string>? Trace = null;

    internal static async Task<SubscriptionClient.Payload> Fetch(
        Func<Uri,CancellationToken,int,Task<SubscriptionClient.Payload>> fetch,
        CancellationToken cancellation, int proxyPort)
    {
        if (!Enabled) throw new SafeError("ROVUNET_FREE_UNAVAILABLE");
        var key = PublicKey();
        var aes = AesKey();
        string origin = CatalogAddress(Url);

        var payload = await fetch(SubscriptionUrls.Validate(origin), cancellation, proxyPort);
        var detached = await fetch(SubscriptionUrls.Validate(origin.Replace("catalog.json", "catalog.sig", StringComparison.Ordinal)), cancellation, proxyPort);
        if (payload.CrossOrigin||detached.CrossOrigin||Encoding.UTF8.GetByteCount(payload.Body) > MaxCatalogBytes || !payload.Body.EndsWith('\n'))
            throw new SafeError("ROVUNET_FREE_UNVERIFIED");

        byte[] body = Encoding.UTF8.GetBytes(payload.Body);
        byte[] signature;
        try { signature = Convert.FromBase64String(detached.Body.Trim()); }
        catch (FormatException) { throw new SafeError("ROVUNET_FREE_UNVERIFIED"); }
        if (signature.Length != 64) throw new SafeError("ROVUNET_FREE_UNVERIFIED");
        var verifier = new Ed25519Signer();
        verifier.Init(false, new Ed25519PublicKeyParameters(key, 0));
        verifier.BlockUpdate(body, 0, body.Length);
        if (!verifier.VerifySignature(signature)) throw new SafeError("ROVUNET_FREE_UNVERIFIED");

        // Never retire an entire dated group on the sole evidence of a faulty device clock.
        var now=payload.Date??SignedGeneration(payload.Body);
        if(payload.Date==null&&now>DateTimeOffset.UtcNow.AddMinutes(5))throw new SafeError("ROVUNET_FREE_UNVERIFIED");
        var (entries,generation) = ParseCatalog(payload.Body,now);
        if(payload.Date==null&&entries.Any(item=>item.Expires.HasValue))
            throw new SafeError("ROVUNET_FREE_UNVERIFIED");
        string baseAddress = origin[..(origin.LastIndexOf('/') + 1)];
        // Only signed catalog membership authorizes removal.

        var links = new List<(Entry Entry, string Link)>();
        var exhausted=entries.Where(e=>e.Used==QuotaBytes).Select(e=>e.DonationId).ToHashSet();
        var expired=entries.Where(e=>e.Expires<=now).Select(e=>e.DonationId).ToHashSet();
        string pinnedKeyId = KeyIdText;
        void Report(Entry entry, string stage) => Trace?.Invoke(entry.Id[..8] + ":" + stage);
        foreach (var entry in entries)
        {
            cancellation.ThrowIfCancellationRequested();
            if (pinnedKeyId.Length > 0 && !string.Equals(entry.KeyId, pinnedKeyId, StringComparison.Ordinal)) { Report(entry, "key-id"); throw new SafeError("ROVUNET_FREE_UNVERIFIED"); }
            if(exhausted.Contains(entry.DonationId)||expired.Contains(entry.DonationId))continue;
            string address;
            try { address = ConfigAddress(baseAddress + entry.Path); }
            catch (SafeError) { Report(entry, "address"); throw; }
            SubscriptionClient.Payload envelope;
            try { envelope = await fetch(SubscriptionUrls.Validate(address), cancellation, proxyPort); }
            catch (SafeError) { Report(entry, "fetch"); throw; }
            catch (HttpRequestException) { Report(entry, "fetch"); throw; }
            if(envelope.CrossOrigin)throw new SafeError("ROVUNET_FREE_UNVERIFIED");
            string stage = TryDecrypt(envelope.Body, entry, aes, out string? link,now);
            Report(entry, stage.Length == 0 ? "ok" : stage);
            if (link == null) throw new SafeError("ROVUNET_FREE_UNVERIFIED");
            links.Add((entry,link));
        }
        // An authenticated, completely processed empty response can retire an existing collection.
        // Every item in one donation group shares a single 50 GiB budget, so the
        // contract picks a random healthy group first and a random config inside
        // it; six paths of one donor must never look like six independent donors.
        var ordered = links
            .GroupBy(item => item.Entry.DonationId, StringComparer.Ordinal)
            .OrderBy(_ => Random.Shared.Next())
            .SelectMany(group => group.OrderBy(_ => Random.Shared.Next()))
            .ToList();
        return new(string.Join('\n', ordered.Select(item=>item.Link)), payload.Date, ""){
            FreeItems=ordered.Select(i=>new DonationItem(i.Entry.Id,i.Entry.DonationId,i.Entry.Expires,i.Entry.Used,i.Entry.Sample,ParseTime(i.Entry.CreatedAt))).ToArray(),
            FreeExpired=expired.Count>0,FreeExhausted=exhausted.Count>0,
            FreeGeneratedAt=generation,FreeCatalogDigest=Convert.ToHexString(SHA256.HashData(body))
        };
    }

    static DateTimeOffset SignedGeneration(string body)
    {
        using var document=JsonDocument.Parse(body);
        return ParseTime(document.RootElement.GetProperty("generated_at").GetString());
    }

    internal static void VerifyGeneration(DateTimeOffset next,string digest,DateTimeOffset? previous,string previousDigest)
    {
        if(digest.Length!=64||previous is {} old&&(next<old||(next==old&&digest!=previousDigest)))
            throw new SafeError("ROVUNET_FREE_UNVERIFIED");
    }

    // -------------------------------------------------------------- verification

    // A legacy publisher used its Persian calendar only for generated_at.
    // Interpret it *after* verifying the original signed bytes. Limit this to
    // old timed, unmetered lists corroborated by their Gregorian creation
    // times and the authenticated HTTP clock. No envelope/AAD conversion.
    static DateTimeOffset LegacyGeneration(DateTimeOffset raw)
    {
        if(raw.Offset!=TimeSpan.Zero)throw new SafeError("ROVUNET_FREE_UNVERIFIED");
        try{
            var date=new PersianCalendar().ToDateTime(raw.Year,raw.Month,raw.Day,0,0,0,0);
            return new DateTimeOffset(date,TimeSpan.Zero).Add(raw.TimeOfDay);
        }catch(ArgumentOutOfRangeException){throw new SafeError("ROVUNET_FREE_UNVERIFIED");}
    }

    static (List<Entry> Items,DateTimeOffset Generated) ParseCatalog(string catalogJson, DateTimeOffset now)
    {
        using var document = JsonDocument.Parse(catalogJson);
        var root = document.RootElement;Unique(root);
        if (root.ValueKind != JsonValueKind.Object || root.GetProperty("version").GetInt32() != 2)
            throw new SafeError("ROVUNET_FREE_UNVERIFIED");
        var generated = ParseTime(root.GetProperty("generated_at").GetString());
        bool legacy=generated.Year is >=1400 and <1500;
        if(legacy)generated=LegacyGeneration(generated);
        if (generated.Year<2000||generated > now.AddMinutes(5)) throw new SafeError("ROVUNET_FREE_UNVERIFIED");
        var entriesJson = root.GetProperty("entries");
        if (entriesJson.ValueKind != JsonValueKind.Array || entriesJson.GetArrayLength() > 500)
            throw new SafeError("ROVUNET_FREE_UNVERIFIED");

        if(root.TryGetProperty("count",out var count)&&count.GetInt32()!=entriesJson.GetArrayLength()||
            root.TryGetProperty("next",out var next)&&next.ValueKind!=JsonValueKind.Null||
            root.TryGetProperty("has_more",out var more)&&more.GetBoolean()||
            root.TryGetProperty("pages",out var pages)&&pages.GetInt32()!=1)
            throw new SafeError("ROVUNET_FREE_UNVERIFIED");
        var entries = new List<Entry>(entriesJson.GetArrayLength());
        var seen = new HashSet<string>(StringComparer.Ordinal);
        string last = "";
        foreach (var node in entriesJson.EnumerateArray())
        {
            Unique(node);
            var entry = ParseEntry(node);
            if(entry.Sample>generated.AddMinutes(5)||ParseTime(entry.CreatedAt)>generated.AddMinutes(5))throw new SafeError("ROVUNET_FREE_UNVERIFIED");
            // The contract sorts entries by ID; a reorder is treated as tampering.
            if (entries.Count > 0 && string.CompareOrdinal(entry.Id, last) <= 0)
                throw new SafeError("ROVUNET_FREE_UNVERIFIED");
            last = entry.Id;
            if (!seen.Add(entry.Id)) throw new SafeError("ROVUNET_FREE_UNVERIFIED");
            entries.Add(entry);
        }
        if(entries.GroupBy(e=>e.DonationId).Any(g=>g.Select(e=>(e.CreatedAt,e.ExpiresAt,e.Used,e.Sample)).Distinct().Count()!=1))
            throw new SafeError("ROVUNET_FREE_UNVERIFIED");
        if(legacy&&(entries.Count==0||entries.Any(e=>!e.Expires.HasValue||e.Sample.HasValue)||
            generated-entries.Max(e=>ParseTime(e.CreatedAt))>TimeSpan.FromHours(1)))
            throw new SafeError("ROVUNET_FREE_UNVERIFIED");
        return (entries,generated);
    }

    static Entry ParseEntry(JsonElement node)
    {
        string id = node.GetProperty("id").GetString() ?? "";
        string donation = node.GetProperty("donation_id").GetString() ?? "";
        string keyId = node.GetProperty("key_id").GetString() ?? "";
        string created = node.GetProperty("created_at").GetString() ?? "";
        string? expires = node.GetProperty("expires_at").GetString();
        if (!IdPattern.IsMatch(id) || !IdPattern.IsMatch(donation) || !KeyIdPattern.IsMatch(keyId))
            throw new SafeError("ROVUNET_FREE_UNVERIFIED");
        if (node.GetProperty("quota_gib").GetInt32() != QuotaGiB) throw new SafeError("ROVUNET_FREE_UNVERIFIED");
        var createdAt = ParseTime(created);
        DateTimeOffset? expiresAt = expires is null ? null : ParseTime(expires);
        if (expiresAt is { } end && end - createdAt != TimeSpan.FromDays(30)) throw new SafeError("ROVUNET_FREE_UNVERIFIED");
        if (node.GetProperty("path").GetString() != "configs/" + id + ".json")
            throw new SafeError("ROVUNET_FREE_UNVERIFIED");
        string sha = node.GetProperty("sha256").GetString() ?? "";
        if (sha.Length != 64 || !sha.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f'))
            throw new SafeError("ROVUNET_FREE_UNVERIFIED");
        long? used=null;DateTimeOffset? sample=null;
        if(node.TryGetProperty("used_bytes",out var raw)||node.TryGetProperty("usage_at",out _)){
            if(raw.ValueKind!=JsonValueKind.Number||!raw.TryGetInt64(out long value)||value is <0 or >QuotaBytes||
                !node.TryGetProperty("usage_at",out var stamp))throw new SafeError("ROVUNET_FREE_UNVERIFIED");
            used=value;sample=ParseTime(stamp.GetString());
            if(sample<createdAt)throw new SafeError("ROVUNET_FREE_UNVERIFIED");
        }
        return new(id, donation, created, expires, expiresAt, keyId, "configs/" + id + ".json", sha,used,sample);
    }

    static DateTimeOffset ParseTime(string? raw) =>
        raw!=null && Regex.IsMatch(raw,@"\A[0-9]{4}-[0-9]{2}-[0-9]{2}T[0-9]{2}:[0-9]{2}:[0-9]{2}(?:\.[0-9]{1,9})?(?:Z|[+-][0-9]{2}:[0-9]{2})\z") && DateTimeOffset.TryParse(raw, CultureInfo.InvariantCulture,
            DateTimeStyles.RoundtripKind | DateTimeStyles.AssumeUniversal, out var parsed)
            ? parsed.ToUniversalTime()
            : throw new SafeError("ROVUNET_FREE_UNVERIFIED");

    internal static string Decrypt(string envelopeJson, Entry entry, byte[] aesKey, DateTimeOffset? now = null)
    {
        string stage = TryDecrypt(envelopeJson, entry, aesKey, out string? link, now);
        if (stage.Length > 0)
            throw new SafeError(stage == "expired" ? "ROVUNET_FREE_EXPIRED" : "ROVUNET_FREE_UNVERIFIED");
        return link!;
    }

    /// <summary>
    /// Same checks as <see cref="Decrypt"/>, but reports which stage refused the
    /// envelope instead of varying only by error code. The stage names carry no
    /// key, hash or plaintext material, so a debug run can say whether a catalog
    /// failed on its hash, its metadata, the GCM tag or the inner id.
    /// </summary>
    internal static string TryDecrypt(string envelopeJson, Entry entry, byte[] aesKey, out string? link,
        DateTimeOffset? now = null)
    {
        link = null;
        if (aesKey.Length != 32) return "key";
        if (entry.Expires is { } deadline && deadline <= (now ?? DateTimeOffset.UtcNow)) return "expired";
        byte[] raw = Encoding.UTF8.GetBytes(envelopeJson);
        if (raw.Length is < 1 or > MaxEnvelopeBytes) return "size";
        // The signed hash covers the exact ciphertext-file bytes.
        if (!string.Equals(Convert.ToHexString(SHA256.HashData(raw)).ToLowerInvariant(), entry.Sha256, StringComparison.Ordinal))
            return "hash";

        using var document = JsonDocument.Parse(envelopeJson);
        var env = document.RootElement;Unique(env);
        if (env.GetProperty("version").GetInt32() != 2) return "meta";
        if (env.GetProperty("algorithm").GetString() != "AES-256-GCM") return "meta";
        if (env.GetProperty("id").GetString() != entry.Id ||
            env.GetProperty("donation_id").GetString() != entry.DonationId ||
            env.GetProperty("created_at").GetString() != entry.CreatedAt ||
            env.GetProperty("expires_at").GetString() != entry.ExpiresAt ||
            env.GetProperty("key_id").GetString() != entry.KeyId ||
            env.GetProperty("quota_gib").GetInt32() != QuotaGiB)
            return "meta";

        byte[] nonce, ciphertext;
        try
        {
            nonce = Convert.FromBase64String(env.GetProperty("nonce").GetString() ?? "");
            ciphertext = Convert.FromBase64String(env.GetProperty("ciphertext").GetString() ?? "");
        }
        catch (FormatException) { return "encoding"; }
        if (nonce.Length != 12 || ciphertext.Length < 17) return "encoding";

        byte[] aad = Encoding.UTF8.GetBytes(
            $"rovunet-free-v2|{entry.Id}|{entry.DonationId}|{entry.CreatedAt}|{entry.ExpiresAt ?? ""}|{entry.KeyId}");
        byte[] plain = new byte[ciphertext.Length - 16];
        try
        {
            using var gcm = new AesGcm(aesKey, 16);
            gcm.Decrypt(nonce, ciphertext.AsSpan(0, ciphertext.Length - 16), ciphertext.AsSpan(ciphertext.Length - 16), plain, aad);
        }
        catch (CryptographicException) { return "auth"; }

        using var item = JsonDocument.Parse(plain);Unique(item.RootElement);
        // The plaintext carries the original panel item id next to the link; it is
        // deliberately not the random envelope id, so only its shape is checked.
        if (item.RootElement.GetProperty("id").GetString() is not { Length: >= 1 and <= 200 })
            return "inner-id";
        string value = item.RootElement.GetProperty("link").GetString() ?? "";
        if (value.Length is < 1 or > 65536 || value.Contains('\n') || value.Contains('\r'))
            return "link";
        link = value;
        return "";
    }
}
