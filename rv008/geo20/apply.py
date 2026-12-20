import hashlib,json,pathlib,sys
root=pathlib.Path(sys.argv[1]);overlay=pathlib.Path(__file__).parent
for entry in json.loads((overlay/'manifest.json').read_text(encoding='utf-8')):
    rel=pathlib.PurePosixPath(entry['path']); assert not rel.is_absolute() and '..' not in rel.parts
    target=root/rel; candidate=overlay/'work'/rel
    assert hashlib.sha256(target.read_bytes()).hexdigest()==entry['old'], str(rel)+' baseline mismatch'
    data=candidate.read_bytes(); assert hashlib.sha256(data).hexdigest()==entry['new'],str(rel)+' overlay mismatch'
    target.write_bytes(data)
print('All pinned Preview19 source overlays validated')
