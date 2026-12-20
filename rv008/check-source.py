import hashlib,json,sys
from pathlib import Path
root=Path(sys.argv[1])
actual={p.relative_to(root).as_posix():hashlib.sha256(p.read_bytes()).hexdigest() for p in root.rglob('*') if p.is_file()}
# canonical sort matches generator: Windows file order is irrelevant
digest=hashlib.sha256(json.dumps(dict(sorted(actual.items())),separators=(',',':')).encode()).hexdigest()
assert digest=="c8777a540acdfe97828153e740140f0347cd322a4c78e66a9b0c9a818d2fb669", (len(actual),digest)
print("Verified",len(actual),"source files")
