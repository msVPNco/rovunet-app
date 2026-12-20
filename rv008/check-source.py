import hashlib,json,sys
from pathlib import Path
root=Path(sys.argv[1])
actual={p.relative_to(root).as_posix():hashlib.sha256(p.read_bytes()).hexdigest() for p in root.rglob('*') if p.is_file()}
# canonical sort matches generator: Windows file order is irrelevant
digest=hashlib.sha256(json.dumps(dict(sorted(actual.items())),separators=(',',':')).encode()).hexdigest()
assert digest=="9999b400adfe62e23101573e48bc313c5da2d020261049f797ab7847cfae9c56", (len(actual),digest)
print("Verified",len(actual),"source files")
