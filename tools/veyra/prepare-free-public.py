#!/usr/bin/env python3
"""Build a Free-enabled, unsigned official-package APK using authenticated public client inputs.

Prefer the owner-provided build configuration. In its absence, carry forward only the
already-distributed client configuration from the pinned, production-signed Code70 APK.
No production signing key, raw configuration link, or client key goes to the logs/artifact.
"""
import base64
import datetime as dt
import hashlib
import json
import os
from pathlib import Path
import re
import struct
import subprocess
import tempfile
import urllib.request
import zipfile

from cryptography.hazmat.primitives.asymmetric.ed25519 import Ed25519PublicKey
from cryptography.hazmat.primitives.ciphers.aead import AESGCM

RELEASE = "v0.3.0-alpha23.8-code70"
ASSET = "Rovunet-v0.3.0-alpha23.8-full-release-arm64-v8a.apk"
SHA256 = "7eb6a911bf1dead5c2ad12bc0b767d0000a80b9b56501267fe08abb8183f50d3"
CERT = "1e40bd201489a8209043e346255772823d9d52ee21b468bdef2c152d239bc416"
LEGACY_ADDRESS = ("https://raw.githubusercontent.com/msVPNco/rovunet-app/"
                  "feature/free-v2-encrypted-single-configs/free/v2/catalog.json")
ADDRESS = re.compile(r"https://raw\.githubusercontent\.com/msvpnco/[A-Za-z0-9_.-]+/(?:[A-Za-z0-9_-]+/)+catalog\.json", re.I)
ID = re.compile(r"[0-9a-f]{32}")
KEY_ID = re.compile(r"[a-z0-9][a-z0-9_-]{0,63}")
SPKI = bytes.fromhex("302a300506032b6570032100")
SYNTHETIC = "AAECAwQFBgcICQoLDA0ODxAREhMUFRYXGBkaGxwdHh8="


def must(condition):
    if not condition:
        raise ValueError("Invalid public Free build inputs")


def decoded(s):
    return base64.b64decode(s, validate=True)


def dex_strings(apk):
    """Read only complete printable ASCII DEX string entries, never write them to disk."""
    result = set()
    with zipfile.ZipFile(apk) as archive:
        for name in archive.namelist():
            if not re.fullmatch(r"classes(?:[0-9]+)?\.dex", name):
                continue
            data = archive.read(name)
            must(data.startswith(b"dex\n"))
            count, offset = struct.unpack_from("<II", data, 0x38)
            must(offset + 4 * count <= len(data))
            for (pos,) in struct.iter_unpack("<I", data[offset:offset + 4 * count]):
                for _ in range(5):
                    length_byte = data[pos]
                    pos += 1
                    if length_byte < 128:
                        break
                end = data.find(b"\0", pos, min(pos + 512, len(data)))
                if end > pos:
                    raw = data[pos:end]
                    if all(32 <= x < 127 for x in raw):
                        result.add(raw.decode("ascii"))
    return result


class NoRedirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self, *args, **kwargs):
        raise ValueError("Unexpected Free catalog redirect")


def fetch(address, limit):
    with urllib.request.build_opener(NoRedirect()).open(address, timeout=30) as response:
        payload = response.read(limit + 1)
    must(0 < len(payload) <= limit)
    return payload


def when(s):
    must(isinstance(s, str) and s.endswith("Z"))
    return dt.datetime.fromisoformat(s.replace("Z", "+00:00"))


def verified_catalog(address, public_candidates, aes_candidates):
    must(ADDRESS.fullmatch(address) and "/../" not in address and "/./" not in address)
    base = address.rsplit("/", 1)[0]
    doc = fetch(address, 2 * 1024 * 1024)
    must(doc.endswith(b"\n"))
    sig = decoded(fetch(base + "/catalog.sig", 4096).strip().decode("ascii"))
    public = []
    for value in public_candidates:
        try:
            raw = decoded(value)
            if len(raw) == 44 and raw.startswith(SPKI):
                raw = raw[12:]
            Ed25519PublicKey.from_public_bytes(raw).verify(sig, doc)
            public.append(value)
        except Exception:
            pass
    must(len(set(public)) == 1)
    catalog = json.loads(doc)
    now = dt.datetime.now(dt.timezone.utc)
    generated = when(catalog["generated_at"])
    must(catalog["version"] == 2 and generated <= now + dt.timedelta(minutes=5))
    entries = catalog["entries"]
    ids = [e["id"] for e in entries]
    must(isinstance(entries, list) and 0 < len(entries) <= 500 and ids == sorted(set(ids)))
    revoked = json.loads(fetch(base + "/revoked.json", 65536))
    must(isinstance(revoked, list) and all(ID.fullmatch(v) for v in revoked))
    aes = set(aes_candidates) - {SYNTHETIC}
    active = groups = 0
    donations = set()
    for entry in entries:
        item, donation = entry["id"], entry["donation_id"]
        key_id = entry["key_id"]
        created, expires = when(entry["created_at"]), when(entry["expires_at"])
        must(ID.fullmatch(item) and ID.fullmatch(donation) and KEY_ID.fullmatch(key_id))
        must(entry["quota_gib"] == 50 and expires - created == dt.timedelta(days=30))
        must(entry["path"] == f"configs/{item}.json")
        if expires <= now or item in revoked or donation in revoked:
            continue
        envelope = fetch(base + "/" + entry["path"], 200 * 1024)
        must(hashlib.sha256(envelope).hexdigest() == entry["sha256"])
        data = json.loads(envelope)
        must(data["version"] == 2 and data["algorithm"] == "AES-256-GCM")
        fields = ("id", "donation_id", "created_at", "expires_at", "key_id")
        must(all(data[f] == entry[f] for f in (*fields, "quota_gib")))
        aad = "|".join(["rovunet-free-v2", *(entry[f] for f in fields)]).encode()
        nonce, ciphertext = decoded(data["nonce"]), decoded(data["ciphertext"])
        must(len(nonce) == 12 and len(ciphertext) >= 17)
        matching = set()
        for value in aes:
            try:
                raw = decoded(value)
                if len(raw) != 32:
                    continue
                link = json.loads(AESGCM(raw).decrypt(nonce, ciphertext, aad))["link"]
                if isinstance(link, str) and link.strip():
                    matching.add(value)
            except Exception:
                pass
        aes = matching
        must(aes)
        active += 1
        donations.add(donation)
    must(active > 0 and len(aes) == 1)
    return generated, address, public[0], aes.pop(), active, len(donations)


def candidates_from_previous(temp):
    subprocess.run(["gh", "release", "download", RELEASE, "--repo", "msVPNco/rovunet-app",
                    "--pattern", ASSET, "--dir", temp], check=True)
    apk = Path(temp, ASSET)
    must(hashlib.sha256(apk.read_bytes()).hexdigest() == SHA256)
    signer = Path(os.environ["ANDROID_HOME"], "build-tools", "36.0.0", "apksigner")
    result = subprocess.run([signer, "verify", "--print-certs", apk], check=True, capture_output=True, text=True)
    fingerprints = re.findall(r"certificate SHA-256 digest:\s*([0-9a-f]+)", result.stdout, re.I)
    must(fingerprints == [CERT])
    strings = dex_strings(apk)
    # Code70 retains this retired URL for migration of existing saved sources.
    # Its generation time must not give it precedence over the active source.
    addresses = sorted(v for v in strings if ADDRESS.fullmatch(v) and v != LEGACY_ADDRESS)
    public, aes = [], []
    for value in strings:
        if not re.fullmatch(r"[A-Za-z0-9+/]{43}=?|[A-Za-z0-9+/]{59}=?", value):
            continue
        try:
            raw = decoded(value)
        except Exception:
            continue
        if len(raw) == 32:
            aes.append(value)
            public.append(value)
        elif len(raw) == 44 and raw.startswith(SPKI):
            public.append(value)
    must(0 < len(addresses) <= 10 and 0 < len(public) <= 1000 and 0 < len(aes) <= 1000)
    return addresses, public, aes


def main():
    owner = os.environ.get("ROVUNET_FREE_PUBLIC_JSON", "").strip()
    with tempfile.TemporaryDirectory() as temp:
        if owner:
            supplied = json.loads(owner)
            must(supplied["catalog_address"] != LEGACY_ADDRESS)
            addresses = [supplied["catalog_address"]]
            public = [supplied["public_key_base64"]]
            aes = [supplied["aes_key_base64"]]
            origin = "owner-configured"
        else:
            addresses, public, aes = candidates_from_previous(temp)
            origin = "verified-code70-client"
        verified = []
        for address in addresses:
            try:
                verified.append(verified_catalog(address, public, aes))
            except Exception:
                continue
        must(verified)
        verified.sort(reverse=True)
        must(len(verified) == 1 or verified[0][0] > verified[1][0])
        _, address, public_key, aes_key, active, groups = verified[0]
        if owner and "key_id" in supplied:
            must(KEY_ID.fullmatch(supplied["key_id"]))
        env = os.environ.copy()
        env.pop("ROVUNET_FREE_PUBLIC_JSON", None)
        env.pop("GH_TOKEN", None)
        env.update(ROVUNET_FREE_CATALOG_ADDRESS=address,
                   ROVUNET_FREE_CATALOG_PUBKEY_B64=public_key,
                   ROVUNET_FREE_AES_KEY_B64=aes_key)
        print(f"Authenticated Free catalog: {active} active paths across {groups} donation groups.", flush=True)
        for value in (public_key, aes_key):
            print("::add-mask::" + value, flush=True)
        subprocess.run(["bash", "gradlew", "-Dorg.gradle.jvmargs=-Xmx6g -Dfile.encoding=UTF-8",
                        "--max-workers=2", ":app:assembleFullRelease", "-ProvunetVerifiedBuildInputs=true",
                        "-PveyraPrebuiltNative=true", "-ProvunetDeviceCandidate=false",
                        "-ProvunetUnsignedPublication=true", "-ProvunetFreePreview=true", "--stacktrace"],
                       check=True, env=env)
        apks = list(Path("app/build/outputs/apk/full/release").glob("*-full-release-universal-unsigned.apk"))
        must(len(apks) == 1)
        strings = dex_strings(apks[0])
        must({address, public_key, aes_key}.issubset(strings) and SYNTHETIC not in strings)
        receipt = {"source": origin, "signature_verified": True, "authenticated_paths": active,
                   "donation_groups": groups, "public_apk_inputs_verified": True,
                   "apk_sha256": hashlib.sha256(apks[0].read_bytes()).hexdigest(),
                   "signed": False}
        Path(os.environ["RUNNER_TEMP"], "rovunet-code71-free-validation.json").write_text(
            json.dumps(receipt, indent=2) + "\n", encoding="utf-8")
        print("Free inputs verified in production-package unsigned APK.", flush=True)


if __name__ == "__main__":
    try:
        main()
    except Exception:
        raise SystemExit("Public Free validation/build failed; no approved Free-enabled APK was produced.") from None
