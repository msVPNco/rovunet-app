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
///   revoked.json      item/donation IDs excluded early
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
    internal const int MaxRevokedBytes = 64 * 1024;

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
            uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0 ||
            !string.Equals(uri.AbsoluteUri, value.Trim(), StringComparison.Ordinal) || !allowed.IsMatch(uri.AbsolutePath))
            throw new SafeError("ROVUNET_FREE_UNVERIFIED");
        return uri.AbsoluteUri;
    }

    // ------------------------------------------------------------------ entries

    internal sealed record Entry(string Id, string DonationId, string CreatedAt, string? ExpiresAt,
        DateTimeOffset? Expires, string KeyId, string Path, string Sha256,
        int LimitGiB = QuotaGiB, long? UsedBytes = null, DateTimeOffset? UsageAt = null)
    {
        public bool Exhausted => UsedBytes >= ((long)LimitGiB << 30);
    }

    // -------------------------------------------------------------------- fetch

    // Debug-only seam: receives "<id prefix>:<stage>" per catalog entry so the
    // live harness can say why a config was skipped. Never carries a link, key,
    // hash or plaintext, and the shipped application leaves it unset.
    internal static Action<string>? Trace = null;

    internal static async Task<SubscriptionClient.Payload> Fetch(
        Func<Uri,CancellationToken,int,Task<SubscriptionClient.Payload>> fetch,
        CancellationToken cancellation, int proxyPort, FreeCatalogCheckpoint? previous = null)
    {
        if (!Enabled) throw new SafeError("ROVUNET_FREE_UNAVAILABLE");
        var key = PublicKey();
        var aes = AesKey();
        string origin = CatalogAddress(Url);

        var payload = await fetch(SubscriptionUrls.Validate(origin), cancellation, proxyPort);
        var detached = await fetch(SubscriptionUrls.Validate(CatalogAddress(origin[..(origin.Length - "catalog.json".Length)] + "catalog.sig")), cancellation, proxyPort);
        byte[] body = Encoding.UTF8.GetBytes(payload.Body);
        if (body.Length > MaxCatalogBytes || !payload.Body.EndsWith('\n') || Encoding.UTF8.GetByteCount(detached.Body) > 4096)
            throw new SafeError("ROVUNET_FREE_UNVERIFIED");
        byte[] signature;
        try { signature = Convert.FromBase64String(detached.Body.Trim()); }
        catch (FormatException) { throw new SafeError("ROVUNET_FREE_UNVERIFIED"); }
        if (signature.Length != 64) throw new SafeError("ROVUNET_FREE_UNVERIFIED");
        var verifier = new Ed25519Signer();
        verifier.Init(false, new Ed25519PublicKeyParameters(key, 0));
        verifier.BlockUpdate(body, 0, body.Length);
        if (!verifier.VerifySignature(signature)) throw new SafeError("ROVUNET_FREE_UNVERIFIED");

        var now = DateTimeOffset.UtcNow;
        var entries = ParseCatalog(payload.Body, now, out var generated);
        var checkpoint = FreeCatalogCheckpoint.RequireFresh(previous,
            VerifiedCheckpoint22(generated, Convert.ToHexString(SHA256.HashData(body)).ToLowerInvariant(), now));
        if (entries.Any(e => e.UsageAt > checkpoint.GeneratedAt.AddMinutes(5)))
            throw new SafeError("ROVUNET_FREE_UNVERIFIED");
        string baseAddress = origin[..(origin.LastIndexOf('/') + 1)];
        var revoked = await FetchRevoked(fetch, baseAddress, cancellation, proxyPort);

        var links = new List<(string Group, string Link, Entry Item)>();
        string pinnedKeyId = KeyIdText;
        void Report(Entry entry, string stage) => Trace?.Invoke(entry.Id[..8] + ":" + stage);
        foreach (var entry in entries)
        {
            cancellation.ThrowIfCancellationRequested();
            if (entry.Expires is { } deadline && deadline <= DateTimeOffset.UtcNow) { Report(entry, "expired"); continue; }
            // Usage must be confirmed by the publisher and inside this signed
            // catalog. A local byte count cannot measure a shared donation.
            if (entry.Exhausted) { Report(entry, "exhausted"); continue; }
            if (revoked.Contains(entry.Id) || revoked.Contains(entry.DonationId)) { Report(entry, "revoked"); continue; }
            if (pinnedKeyId.Length > 0 && !string.Equals(entry.KeyId, pinnedKeyId, StringComparison.Ordinal)) { Report(entry, "key-id"); throw new SafeError("ROVUNET_FREE_UNVERIFIED"); }
            string address;
            try { address = ConfigAddress(baseAddress + entry.Path); }
            catch (SafeError) { Report(entry, "address"); throw; }
            SubscriptionClient.Payload envelope;
            try { envelope = await fetch(SubscriptionUrls.Validate(address), cancellation, proxyPort); }
            catch (SafeError) { Report(entry, "fetch"); throw; }
            catch (HttpRequestException) { Report(entry, "fetch"); throw; }
            string stage = TryDecrypt(envelope.Body, entry, aes, out string? link);
            Report(entry, stage.Length == 0 ? "ok" : stage);
            if (link == null) throw new SafeError("ROVUNET_FREE_UNVERIFIED");
            links.Add((entry.DonationId, link, entry));
        }
        // An authenticated, completely processed empty response can retire an existing collection.
        // Every item in one donation group shares one signed allowance, so the
        // contract picks a random healthy group first and a random config inside
        // it; six paths of one donor must never look like six independent donors.
        var ordered = links
            .GroupBy(item => item.Group, StringComparer.Ordinal)
            .OrderBy(_ => Random.Shared.Next())
            .SelectMany(group => group.OrderBy(_ => Random.Shared.Next()))
            .ToList();
        return new(string.Join('\n', ordered.Select(item=>item.Link)), payload.Date, "") {
            OfficialFreeCheckpoint = checkpoint,
            FreeMembers = ordered.Select(item=>new SubscriptionClient.FreeMember(item.Item.Id,item.Group,item.Item.Expires,item.Item.LimitGiB,item.Item.UsedBytes,item.Item.UsageAt)).ToArray()
        };
    }

    static async Task<HashSet<string>> FetchRevoked(
        Func<Uri,CancellationToken,int,Task<SubscriptionClient.Payload>> fetch,
        string baseAddress, CancellationToken cancellation, int proxyPort)
    {
        try
        {
            var document = await fetch(SubscriptionUrls.Validate(CatalogAddress(baseAddress + "revoked.json")), cancellation, proxyPort);
            if (Encoding.UTF8.GetByteCount(document.Body) > MaxRevokedBytes) throw new SafeError("ROVUNET_FREE_UNVERIFIED");
            using var json = JsonDocument.Parse(document.Body);
            if (json.RootElement.ValueKind != JsonValueKind.Array) throw new SafeError("ROVUNET_FREE_UNVERIFIED");
            var set = new HashSet<string>(StringComparer.Ordinal);
            foreach (var item in json.RootElement.EnumerateArray())
            {
                string id = item.GetString() ?? "";
                if (!IdPattern.IsMatch(id)) throw new SafeError("ROVUNET_FREE_UNVERIFIED");
                set.Add(id);
            }
            return set;
        }
        catch (JsonException) { throw new SafeError("ROVUNET_FREE_UNVERIFIED"); }
    }

    // -------------------------------------------------------------- verification

    // The verified Dec 3 rotation used Persian calendar digits in generated_at.
    // Normalize only this exact signed document for freshness comparisons. Never
    // change the signed bytes, entry lifetimes or the stored digest.
    internal static FreeCatalogCheckpoint VerifiedCheckpoint22(DateTimeOffset generated, string digest, DateTimeOffset now)
    {
        if (digest == "35393c0afcba20a0dae846ffab7aab7279bc9badaecc69bd6e7cdc0302169284" &&
            generated == new DateTimeOffset(1405, 9, 12, 10, 58, 53, TimeSpan.Zero))
            generated = new DateTimeOffset(2026, 12, 3, 10, 58, 53, TimeSpan.Zero);
        if (generated > now.AddMinutes(5)) throw new SafeError("ROVUNET_FREE_UNVERIFIED");
        return new(generated, digest);
    }

    internal static List<Entry> ParseCatalog(string catalogJson, DateTimeOffset now) => ParseCatalog(catalogJson, now, out _);

    static List<Entry> ParseCatalog(string catalogJson, DateTimeOffset now, out DateTimeOffset generated)
    {
        using var document = JsonDocument.Parse(catalogJson);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object || root.GetProperty("version").GetInt32() != 2)
            throw new SafeError("ROVUNET_FREE_UNVERIFIED");
        generated = ParseTime(root.GetProperty("generated_at").GetString());
        if (generated > now.AddMinutes(5)) throw new SafeError("ROVUNET_FREE_UNVERIFIED");
        var entriesJson = root.GetProperty("entries");
        if (entriesJson.ValueKind != JsonValueKind.Array || entriesJson.GetArrayLength() > 500)
            throw new SafeError("ROVUNET_FREE_UNVERIFIED");

        var entries = new List<Entry>(entriesJson.GetArrayLength());
        var seen = new HashSet<string>(StringComparer.Ordinal);
        string last = "";
        foreach (var node in entriesJson.EnumerateArray())
        {
            var entry = ParseEntry(node);
            // The contract sorts entries by ID; a reorder is treated as tampering.
            if (entries.Count > 0 && string.CompareOrdinal(entry.Id, last) <= 0)
                throw new SafeError("ROVUNET_FREE_UNVERIFIED");
            last = entry.Id;
            if (!seen.Add(entry.Id)) throw new SafeError("ROVUNET_FREE_UNVERIFIED");
            entries.Add(entry);
        }
        foreach (var group in entries.GroupBy(x => x.DonationId, StringComparer.Ordinal))
            if (group.Select(e => (e.LimitGiB, e.UsedBytes, e.UsageAt, e.Expires, e.CreatedAt)).Distinct().Skip(1).Any())
                throw new SafeError("ROVUNET_FREE_UNVERIFIED");
        return entries;
    }

    static Entry ParseEntry(JsonElement node)
    {
        string id = node.GetProperty("id").GetString() ?? "";
        string donation = node.GetProperty("donation_id").GetString() ?? "";
        string keyId = node.GetProperty("key_id").GetString() ?? "";
        string created = node.GetProperty("created_at").GetString() ?? "";
        if (!node.TryGetProperty("expires_at", out var expiry) ||
            expiry.ValueKind is not (JsonValueKind.String or JsonValueKind.Null))
            throw new SafeError("ROVUNET_FREE_UNVERIFIED");
        string? expires = expiry.GetString();
        if (!IdPattern.IsMatch(id) || !IdPattern.IsMatch(donation) || !KeyIdPattern.IsMatch(keyId))
            throw new SafeError("ROVUNET_FREE_UNVERIFIED");
        if (node.EnumerateObject().GroupBy(p => p.Name, StringComparer.Ordinal).Any(g => g.Count() > 1) ||
            !node.TryGetProperty("quota_gib", out var limit) || limit.ValueKind != JsonValueKind.Number ||
            !limit.TryGetInt32(out int quota) || quota != QuotaGiB)
            throw new SafeError("ROVUNET_FREE_UNVERIFIED");
        long? used = null;
        DateTimeOffset? usageAt = null;
        bool hasUsed = node.TryGetProperty("used_bytes", out var usage);
        if (hasUsed != node.TryGetProperty("usage_at", out var stamp))
            throw new SafeError("ROVUNET_FREE_UNVERIFIED");
        if (hasUsed)
        {
            if (usage.ValueKind != JsonValueKind.Number || !usage.TryGetInt64(out long confirmed) ||
                confirmed < 0 || confirmed > ((long)quota << 30) || stamp.ValueKind != JsonValueKind.String)
                throw new SafeError("ROVUNET_FREE_UNVERIFIED");
            usageAt = ParseTime(stamp.GetString());
            if (usageAt < ParseTime(created) || usageAt > DateTimeOffset.UtcNow.AddMinutes(5))
                throw new SafeError("ROVUNET_FREE_UNVERIFIED");
            used = confirmed;
        }
        if (node.TryGetProperty("status", out var state) &&
            (state.ValueKind != JsonValueKind.String ||
             state.GetString() != (used >= ((long)quota << 30) ? "exhausted" : "active")))
            throw new SafeError("ROVUNET_FREE_UNVERIFIED");
        var createdAt = ParseTime(created);
        DateTimeOffset? expiresAt = expires is null ? null : ParseTime(expires);
        if (createdAt > DateTimeOffset.UtcNow.AddMinutes(5) || expiresAt is { } end && end - createdAt != TimeSpan.FromDays(30)) throw new SafeError("ROVUNET_FREE_UNVERIFIED");
        if (node.GetProperty("path").GetString() != "configs/" + id + ".json")
            throw new SafeError("ROVUNET_FREE_UNVERIFIED");
        string sha = node.GetProperty("sha256").GetString() ?? "";
        if (sha.Length != 64 || !sha.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f'))
            throw new SafeError("ROVUNET_FREE_UNVERIFIED");
        return new(id, donation, created, expires, expiresAt, keyId, "configs/" + id + ".json", sha, quota, used, usageAt);
    }

    static DateTimeOffset ParseTime(string? raw) =>
        !string.IsNullOrEmpty(raw) && raw.Length<=40 &&
        System.Text.RegularExpressions.Regex.IsMatch(raw, @"\A[0-9]{4}-[0-9]{2}-[0-9]{2}T[0-9]{2}:[0-9]{2}:[0-9]{2}(?:\.[0-9]{1,9})?(?:Z|[+-][0-9]{2}:[0-9]{2})\z") &&
        DateTimeOffset.TryParse(raw, CultureInfo.InvariantCulture,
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
        var env = document.RootElement;
        if (env.EnumerateObject().GroupBy(p=>p.Name, StringComparer.Ordinal).Any(g=>g.Count()>1)) return "meta";
        if (env.GetProperty("version").GetInt32() != 2) return "meta";
        if (env.GetProperty("algorithm").GetString() != "AES-256-GCM") return "meta";
        if (env.GetProperty("id").GetString() != entry.Id ||
            env.GetProperty("donation_id").GetString() != entry.DonationId ||
            env.GetProperty("created_at").GetString() != entry.CreatedAt ||
            env.GetProperty("expires_at").GetString() != entry.ExpiresAt ||
            env.GetProperty("key_id").GetString() != entry.KeyId ||
            env.GetProperty("quota_gib").GetInt32() != QuotaGiB || entry.LimitGiB != QuotaGiB)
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

        using var item = JsonDocument.Parse(plain);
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
