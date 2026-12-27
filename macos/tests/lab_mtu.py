"""Decision/storage step for a disposable macOS fixture only. No interface access."""
from dataclasses import dataclass
from hashlib import sha256
import json
import math
import os
from pathlib import Path
import re
from statistics import median
import tempfile


@dataclass(frozen=True)
class Scope:
    network: str
    profile: str
    peer: str
    udp_mode: str

    def key(self):
        parts = (self.network, self.profile, self.peer, self.udp_mode)
        if not all(parts):
            raise ValueError("incomplete scope")
        return sha256(json.dumps(parts).encode()).hexdigest()


@dataclass(frozen=True)
class Round:
    scope: Scope
    mtu: int
    observed: int
    device: str
    route: str
    negative_control: bool
    proofs: frozenset
    latency_ms: tuple
    lost: int
    restored: bool

    def score(self):
        required = {"tcp", "udp", "dns-tcp", "dns-udp", "ipv4", "ipv6", "https-large", "reconnect"}
        if (self.observed != self.mtu or not self.negative_control or not self.restored
                or not re.fullmatch(r"utun[0-9]+", self.device) or self.route != self.device
                or not required.issubset(self.proofs) or len(self.latency_ms) < 3
                or not all(math.isfinite(x) and x > 0 for x in self.latency_ms)
                or self.lost < 0):
            return None
        return (self.lost / (len(self.latency_ms) + self.lost), median(self.latency_ms), -self.mtu)


def record(directory: Path, scope: Scope, rounds: list[Round]):
    """Accept only a complete scoped matrix. Never replace a prior result on failure."""
    if sorted(r.mtu for r in rounds) != [1280, 1360, 1400]:
        return None
    if any(r.scope != scope or not r.restored for r in rounds):
        return None
    valid = [r for r in rounds if r.score() is not None]
    if not valid:
        return None
    mtu = min(valid, key=Round.score).mtu
    dest = directory / (scope.key() + ".json")
    fd, tmp = tempfile.mkstemp(dir=directory)
    try:
        with os.fdopen(fd, "w") as stream:
            json.dump({"scope": scope.key(), "mtu": mtu}, stream)
            stream.flush()
            os.fsync(stream.fileno())
        os.replace(tmp, dest)
    finally:
        Path(tmp).unlink(missing_ok=True)
    return mtu


def matches(directory: Path, scope: Scope, actual: int, device: str, route: str):
    """Call after restart with fresh observations, never use a saved value as proof."""
    try:
        stored = json.loads((directory / (scope.key() + ".json")).read_text())
    except (OSError, ValueError):
        return False
    return (re.fullmatch(r"utun[0-9]+", device) is not None and device == route
            and actual in (1280, 1360, 1400) and stored == {"scope": scope.key(), "mtu": actual})
