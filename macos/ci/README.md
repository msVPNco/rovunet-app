# Native validation workflow, prepared but not activated

`macos-native.yml` is an executable GitHub Actions workflow template kept inside
the authorized Mac subtree. It has not been copied to repository-root workflows,
pushed or dispatched. GitHub remains read-only for this development task.
The exact reviewed source must include the pinned Windows reference tree; do
not run it against a newer main that merely contains Mac landing-page docs.

The official runner-image table was checked on 2026-11-12:
`macos-15` is ARM64 and `macos-15-intel` is x64. Neither uses a moving Latest
label. Action commits are pinned to the official release tag objects retrieved
on that date. The workflow builds both native architectures and runs fixture
suites; it never installs a root service or publishes a release.

Even a passing run would not establish physical-device Installer, login-Keychain
consent, Gatekeeper, native tray behavior, sleep/wake or privileged TUN routing.
Those remain separate target-Mac acceptance gates. No CI result is claimed now.

Sources: [runner labels](https://github.com/actions/runner-images),
[checkout](https://github.com/actions/checkout/releases/tag/v7.0.1),
[.NET setup](https://github.com/actions/setup-dotnet/releases/tag/v6.1.0),
[Go setup](https://github.com/actions/setup-go/releases/tag/v7.0.0),
[artifact upload](https://github.com/actions/upload-artifact/releases/tag/v7.0.2).
