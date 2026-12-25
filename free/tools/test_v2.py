import datetime as dt
import importlib.util
import json
from pathlib import Path
import os
import tempfile
import unittest
from cryptography.hazmat.primitives.ciphers.aead import AESGCM
from cryptography.hazmat.primitives.asymmetric.ed25519 import Ed25519PrivateKey
import base64

spec = importlib.util.spec_from_file_location("v2", Path(__file__).with_name("v2.py"))
v2 = importlib.util.module_from_spec(spec)
spec.loader.exec_module(v2)

class EncryptedFreeTests(unittest.TestCase):
    def test_six_separate_items_one_shared_budget(self):
        with tempfile.TemporaryDirectory() as root:
            root = Path(root)
            key = os.urandom(32)
            keyfile = root / "key"
            keyfile.write_bytes(key)
            keyfile.chmod(0o600)
            t = dt.datetime.now(dt.timezone.utc).replace(microsecond=0) - dt.timedelta(minutes=1)
            start = t.isoformat().replace("+00:00", "Z")
            expires = (t + dt.timedelta(days=30)).isoformat().replace("+00:00", "Z")
            feed = {"version":1,"items":[{"id":f"vless-{i}","link":"rovunet://testonly-not-an-actual-secret"} for i in range(6)]}
            inp = root / "private.json"
            inp.write_text(json.dumps(feed))
            args = type("Args", (), dict(input=str(inp),output=str(root/"v2"/"configs"),key_file=str(keyfile),key_id="free-test-001",donation_id="a"*32,created_at=start,expires_at=expires))
            v2.import_feed(args)
            entries = v2.build_catalog(root / "v2")
            self.assertEqual(6, len(entries))
            self.assertEqual({"a"*32}, {x["donation_id"] for x in entries})
            self.assertEqual({50}, {x["quota_gib"] for x in entries})
            env = json.loads((root/"v2"/entries[0]["path"]).read_text())
            plain = AESGCM(key).decrypt(base64.b64decode(env["nonce"]),base64.b64decode(env["ciphertext"]),v2.associated(env))
            self.assertIn("rovunet://",plain.decode())
            changed = dict(env, expires_at="2029-01-01T00:00:00Z")
            with self.assertRaises(Exception):
                AESGCM(key).decrypt(base64.b64decode(env["nonce"]),base64.b64decode(env["ciphertext"]),v2.associated(changed))
            (root/"v2"/"revoked.json").write_text(json.dumps(["a"*32]))
            self.assertEqual([],v2.build_catalog(root/"v2"))

    def test_reject_raw_subscription_and_wrong_expiry(self):
        self.assertFalse("https://example.test/sub/token.windows.json".startswith(v2.SCHEMES))
        with self.assertRaises(ValueError):
            v2.time_window("2026-11-23T00:00:00Z","2026-11-25T00:00:00Z")

    def test_usage_is_group_scoped_and_never_uses_an_old_period(self):
        now = dt.datetime.now(dt.timezone.utc)
        start = (now - dt.timedelta(hours=1)).isoformat()
        group = "a" * 32
        entries = [{"donation_id": group, "created_at": start, "id": str(i)} for i in range(2)]
        other = {"donation_id": "b" * 32, "created_at": start, "id": "other"}
        entries.append(other)
        row = dict(donation_id=group, created_at=start, used_bytes=27 << 30, status="active")
        report = dict(version=1, sampled_at=now.isoformat(), donations=[row])
        active = v2.apply_usage(entries, report, now)
        self.assertEqual(active[-1], other)
        self.assertEqual([27 << 30, 27 << 30], [e["used_bytes"] for e in active[:2]])
        row.update(used_bytes=50 << 30, status="exhausted")
        self.assertEqual([other], v2.apply_usage(entries, report, now))
        row["created_at"] = (now - dt.timedelta(days=2)).isoformat()
        self.assertEqual(entries, v2.apply_usage(entries, report, now))
        with self.assertRaises(ValueError):
            v2.apply_usage(entries, report, now + dt.timedelta(minutes=11))

    def test_panel_publication_signs_new_group_then_retires_confirmed_exhaustion(self):
        import publish_from_panel
        with tempfile.TemporaryDirectory() as work:
            root = Path(work)
            catalog = root / "v2"
            catalog.mkdir()
            signing = Ed25519PrivateKey.generate()
            pin = signing.public_key().public_bytes_raw()
            now = dt.datetime.now(dt.timezone.utc).replace(microsecond=0)
            past = (now - dt.timedelta(minutes=1)).isoformat()
            original = v2.json_bytes({"version": 2, "generated_at": past, "entries": []})
            (catalog / "catalog.json").write_bytes(original)
            (catalog / "catalog.sig").write_bytes(base64.b64encode(signing.sign(original)) + b"\n")
            key = root / "aes"
            key.write_bytes(os.urandom(32))
            key.chmod(0o600)
            group = "a" * 32
            candidate = root / "candidate.json"
            candidate.write_text(json.dumps({
                "version": 1, "kind": "rovunet-donation", "quota_gb": 50,
                "donation_id": group, "created_at": past, "expires_at": None,
                "items": [{"id": "test", "link": "vless://synthetic@example.invalid:443?security=tls"}],
            }))
            candidate.chmod(0o600)
            settings = {"encryption_key": str(key), "key_id": "test"}
            row = dict(donation_id=group, created_at=past, used_bytes=1 << 30, status="active")
            usage = dict(version=1, sampled_at=now.isoformat(), donations=[row])
            self.assertTrue(publish_from_panel.update_catalog(catalog, settings, candidate, usage, signing, now, pin))
            raw = (catalog / "catalog.json").read_bytes()
            signing.public_key().verify(base64.b64decode((catalog / "catalog.sig").read_bytes()), raw)
            entry, = json.loads(raw)["entries"]
            self.assertEqual(1 << 30, entry["used_bytes"])
            self.assertFalse(publish_from_panel.update_catalog(catalog, settings, candidate, usage, signing, now, pin))
            row.update(used_bytes=50 << 30, status="exhausted")
            self.assertTrue(publish_from_panel.update_catalog(catalog, settings, None, usage, signing, now + dt.timedelta(seconds=1), pin))
            self.assertEqual([], json.loads((catalog / "catalog.json").read_bytes())["entries"])
            self.assertEqual([], list((catalog / "configs").glob("*.json")))

    def test_quota_only_candidate_keeps_shared_budget_and_can_be_revoked(self):
        with tempfile.TemporaryDirectory() as work:
            root = Path(work)
            key = os.urandom(32)
            keyfile = root / "key"
            keyfile.write_bytes(key)
            keyfile.chmod(0o600)
            start = (dt.datetime.now(dt.timezone.utc) - dt.timedelta(days=90)).strftime("%Y-%m-%dT%H:%M:%SZ")
            donation = "b" * 32
            feed = {"version": 1, "kind": "rovunet-donation", "donation_id": donation,
                    "created_at": start, "expires_at": None, "quota_gb": 50,
                    "items": [{"id": "test", "link": "vless://synthetic@example.invalid:443?security=tls"}]}
            candidate = root / "candidate.json"
            candidate.write_text(json.dumps(feed))
            args = type("Args", (), dict(input=str(candidate), output=str(root / "configs"),
                        key_file=str(keyfile), key_id="test", donation_id=donation,
                        created_at=start, expires_at=None))
            v2.import_feed(args)
            entry, = v2.build_catalog(root)
            self.assertIsNone(entry["expires_at"])
            self.assertEqual(50, entry["quota_gib"])
            env = json.loads((root / entry["path"]).read_text())
            expected_aad = f'rovunet-free-v2|{entry["id"]}|{donation}|{start}||test'.encode()
            self.assertEqual(expected_aad, v2.associated(env))
            plain = AESGCM(key).decrypt(base64.b64decode(env["nonce"]), base64.b64decode(env["ciphertext"]), expected_aad)
            self.assertEqual(feed["items"][0], json.loads(plain))
            (root / "revoked.json").write_text(json.dumps([donation]))
            self.assertEqual([], v2.build_catalog(root))
            feed.pop("expires_at")
            candidate.write_text(json.dumps(feed))
            with self.assertRaisesRegex(ValueError, "metadata must match"):
                v2.import_feed(args)

if __name__ == "__main__":
    unittest.main()
