#!/usr/bin/env python3
"""Publish a panel donation or synchronize confirmed usage via the configured Git remote."""
import argparse
import base64
import datetime as dt
import hashlib
import json
import os
from pathlib import Path
import stat
import subprocess
import tempfile
from types import SimpleNamespace

from cryptography.hazmat.primitives.asymmetric.ed25519 import Ed25519PrivateKey, Ed25519PublicKey
from cryptography.hazmat.primitives.serialization import load_pem_private_key

import v2

BRANCH = "feature/free-v2-encrypted-single-configs"
REF = f"refs/heads/{BRANCH}"
ORIGINS = {"https://github.com/msVPNco/rovunet-app.git", "git@github.com:msVPNco/rovunet-app.git"}
PIN = base64.b64decode("XOTdPAKvXNVn1amoxMG7hgZ6cYpwD+S/kmtVIuNgrUA=")
PANEL = "/usr/local/bin/rovunet"


def private(path, limit):
    details = path.lstat()
    if (not stat.S_ISREG(details.st_mode) or details.st_uid != os.geteuid()
            or details.st_mode & 0o077 or not 0 < details.st_size <= limit):
        raise ValueError("publication inputs must be owner-only regular files")
    return path.read_bytes()


def run(args, cwd):
    env = dict(os.environ, GIT_TERMINAL_PROMPT="0")
    result = subprocess.run(args, cwd=cwd, env=env, capture_output=True, timeout=90)
    if result.returncode:
        # Never echo Git diagnostics containing credentials or configuration.
        raise RuntimeError(f"{Path(args[0]).name} operation failed: {args[1]}")
    return result.stdout


def old_index(root, now, pin):
    raw = (root / "catalog.json").read_bytes()
    sig = base64.b64decode((root / "catalog.sig").read_bytes().strip(), validate=True)
    Ed25519PublicKey.from_public_bytes(pin).verify(sig, raw)
    index = json.loads(raw)
    if index["version"] != 2 or v2.when(index["generated_at"]) > now:
        raise ValueError("unexpected existing catalog version or generation")
    signed = {}
    expired = set()
    for entry in index["entries"]:
        ident = entry["id"]
        path = entry["path"]
        if not v2.ID.fullmatch(ident) or path != f"configs/{ident}.json" or path in signed:
            raise ValueError("invalid or duplicate path in existing signed catalog")
        signed[path] = entry
        deadline = v2.time_window(entry["created_at"], entry["expires_at"])[1]
        if deadline is not None and deadline <= now:
            expired.add(path)
    configs = root / "configs"
    configs.mkdir(exist_ok=True)
    for path in configs.iterdir():
        relative = f"configs/{path.name}"
        if relative not in signed or path.is_symlink() or not path.is_file() or path.stat().st_size > 200_000:
            raise ValueError("unexpected envelope outside the signed catalog")
        if hashlib.sha256(path.read_bytes()).hexdigest() != signed[relative]["sha256"]:
            raise ValueError("existing envelope differs from the signed hash")
    if any(not (root / path).is_file() for path in set(signed) - expired):
        raise ValueError("existing active envelope is missing")
    return signed, expired


def update_catalog(root, settings, candidate, usage, signer, now, pin=PIN):
    signed, expired = old_index(root, now, pin)
    if candidate is not None:
        donation = json.loads(private(candidate, 1 << 20))
        group, created = donation["donation_id"], donation["created_at"]
        if (donation["kind"] != "rovunet-donation" or donation["expires_at"] is not None
                or donation["quota_gb"] != 50):
            raise ValueError("expected a quota-only panel donation")
        same = [entry for entry in signed.values()
                if entry["donation_id"] == group and entry["created_at"] == created]
        if not same:
            # A renewed donation retires the previous quota period as one group.
            for path, entry in signed.items():
                if entry["donation_id"] == group:
                    (root / path).unlink(missing_ok=True)
            with tempfile.TemporaryDirectory(prefix="new-free-", dir=root.parent) as temp:
                incoming = Path(temp)
                v2.import_feed(SimpleNamespace(
                    input=str(candidate), output=str(incoming), key_file=settings["encryption_key"],
                    key_id=settings["key_id"], donation_id=group, created_at=created, expires_at=None,
                ))
                for path in incoming.glob("*.json"):
                    target = root / "configs" / path.name
                    with target.open("xb") as file:
                        file.write(path.read_bytes())
        if not any(reading["donation_id"] == group and reading["created_at"] == created and
                   reading["status"] == "active" for reading in usage["donations"]):
            raise ValueError("new donation lacks a current active accounting report")

    entries = v2.apply_usage(v2.build_catalog(root), usage, now)
    retained = {entry["path"] for entry in entries}
    for path in (root / "configs").glob("*.json"):
        relative = f"configs/{path.name}"
        if relative not in retained:
            path.unlink()
    # Ignore fresh timestamps alone. Quiet snapshots must not create needless commits.
    def stable(items):
        return [{k: v for k, v in entry.items() if k != "usage_at"} for entry in items]

    if not expired and stable(entries) == stable(signed.values()):
        return False

    original = json.loads((root / "catalog.json").read_bytes())
    if now <= v2.when(original["generated_at"]):
        raise ValueError("wait for a new catalog generation")
    raw = v2.json_bytes({"version": 2, "generated_at": now.isoformat().replace("+00:00", "Z"), "entries": entries})
    signature = signer.sign(raw)
    Ed25519PublicKey.from_public_bytes(pin).verify(signature, raw)
    (root / "catalog.json").write_bytes(raw)
    (root / "catalog.sig").write_bytes(base64.b64encode(signature) + b"\n")
    return True


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    operation = parser.add_mutually_exclusive_group(required=True)
    operation.add_argument("--candidate", type=Path)
    operation.add_argument("--sync", action="store_true")
    parser.add_argument("--config", type=Path, default=Path("/etc/rovunet/free-publish.json"))
    args = parser.parse_args()
    settings = json.loads(private(args.config, 16_384))
    checkout = Path(settings["checkout"])
    signer = load_pem_private_key(private(Path(settings["signer"]), 16_384), password=None)
    if not isinstance(signer, Ed25519PrivateKey) or signer.public_key().public_bytes_raw() != PIN:
        raise ValueError("use the existing production Free catalog signer")
    if run(["git", "remote", "get-url", "origin"], checkout).decode().strip() not in ORIGINS:
        raise ValueError("unexpected catalog remote")
    run(["git", "fetch", "--no-tags", "origin", REF], checkout)
    old = run(["git", "rev-parse", "FETCH_HEAD"], checkout).decode().strip()
    usage = json.loads(run([PANEL, "donation-usage"], checkout))
    now = dt.datetime.now(dt.timezone.utc).replace(microsecond=0)
    with tempfile.TemporaryDirectory(prefix="rovunet-free-publish-") as directory:
        tree = Path(directory) / "tree"
        run(["git", "worktree", "add", "--detach", str(tree), old], checkout)
        try:
            if not update_catalog(tree / "free/v2", settings, args.candidate, usage, signer, now):
                print("Verified catalog already matches confirmed usage.")
                return
            run(["git", "add", "--", "free/v2/catalog.json", "free/v2/catalog.sig", "free/v2/configs"], tree)
            run(["git", "-c", "user.name=Rovunet Free Publisher",
                 "-c", "user.email=rovunet-free-publisher@users.noreply.github.com",
                 "commit", "-m", "Publish Free catalog and confirmed quota"], tree)
            # A normal fast-forward push refuses concurrent publication.
            run(["git", "push", "origin", f"HEAD:{REF}"], tree)
            print("Published the signed Free catalog.")
        finally:
            run(["git", "worktree", "remove", "--force", str(tree)], checkout)


if __name__ == "__main__":
    try:
        main()
    except Exception as error:
        # Inputs can contain secrets. Report only fixed errors produced here.
        if isinstance(error, RuntimeError) and str(error).startswith(("git operation failed:", "rovunet operation failed:")):
            raise SystemExit(str(error))
        raise SystemExit("Free catalog publication stopped. Check local configuration, signed index and panel accounting.")
