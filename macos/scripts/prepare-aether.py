"""Install only the unmodified AGPL Aether client and corresponding notices."""
import hashlib, sys, tarfile, urllib.request, subprocess
from pathlib import Path

VERSION = "2.5.0"
BASE = "https://github.com/CluvexStudio/Aether"
LICENSE = "8486a10c4393cee1c25392769ddd3b2d6c242d6ec7928e1414efff7dfb2f07ef"
PINS = {
    "osx-arm64": ("arm64", "5fc34b2d784584434363870ed80532a73c075f9cb8408613cf664ebf42816158",
                  "6a278eaf37ef74b8e6bf45debe29f9a516f2422aa141b99b088a978a246a9f74",
                  "17def9d48fd0bff84751bd9300a501988d0b95e9b71f09e35a2ed2ac1d0cb693"),
    "osx-x64": ("x86_64", "0658c11e825fa57c08476575c26ac6b8b612f9e122e863ff79dc4351796b69a4",
                "48cc11f00f199a158e57d9205dd3720b764c2b1d45a891220cceb78866d2fe87",
                "ca5d2057a12598abb35addea4ea2cf4f632dbefcf6a2f6406c4c493506f3e83f")
}
def check(data, pin):
    if hashlib.sha256(data).hexdigest() != pin:
        raise ValueError("Aether checksum mismatch")
    return data

def install(rid, dest, cache):
    arch, archive, exe, notices = PINS[rid]
    cache.mkdir(parents=True, exist_ok=True)
    file = cache / f"aether-macos-{arch}.tar.gz"
    if not file.exists():
        with urllib.request.urlopen(f"{BASE}/releases/download/v{VERSION}/{file.name}",timeout=120) as r:
            file.write_bytes(check(r.read(32<<20),archive))
    check(file.read_bytes(),archive)
    with tarfile.open(file,"r:gz") as t:
        def entry(name, pin):
            m = t.getmember(name)
            if not m.isfile() or not 0 < m.size <= 32<<20:
                raise ValueError("Invalid Aether file")
            return check(t.extractfile(m).read(),pin)
        binary = entry("aether",exe)
        license_text = entry("LICENSES/aether-LICENSE.txt",LICENSE)
        third = entry("LICENSES/THIRD-PARTY-NOTICES.txt",notices)
    folder=dest/"aether-notices"
    folder.mkdir(parents=True,exist_ok=True)
    (folder/"LICENSE.txt").write_bytes(license_text)
    (folder/"THIRD-PARTY-NOTICES.txt").write_bytes(third)
    (folder/"SOURCE.txt").write_text(f"Aether {VERSION} AGPL-3.0-only\n{BASE}/tree/v{VERSION}\n{BASE}/archive/refs/tags/v{VERSION}.tar.gz\n")
    path=dest/"aether"
    path.write_bytes(binary)
    path.chmod(0o755)
    if subprocess.check_output(["lipo","-archs",path],text=True).strip()!=arch:
        raise ValueError("Wrong Aether architecture")
    print(rid,"Aether",VERSION,"verified")
if __name__=="__main__":
    install(sys.argv[1],Path(sys.argv[2]),Path(sys.argv[3]))
