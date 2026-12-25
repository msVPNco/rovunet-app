#!/usr/bin/env python3
"""Build a public-package unsigned APK from owner-configured Free catalog inputs."""

import base64
import datetime as dt
import hashlib
import json
import os
from pathlib import Path
import re
import subprocess
from urllib.parse import urlsplit
from urllib.request import HTTPRedirectHandler, build_opener

from cryptography.hazmat.primitives.asymmetric.ed25519 import Ed25519PublicKey
from cryptography.hazmat.primitives.ciphers.aead import AESGCM
from cryptography.hazmat.primitives.serialization import load_der_public_key

UTC = dt.timezone.utc
ID = re.compile(r"[0-9a-f]{32}\Z")
KEY_ID = re.compile(r"[a-z0-9][a-z0-9_-]{0,63}\Z")
CATALOG = re.compile(r"/msvpnco/[A-Za-z0-9_.-]+/(?:[A-Za-z0-9_-]+/)+catalog\.json\Z", re.I)


def require(condition):
    if not condition:
        raise ValueError("invalid configured Free catalog")


def timestamp(value):
    parsed = dt.datetime.fromisoformat(value)
    require(parsed.tzinfo is not None)
    return parsed.astimezone(UTC)


def configured(raw):
    config = json.loads(raw)
    address = config["catalog_address"]
    url = urlsplit(address)
    require(url.scheme == "https" and url.netloc == "raw.githubusercontent.com" and not url.query and not url.fragment)
    require(CATALOG.fullmatch(url.path))
    public_text, aes_text = config["public_key_base64"], config["aes_key_base64"]
    public_bytes = base64.b64decode(public_text, validate=True)
    public = Ed25519PublicKey.from_public_bytes(public_bytes) if len(public_bytes) == 32 else load_der_public_key(public_bytes)
    aes = base64.b64decode(aes_text, validate=True)
    require(isinstance(public, Ed25519PublicKey) and len(aes) == 32)
    return address, public_text, aes_text, public, aes


class NoRedirect(HTTPRedirectHandler):
    def redirect_request(self, *_args, **_kwargs):
        return None


def fetch(address, limit):
    with build_opener(NoRedirect()).open(address, timeout=15) as result:
        raw = result.read(limit + 1)
    require(0 < len(raw) <= limit)
    return raw


def verify_catalog(address, public, aes, loader=fetch, now=None):
    now = now or dt.datetime.now(UTC)
    base = address.removesuffix("catalog.json")
    raw = loader(address, 2 * 1024 * 1024)
    require(raw.endswith(b"\n"))
    public.verify(base64.b64decode(loader(base + "catalog.sig", 4096).strip(), validate=True), raw)
    catalog = json.loads(raw)
    require(catalog["version"] == 2 and timestamp(catalog["generated_at"]) <= now + dt.timedelta(minutes=5))
    entries = catalog["entries"]
    require(isinstance(entries, list) and len(entries) <= 500)
    ids = [entry["id"] for entry in entries]
    require(ids == sorted(set(ids)))
    groups, active = set(), 0
    for entry in entries:
        ident, donation, created, expiry, key_id = (entry[k] for k in (
            "id", "donation_id", "created_at", "expires_at", "key_id"))
        require(ID.fullmatch(ident) and ID.fullmatch(donation) and KEY_ID.fullmatch(key_id))
        require(entry["quota_gib"] == 50 and entry["path"] == f"configs/{ident}.json")
        created_at = timestamp(created)
        if expiry is not None:
            expires_at = timestamp(expiry)
            require(expires_at - created_at == dt.timedelta(days=30))
            if expires_at <= now:
                continue
        envelope = loader(base + entry["path"], 200_000)
        require(hashlib.sha256(envelope).hexdigest() == entry["sha256"])
        data = json.loads(envelope)
        require(data["version"] == 2 and data["algorithm"] == "AES-256-GCM")
        for field in ("id", "donation_id", "created_at", "expires_at", "key_id", "quota_gib"):
            require(data[field] == entry[field])
        nonce = base64.b64decode(data["nonce"], validate=True)
        require(len(nonce) == 12)
        aad = f'rovunet-free-v2|{ident}|{donation}|{created}|{expiry or ""}|{key_id}'.encode()
        plaintext = AESGCM(aes).decrypt(nonce, base64.b64decode(data["ciphertext"], validate=True), aad)
        item = json.loads(plaintext)
        require(isinstance(item.get("id"), str) and isinstance(item.get("link"), str))
        active += 1
        groups.add(donation)
    return active, len(groups)


def main():
    owner = os.environ.get("ROVUNET_FREE_PUBLIC_JSON", "").strip()
    require(bool(owner))
    address, public_text, aes_text, public, aes = configured(owner)
    active, groups = verify_catalog(address, public, aes)
    env = os.environ.copy()
    env.pop("ROVUNET_FREE_PUBLIC_JSON", None)
    env.pop("GH_TOKEN", None)
    env.update(ROVUNET_FREE_CATALOG_ADDRESS=address,
               ROVUNET_FREE_CATALOG_PUBKEY_B64=public_text,
               ROVUNET_FREE_AES_KEY_B64=aes_text)
    print(f"Authenticated Free catalog: {active} active paths across {groups} donation groups.", flush=True)
    subprocess.run(["bash", "gradlew", "-Dorg.gradle.jvmargs=-Xmx6g -Dfile.encoding=UTF-8",
                    "--max-workers=2", ":app:assembleFullRelease", "-ProvunetVerifiedBuildInputs=true",
                    "-PveyraPrebuiltNative=true", "-ProvunetDeviceCandidate=false",
                    "-ProvunetUnsignedPublication=true", "-ProvunetFreePreview=true"], check=True, env=env)
    apks = list(Path("app/build/outputs/apk/full/release").glob("*-full-release-universal-unsigned.apk"))
    require(len(apks) == 1)
    receipt = {"source": "owner-configured", "signature_verified": True, "authenticated_paths": active,
               "donation_groups": groups, "apk_sha256": hashlib.sha256(apks[0].read_bytes()).hexdigest(),
               "signed": False}
    Path(os.environ["RUNNER_TEMP"], "rovunet-code72-free-validation.json").write_text(
        json.dumps(receipt, indent=2) + "\n", encoding="utf-8")
    print("Owner-configured unsigned APK prepared for offline signing.")


if __name__ == "__main__":
    try:
        main()
    except Exception:
        raise SystemExit("Public Free build stopped. Check the owner-provided catalog configuration.") from None
