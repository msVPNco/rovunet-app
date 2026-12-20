import hashlib,json,sys
from pathlib import Path
root=Path(sys.argv[1])
actual={p.relative_to(root).as_posix():hashlib.sha256(p.read_bytes()).hexdigest() for p in root.rglob('*') if p.is_file()}
# canonical sort matches generator: Windows file order is irrelevant
digest=hashlib.sha256(json.dumps(dict(sorted(actual.items())),separators=(',',':')).encode()).hexdigest()
assert digest=="d64a860eced328ea66ea08e03da22529cb39dcf275306e1fd083dbddc686608b", (len(actual),digest)
print("Verified",len(actual),"source files")
