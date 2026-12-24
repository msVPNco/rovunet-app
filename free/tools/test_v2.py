import datetime as dt
import importlib.util
import json
from pathlib import Path
import os
import tempfile
import unittest
from cryptography.hazmat.primitives.ciphers.aead import AESGCM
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
