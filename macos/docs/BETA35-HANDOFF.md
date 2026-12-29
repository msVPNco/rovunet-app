# macOS release preparation · Beta 35

## Release notes for review

Version 0.2.1-beta.35, build 0.1.7.37, follows 0.2.1-beta.34. No release or tag is part of this review.

- Connect to the panel’s OpenVPN TCP path with the bundled client. Status now waits for an authenticated session. For Kill Switch, the engine pins the actual socket peer and passes it over a private pipe after verification. Certificate renewal can retain the selected path when the source ID, item ID and server identity stay fixed.
- Add and Connect share the bottom status card in compact and wide layouts. The shield opens details.
- Find routes by country name, flag or code. Offline lookup uses the bundled IPFire tables and an already observed TCP peer. Some CDN endpoints and unresolved names have no reliable country.
- See confirmed shared Free usage with the sample time, remaining volume and expiry. Multiple paths share one donation. Automatic selection randomizes healthy donors first, then routes within each donor.
- Review protected removals in Manage collections. Refresh on opening can be switched off per subscription. An incomplete third-party list can only add strictly valid new entries.
- Quick checks, verified transfer, live measurements and direct-server reachability have independent evidence. The monitor reports loss, jitter and spikes. DNS scanner results and connection actions stay scoped to the selected source.
- Window close, quit and shutdown use bounded cleanup. System-wide VPN still needs the matching bundled TUN service.

## Sources and implementation

The macOS base is `960bbbf79849925feaa89318a2c0e769037080f8`. Reference reviews used [Android](https://github.com/msVPNco/rovunet-app/tree/48f2048391f821f79a5b18f1e7dae40131c2e99b), [publisher](https://github.com/msVPNco/rovunet-app/tree/ad6ae69b861e3b74d8c4aea7eff53b60ef657126/free) and [panel](https://github.com/msVPNco/rovunet-panel/tree/3fa382425c7f65dffddc97c73921148f0334d738/internal/handlers). [NexusTun](https://github.com/NexusTun/NexusTun/blob/4e7ffaa2ef32b725553316fe084c2c3b7ca5cee8/src/NexusTun.Core/NexusTunPingService.cs) provided a comparison for separating direct latency, real transfer and per-server completion. No source was imported. [Network and country notes](BETA35-FA.md) cover Hiddify and IPFire.

- Free verifies the exact signed UTF-8 bytes including the final newline, pinned Ed25519 key, entry order, digest, metadata and AES-GCM authentication. Null expiry has an empty AAD component. A dated entry retains the original 30-day window. Older signed clock compatibility is limited to the corroborated historical format. A generation watermark rejects rollback and equal-time replacement. The publisher can suppress unchanged snapshots, so age is reported using the signed sample time. Unsigned revocation data cannot authorize deletion.
- Only a fully processed authenticated list can remove absent Free paths. Expiry or a confirmed terminal state retires all associated routes. Absence alone gives no reason for exhaustion. Protected rows remain encrypted, out of selection. A chain referencing a retired ID stays blocked. Active retirements use the existing stop and recovery path. Background refresh waits for idle. Automatic recovery stops if cleanup was unconfirmed.
- Status v1 and v2 use the corresponding private aliases including Windows forms. A missing feed alone is insufficient. A fresh terminal status must match an already bound account. A partial measurement is a lower bound. Reserved bytes never count as confirmed. No new period is inferred from a changed link. OpenVPN is excluded from Free and finite panel accounts. No public OpenVPN acceptance is claimed.
- Keep transport, state and selection in Core and Platform. Desktop view components use Palette, AccountBlock, FreeUsage, ProbePresentation and Countries. This allows future UI work without changing wire contracts or routing.

## Local verification and limitations

Local .NET 10.0.404 and Go 1.27.5 ran on Apple Silicon. Source checks included 5,867 UI assertions across 16 languages, three themes and four window widths, 86 startup, ownership, country and quota checks, 121 feed checks, 93 status checks and 43 quick-check assertions. Seven Python tests covered installer architecture and MTU persistence. Twelve native unit cases and 160 Darwin packet subtests passed. Both invalid certificate pin and missing bootstrap controls were rejected. See [test commands](TESTING.md). The separate delivery report records the final package verification and digests. Source and package reruns overlap.

The local arm64 candidate rebuilds the four managed assemblies using locked dependencies. It retains the reviewed self-contained .NET 10.0.16 runtime, 12 unchanged engine payloads including the service client from the official arm64 Beta 34 package. The OpenVPN engine is rebuilt separately with a Go overlay. Build-only Free inputs remain local. The baked-in AES key is extractable from a distributed app. Do not publish private build metadata, configurations or raw logs. Intel installer XML coverage is separate from execution on an Intel Mac.

The local packet fixture uses isolated sockets. Physical Wi-Fi changes, sleep, shutdown, an actual login, restoration after a real default-route change with Kill Switch, and Codex session continuity require a separate acceptance session. Verify the upgraded panel only after the owner confirms the deployment. Compare signed Free consumption and end-of-quota removal with Android after restart. Keep live tests distinct from fixtures.

## Deferred release checklist

1. CI for this change is authorized by the owner. Public distribution requires separate review. Record the reviewed tree and recheck all workflows and open PRs first. Hosted jobs use .NET 10.0.403, Go 1.27.3, PowerShell and Python. Keep both macOS 15 jobs, osx-arm64 and osx-x64. The build uses locked NuGet and native dependency pins in scripts/build.ps1. Check every engine digest and notice.
2. Use the authorized macOS workflow dispatch on the reviewed branch, for example `gh workflow run rv-mac-beta34.yml --repo msVPNco/rovunet-app --ref macos/beta34-tun-repair`. The existing macos/beta34-tun-repair branch triggers both jobs on a macOS source push. Verify tree equality and confirm budget for all push-triggered jobs before pushing. No workflow edits are necessary for this handoff.
3. Review both job logs, package checks, helper policy, installed TUN HTTPS and route recovery evidence. Run the additional suites in TESTING.md. Check the proxy test in a graphical Mac context using scripts/check-macos-proxy.sh if the bare process lacks a GUI context. Recheck manual upgrade from Beta 34, sleep, Wi-Fi, Kill Switch, repeated disconnect, service authorization, panel and country coverage on each target.
4. Production signing needs separate authorization and valid Developer ID identities. From macos, `bash scripts/sign-release.sh "$app" "$applicationIdentity" "$out" python3 "$installerIdentity"` regenerates the embedded TUN policy after signing. Rebuild the outer PKG from that app using the reviewed packaging layout. Then use `productsign --sign "$installerIdentity" "$pkg" "$signedPkg"` and `bash scripts/notarize-release.sh "$signedPkg" "$keychainProfile"`. Revalidate the stapled installer, helper and installed path. Hash final files with `shasum -a 256`.
5. Only after owner sign-off, publish matching installers, corresponding source, checksums and test limitations. Test updater discovery on both architectures. Do not mark the Intel build as hardware tested until it actually passes.
