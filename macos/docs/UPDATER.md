# Mac check and download contract

The About action opens an in-app updater. Public GitHub release metadata is
read from `msVPNco/rovunet-app`; repository-wide Latest is not used. Only newer,
non-draft `macos-v` semantic versions in the selected stable/Beta channel count.
The matching ARM64/Intel PKG and minimum macOS version are checked separately.

Each future release offered by this updater must contain `UPDATE-MANIFEST.json`:

```json
{
  "schemaVersion": 1,
  "publisher": "msVPNco/rovunet-app",
  "version": "0.1.7-beta.1",
  "artifacts": [
    {
      "rid": "osx-arm64",
      "minimumMacOS": "15.0",
      "fileName": "Rovunet-macOS-0.1.7-beta.1-AppleSilicon-arm64.pkg",
      "size": 123456,
      "sha256": "REPLACE_WITH_ACTUAL_LOWERCASE_SHA256"
    }
  ]
}
```

The delivery process generates actual sizes/hashes for both architectures;
example values above must never be shipped as a real manifest. Manifest and
installer asset digests must also be present in GitHub's HTTPS release response.
Duplicate fields/assets, unknown manifest policy, foreign publisher, mismatched
filename/RID, downgrade, unknown architecture, oversized input, unsafe redirect,
unsupported OS and incomplete/hash-mismatched downloads are rejected.
Missing verification information is an actionable error, not a claim that the
app is current. The existing 0.1.6 release predates this manifest contract.

All metadata, manifest and binary requests explicitly use the active local HTTP
proxy when Rovunet is connected, including local-only proxy mode. Destination
hostnames travel in HTTPS CONNECT. No certificate validation is disabled. If
the connection is off and the system route reaches GitHub, direct download is
allowed. A route change cancels/restarts the operation with bounded retries;
data from different routes/files is never blindly appended. A broken active
proxy is reported without switching to direct while it is still active.

Files are written to a unique partial sibling and promoted only after exact
size and SHA-256 validation. Failure/cancellation preserves an existing target.
The native file picker chooses where to save; no downloaded executable is run.
The UI reports version/channel, size/progress, route, cancellation and retry.

HTTPS repository identity and hashes protect download integrity. They do not
replace Developer ID, notarization or an independently signed update feed.
This is deliberately a check-and-download feature, not automatic installation.
Future publisher-key rotation/revocation, signed-feed rollback and installation
must have a separate reviewed trust/migration contract before being enabled.

Primary API reference: [GitHub release assets](https://docs.github.com/en/rest/releases/assets).
