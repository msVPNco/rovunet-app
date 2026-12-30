# Notice

Rovunet is a modified version of **SlipNet** (https://github.com/anonvector/SlipNet),
Copyright (C) 2026 Anonvector. It is not affiliated with or endorsed by the
SlipNet project.

Both SlipNet and Rovunet are licensed under the GNU Affero General Public
License v3.0; see [LICENSE](LICENSE).

For compatibility, the Kotlin package (`app.slipnet`), the `slipnet://`,
`slipnet-enc://` and `slipnet-bundle-enc://` config formats and the `slipnet`
CLI binary keep their original names. Rovunet's own formats are `rovunet://`,
`rovunet-enc://` and `rovunet-bundle-enc://`.

Third-party components keep their own licenses, including Xray-core
(MPL-2.0), slipstream-rust, dnstt, NoizDNS, VayDNS, Soar, lyrebird, Tor
components and hev-socks5-tunnel. Their sources are included as submodules
or under their original directories.

AmneziaWG profiles use a constrained Mihomo adapter (GPL-3.0), pinned to
`3f27ef39f8c96bbfbc8b0b9bb10f5c9ef60149d8`. Its adapter, build scripts, notices
and pinned upstream source are included with the release source. See
`app/src/main/assets/licenses/Rovunet-AWG-source.txt` and `Mihomo.txt`.

## OpenVPN 3 core

OpenVPN profiles (`ovpn://`, the panel `ovpnConfigs` array) are carried by the
OpenVPN 3 Core Library from https://github.com/OpenVPN/openvpn3, pinned to
`release/3.11.8`. The core is licensed under AGPL-3.0-only (alternatively
MPL-2.0 with the OpenVPN 3 OpenSSL exception; this build uses the AGPL-3.0
option, matching Rovunet's own license). The unmodified upstream sources are
not vendored here: `tools/native/build-openvpn3.py` downloads the pinned
release, verifies its SHA-256, and compiles it with the Rovunet JNI adapter in
`app/src/main/cpp/openvpn/openvpn_jni.cpp`.

The same library also bundles, compiled into the same shared object:

- mbedTLS 3.6.2 (Apache-2.0), https://github.com/Mbed-TLS/mbedtls — used as the
  TLS/crypto backend instead of OpenSSL;
- LZ4 1.9.4 (BSD-2-Clause), https://github.com/lz4/lz4 — compression frames;
- Asio 1.30.2 (Boost Software License 1.0), https://github.com/chriskohlhoff/asio —
  header-only networking.

See `app/src/main/assets/licenses/OpenVPN3.txt`, `mbedTLS.txt`, `LZ4.txt` and
`Asio.txt` for their license texts. The OpenVPN 3 core is a separate work; the
Rovunet application remains AGPL-3.0 and the complete corresponding source for
both is available in this repository and from the links above.

## Aether WARP

Android uses the unmodified Aether 2.5.0 executable (AGPL-3.0-only) as a
separate process for WARP over MASQUE HTTP/2. The Android package includes
the upstream license and third-party notices under `assets/licenses/aether/`.
`tools/veyra/prepare-aether.py` verifies the archive and executable for each ABI.

Corresponding source and build scripts are available at
https://github.com/CluvexStudio/Aether/tree/v2.5.0.
