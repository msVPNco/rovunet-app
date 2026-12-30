#!/usr/bin/env python3
"""Stage only the upstream Aether WARP executable and its license for Android."""
import argparse
import hashlib
from pathlib import Path
import tarfile

from fetch_verified import download_verified

VERSION = "2.5.0"
RELEASE = f"https://github.com/CluvexStudio/Aether/releases/download/v{VERSION}"
PAYLOADS = {
    "arm64-v8a": (
        "arm64",
        "24e5ada7cab528da4c876c6686c3b67f3500a70e4a146139f18a620800c12c5f",
        "116ba398d5fd83fd95732293a233ba5a5c25753620f1678ccbd096501cef72a1",
    ),
    "armeabi-v7a": (
        "armv7",
        "15b30531c8357da2181f693cd4d5cc99f17db03b1b8c0f1f3493b41e73ea4581",
        "5848b79c6a691f088cd09989031ea5dce1108ab35f40ac6085d7ecbfe32530a6",
    ),
    "x86_64": (
        "x86_64",
        "5e821701ff77fb083f36101e3a7ed8417a38c407e204e5ff4b270c08221652df",
        "a58d55fbb3d0bf518783bc8705b14095a6596aeee13cecb14db17b0061bef6b0",
    ),
}


def verified_entry(archive, name, maximum):
    member = archive.getmember(name)
    if not member.isfile() or not 0 < member.size <= maximum:
        raise ValueError(f"Unexpected Aether archive entry {name}")
    with archive.extractfile(member) as content:
        return content.read()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--cache", type=Path, default=Path.home() / ".cache/rovunet-aether-2.5.0")
    args = parser.parse_args()
    output = Path(__file__).resolve().parents[2] / "app/build/generated/aether"
    for abi, (suffix, archive_hash, binary_hash) in PAYLOADS.items():
        name = f"aether-android-{suffix}.tar.gz"
        archive_file = args.cache / name
        download_verified(archive_file, archive_hash, [f"{RELEASE}/{name}"], 32 * 1024 * 1024)
        with tarfile.open(archive_file, "r:gz") as archive:
            binary = verified_entry(archive, "aether", 25 * 1024 * 1024)
            if hashlib.sha256(binary).hexdigest() != binary_hash:
                raise ValueError(f"Aether binary mismatch for {abi}")
            target = output / "jniLibs" / abi / "libaether.so"
            target.parent.mkdir(parents=True, exist_ok=True)
            target.write_bytes(binary)
            target.chmod(0o755)
            for notice in ("aether-LICENSE.txt", "THIRD-PARTY-NOTICES.txt"):
                destination = output / "assets/licenses/aether" / notice
                destination.parent.mkdir(parents=True, exist_ok=True)
                destination.write_bytes(verified_entry(archive, f"LICENSES/{notice}", 2 * 1024 * 1024))
        print(f"Verified Aether Android payload for {abi}")
    (output / "assets/licenses/aether/SOURCE.txt").write_text(
        f"Aether {VERSION} (AGPL-3.0-only)\nSource: {RELEASE}\n"
        "https://github.com/CluvexStudio/Aether/tree/88393a60b4976f334446ce59f125fa7426fa4ec7\n"
    )


if __name__ == "__main__":
    main()
