# Android code71 experimental integration

Published baseline: v0.3.0-alpha23.8-code70 / dd0ee37a97008d5808c3c66669d3855be9d15e8d.
The snapshot lacks build tooling. Restored Android-only CI/native/veyra/quality test scripts from the owner's previously saved Rovunet-Android-alpha23.2-code59-source-review.zip; the eight SHA-256 source entries in the code70 AWG and Xray receipts were independently matched before restoration. Other restored build scripts are older provenance and require fresh CI validation. No application Kotlin/resources/schema were replaced with the older archive. The new AWG receipt includes main.go and cannot accept old code70 auxiliary binaries. Native tool build and regression tests remain required; no release or signing operation authorized here.

The prior code47 branch was an isolated proof on the old main history, not an update to code70. It is not a distributable upgrade. This branch is based directly on the published Android commit. The user-facing screen layout is unchanged; only the existing protocol label and editor routing apply to the new protocol.

TrustTunnel H2/H3: panel-specific URI, per-account username/password, TLS verification, explicitly parsed QUIC selector, and existing native isolated engine. H3 is classified as UDP; until a standalone authenticated handshake test is available, a fast TCP probe cannot certify it. Full proxy relay is exercised by native TCP/UDP loopback tests and Android device endpoint startup/cleanup.

Restored the git mode of 31 vendored HEV symlinks after comparing each blob SHA with the prior source tree; no native contents changed. The restored JVM runner includes the code70 country, fast-probe and summary tests.

The recovered Slipstream build script explicitly pins 60a5e38c7414b35e4c2fddf8d4d89a4341470c6a; restored that exact gitlink. The HEV symlinks and module Git links had been flattened/omitted by the earlier snapshot. The TLS patchers now make only copied module directories writable; certificate verification logic and module cache are unchanged. Rebuilt source receipts must match the modified patchers.
