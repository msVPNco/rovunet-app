import hashlib,json,sys
from pathlib import Path
root=Path(sys.argv[1])
actual={p.relative_to(root).as_posix():hashlib.sha256(p.read_bytes()).hexdigest() for p in root.rglob('*') if p.is_file()}
# canonical sort matches generator: Windows file order is irrelevant
digest=hashlib.sha256(json.dumps(dict(sorted(actual.items())),separators=(',',':')).encode()).hexdigest()
assert digest=="68c7bcb2207f8e497cc9adf941197060a34129c653dd73fc743255a3fab8ba38", (len(actual),digest)
print("Verified",len(actual),"source files")
