"""Pure fixture tests. No real utun or production settings."""
from dataclasses import replace
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest
from unittest.mock import patch
from lab_mtu import Round, Scope, matches, record


class DecisionTest(unittest.TestCase):
    def setUp(self):
        temp = TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.directory = Path(temp.name)
        self.scope = Scope("lab", "synthetic", "peer", "udp")
        self.rows = [Round(self.scope, n, n, "utun4", "utun4", True,
                     frozenset({"tcp","udp","dns-tcp","dns-udp","ipv4","ipv6","https-large","reconnect"}),
                     (t, t+2, t-1), loss, True) for n, t, loss in [(1400, 5, 1), (1360, 12, 0), (1280, 25, 0)]]

    def test_scoped_restart(self):
        self.assertEqual(record(self.directory, self.scope, self.rows), 1360)
        self.assertTrue(matches(self.directory, self.scope, 1360, "utun8", "utun8"))
        self.assertFalse(matches(self.directory, self.scope, 1400, "utun8", "utun8"))
        self.assertFalse(matches(self.directory, self.scope, 1360, "utun8", "en0"))
        for key in vars(self.scope):
            other = replace(self.scope, **{key: "changed"})
            self.assertFalse(matches(self.directory, other, 1360, "utun8", "utun8"))

    def test_incomplete_or_simulated_paths_do_not_replace(self):
        record(self.directory, self.scope, self.rows)
        self.assertIsNone(record(self.directory, self.scope, self.rows[:2]))
        for defect in [dict(device="socketpair"), dict(negative_control=False), dict(observed=1500),
                       dict(proofs=set()), dict(route="en0"), dict(latency_ms=(3,)), dict(restored=False)]:
            self.assertIsNone(record(self.directory, self.scope, [replace(x, **defect) for x in self.rows]))
            self.assertTrue(matches(self.directory, self.scope, 1360, "utun4", "utun4"))

    def test_failed_commit_keeps_previous(self):
        record(self.directory, self.scope, self.rows)
        with patch("lab_mtu.os.replace", side_effect=OSError), self.assertRaises(OSError):
            record(self.directory, self.scope, [replace(r, lost=0) for r in self.rows])
        self.assertTrue(matches(self.directory, self.scope, 1360, "utun4", "utun4"))
        self.assertEqual(len(list(self.directory.iterdir())), 1)
