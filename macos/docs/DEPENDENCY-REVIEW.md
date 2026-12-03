# Dependency review — 2026-11-12

The pinned Xray 26.10.31 is newer than the patched version stated in
[GHSA-5wf9-h793-w73c](https://github.com/XTLS/Xray-core/security/advisories/GHSA-5wf9-h793-w73c).
This is a version comparison, not a new exploit test.

Bundled libcrypto strings are 3.5.9 (ARM64) and 3.5.8 (Intel). The legacy Intel
pin incorrectly said 3.5.9; verified archive members and binary strings corrected
that provenance without replacing library bytes. The
[OpenSSL advisory of November 10](https://openssl-library.org/news/secadv/20261110.txt)
reports low-severity issues with fixes in source and releases planned for
December 1. Pinned Slipstream uses picoquic/picotls; binary imports show no native
OpenSSL QUIC constructor, CMS encryption or GCM-SIV selection. This suggests the
listed features are not used by this integration; it is not proof that the
libraries are vulnerability-free. Library upgrade and native compatibility
validation remain open. No fully patched-library claim is made.

The native-extension preparation now verifies the actual embedded OpenSSL version
against its pin, preventing another metadata-only version claim. All eleven
native engines and six dependencies remain the prior same-architecture bytes;
current development-signing/package checks verify them independently.

Official source for the Slipstream dependency inference:
[the pinned build adapter](https://github.com/Mygod/slipstream-rust/blob/c7b265c11dd13d6dfd601bc81d54d61ee9bdde23/crates/slipstream-ffi/build.rs).
