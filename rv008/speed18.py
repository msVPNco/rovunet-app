import pathlib,hashlib,json,sys
root=pathlib.Path(sys.argv[1])
base=pathlib.Path(__file__).with_name("speed18")
entries=json.loads((base/"manifest.json").read_text())
for entry in entries:
    path=entry["path"]
    assert not pathlib.PurePosixPath(path).is_absolute() and ".." not in pathlib.PurePosixPath(path).parts
    target=root/path
    assert (hashlib.sha256(target.read_bytes()).hexdigest() if target.exists() else None)==entry["old"],path
    content=(base/path).read_bytes()
    if hashlib.sha256(content).hexdigest()!=entry["new"]:
        content=content.replace(b"\r\n",b"\n")
    assert hashlib.sha256(content).hexdigest()==entry["new"],path
    target.parent.mkdir(parents=True,exist_ok=True)
    target.write_bytes(content)
print("Preview18 overlay verified",len(entries),"files")
