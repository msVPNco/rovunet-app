Rovunet macOS 0.2.1 / package build 0.1.7.28 (Apple Silicon).
The C# and native source is unchanged from build 27. BUILD27-SOURCE.txt describes
the matching managed build including its original file version and compile-time
properties supplied by the release environment. Build 28 updates the installer
and bundle build identity. Its managed binaries retain the build 27 file version.

Packaging repair: keep the self-contained osx-arm64 manifest with its .NET
runtime assets and add the BouncyCastle.Cryptography dependency and library
entry from the application build. This directory includes the exact manifest
and bundle Info.plist used by the build 28 Apple Silicon installer. After
staging these in the bundle, seal and sign with the macos packaging scripts.
The original local development installer and bundle identities are preserved.
