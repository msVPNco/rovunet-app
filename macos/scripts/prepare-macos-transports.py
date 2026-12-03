"""Apply the macOS endpoint bootstrap overlay to an isolated transport copy.

The shared Windows reference and its vendored dependencies remain unchanged.
"""
from pathlib import Path
import argparse,shutil
p=argparse.ArgumentParser();p.add_argument('--source',type=Path,required=True);p.add_argument('--output',type=Path,required=True);a=p.parse_args()
assert a.source.resolve()!=a.output.resolve()
assert not a.output.exists(),'Use a fresh build-source directory'
shutil.copytree(a.source,a.output,ignore=shutil.ignore_patterns('.git','bin','obj'))
path=a.output/'main.go';s=path.read_text();needle='type config struct {';assert s.count(needle)==1
s=s.replace(needle,needle+'\n\tEndpointIPs []string `json:"endpointIPs"`');path.write_text(s)
path=a.output/'vless.go';s=path.read_text();needle='d := net.Dialer{Timeout: 20 * time.Second}\n\traw, e := d.DialContext(ctx, "tcp", endpoint(host, f[67]))';assert s.count(needle)==1
s=s.replace(needle,'raw, e := dialVlessEndpoint(ctx, c, host, f[67])');path.write_text(s)
overlay=Path(__file__).resolve().parent.parent/'native/transports'
for path in overlay.glob('*.go'):shutil.copy2(path,a.output/path.name)
print('Prepared isolated macOS transports source; Windows reference unchanged.')
