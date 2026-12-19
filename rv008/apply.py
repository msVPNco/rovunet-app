"""Apply the already reviewed unified diff without Windows line-ending conversion."""
import gzip,pathlib,re,sys
root=pathlib.Path(sys.argv[1])
patch=gzip.decompress(pathlib.Path(__file__).with_name('source.patch.gz').read_bytes()).splitlines(keepends=True)
i=0
while i<len(patch):
    assert patch[i].startswith(b'--- '),i
    oldpath=patch[i][4:].rstrip(b'\n')
    assert patch[i+1].startswith(b'+++ ')
    name=patch[i+1][6:].rstrip(b'\n').decode()
    assert not pathlib.PurePosixPath(name).is_absolute() and '..' not in pathlib.PurePosixPath(name).parts
    target=root/name
    old=target.read_bytes().splitlines(keepends=True) if oldpath!=b'/dev/null' else []
    assert oldpath==b'/dev/null' or oldpath==b'a/'+name.encode()
    out=[];pos=0;i+=2
    while i<len(patch) and patch[i].startswith(b'@@ '):
        m=re.match(rb'@@ -(\d+)(?:,(\d+))? \+(\d+)(?:,(\d+))? @@',patch[i])
        assert m
        start=int(m[1]);oldcount=int(m[2] or 1)
        start=start-1 if oldcount else start
        out.extend(old[pos:start]);pos=start;i+=1
        used=added=0
        while i<len(patch):
            l=patch[i]
            if l.startswith(b'@@ ') or l.startswith(b'--- '):break
            tag=l[:1];body=l[1:]
            assert tag in (b' ',b'+',b'-'),(name,i,tag)
            if tag in (b' ',b'-'):
                assert pos<len(old) and old[pos]==body,(name,pos)
                pos+=1;used+=1
            if tag in (b' ',b'+'):
                out.append(body);added+=1
            i+=1
        assert used==oldcount and added==int(m[4] or 1),(name,used,added)
    out.extend(old[pos:]);target.parent.mkdir(parents=True,exist_ok=True);target.write_bytes(b''.join(out))
