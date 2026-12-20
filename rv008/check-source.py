import hashlib,json,sys
from pathlib import Path
root=Path(sys.argv[1])
actual={p.relative_to(root).as_posix():hashlib.sha256(p.read_bytes()).hexdigest() for p in root.rglob('*') if p.is_file()}
# canonical sort matches generator: Windows file order is irrelevant
digest=hashlib.sha256(json.dumps(dict(sorted(actual.items())),separators=(',',':')).encode()).hexdigest()
assert digest=="b619de3e44b32f84a0c58909ffc41b0a4dd7fb8011d607d0cf006c3539956429", (len(actual),digest)
print("Verified",len(actual),"source files")
