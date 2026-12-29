"""Use an isolated Go overlay for OpenVPN. Leave the shared engine sources unchanged."""
import argparse
import json
import subprocess
import tempfile
from pathlib import Path

parser = argparse.ArgumentParser()
parser.add_argument("--source", required=True, type=Path)
parser.add_argument("--output", required=True, type=Path)
parser.add_argument("--go", default="go")
args = parser.parse_args()
source = args.source.resolve()
native = Path(__file__).resolve().parents[1] / "native/openvpn"
pin = "3f27ef39f8c96bbfbc8b0b9bb10f5c9ef60149d8"
git = ["git", "-C", str(source)]
if subprocess.check_output(git + ["rev-parse", "HEAD"], text=True).strip() != pin:
    raise RuntimeError("Mihomo source pin mismatch")
subprocess.run(git + ["diff", "--exit-code", "--quiet", pin, "--", "transport/openvpn", "adapter/outbound"], check=True)

with tempfile.TemporaryDirectory() as temp:
    root = Path(temp)
    # The Go overlay supplies files, but vet and the test binary chdir to
    # a real package directory on a clean runner.
    package = source / "cmd/rovunet-openvpn"
    package.mkdir(parents=True, exist_ok=True)
    files = {str(package / f.name): str(f) for f in native.glob("*.go")}
    files[str(source / "adapter/outbound/rovunet_openvpn.go")] = str(native / "overlay/start.go")
    for f in (native / "overlay").glob("identity*.go"):
        files[str(source / "transport/openvpn" / ("rovunet_" + f.name))] = str(f)

    def adapt(name, replacements):
        original = source / "transport/openvpn" / name
        text = original.read_text(encoding="utf-8")
        for before, after in replacements:
            if text.count(before) != 1:
                raise RuntimeError("Pinned OpenVPN integration point missing in " + name)
            text = text.replace(before, after)
        target = root / name
        target.write_text(text, encoding="utf-8")
        files[str(original)] = str(target)

    adapt("config.go", [("type ClientConfig struct {", """type ClientConfig struct {
    RovunetName string
    RovunetRequireServer bool
    RovunetMinTLS string""")])
    adapt("client.go", [
        ("\t\treturn err\n\t}\n\tcfg := &tls.Config{", """        if err != nil { return err }
        return c.config.rovunetVerify(cs.PeerCertificates[0])
    }
    cfg := &tls.Config{
        MinVersion: c.config.rovunetMinimumTLS(),""")
    ])
    overlay = root / "overlay.json"
    overlay.write_text(json.dumps({"Replace": files}), encoding="utf-8")
    flags = ["-mod=readonly", "-overlay", str(overlay), "-buildvcs=false", "-trimpath"]
    target = "./cmd/rovunet-openvpn"
    host = subprocess.check_output([args.go, "env", "GOHOSTOS", "GOHOSTARCH", "GOOS", "GOARCH"], text=True).splitlines()
    if host[:2] == host[2:]:
        subprocess.run([args.go, "test", *flags, "-ldflags=-checklinkname=0", "-count=1", "-run",
                        "TestRovunet", "./transport/openvpn"], cwd=source, check=True)
        subprocess.run([args.go, "test", *flags, "-ldflags=-checklinkname=0", "-count=1", target], cwd=source, check=True)
    subprocess.run([args.go, "build", *flags, "-ldflags=-s -w -checklinkname=0",
                    "-o", str(args.output.resolve()), target], cwd=source, check=True)
