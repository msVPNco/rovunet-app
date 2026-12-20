"""Install the exact reviewed Free checkpoint repair over Preview20; refuse a wrong baseline."""
import base64, gzip, hashlib, json, sys
from pathlib import Path
root=Path(sys.argv[1]).resolve()
sha=lambda b:hashlib.sha256(b).hexdigest()
manifest=json.loads(gzip.decompress(Path(__file__).with_name("repair23.delta.gz").read_bytes()))
pending=[]
for row in manifest:
    p=(root/row["path"]).resolve()
    if not p.is_relative_to(root):raise SystemExit("Unsafe overlay path")
    exists=p.is_file()
    old=p.read_bytes() if exists else b""
    if exists!=(row["before"] is not None) or (exists and sha(old)!=row["before"]):
        raise SystemExit("Wrong Preview20 baseline: "+row["path"])
    lines=old.splitlines(keepends=True)
    for start,end,replacement in reversed(row["edits"]):
        lines[start:end]=[base64.b64decode(replacement,validate=True)]
    new=b"".join(lines)
    if sha(new)!=row["after"]:raise SystemExit("Delta digest mismatch: "+row["path"])
    pending.append((p,new))
for p,new in pending:
    p.parent.mkdir(parents=True,exist_ok=True)
    p.write_bytes(new)
print(f"Free checkpoint checked overlay: {len(pending)} files")
