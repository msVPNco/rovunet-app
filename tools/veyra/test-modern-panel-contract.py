"""Cross-repository proof: actual new panel plan -> actual app runtime JSON."""
from pathlib import Path
from urllib.parse import urlsplit, parse_qs, unquote
import json, os, subprocess, tempfile
ROOT=Path.cwd()
with tempfile.TemporaryDirectory() as temp:
    root=Path(temp)
    panel=root/"panel"
    subprocess.run(["go","build","-o",str(panel),"."],cwd=ROOT/"panel-contract",check=True)
    for protocol in ("trusttunnel","trusttunnel-quic"):
        target=root/protocol
        subprocess.run([str(panel),"core-plan","--protocol",protocol,"--host","vpn.example.test","--port","8443","--sni","vpn.example.test","--cert","/fixture/cert.pem","--key","/fixture/key.pem","--output",str(target)],check=True)
        link=target/"device-001.txt"
        output=target/"android-runtime.json"
        subprocess.run(["java","-cp",os.environ["CORE_TEST_JAR"]+":"+os.environ["KOTLIN_JARS"]+"/*","CoreFixtureKt",str(link),str(output),"18089"],check=True)
        profile=json.loads(output.read_text())["outbounds"][0]
        listener=json.loads((target/"server.json").read_text())["listeners"][0]
        user=listener["users"][0]
        proxy=profile["settings"]
        quic=protocol.endswith("-quic")
        assert profile["protocol"]=="trusttunnel"
        assert proxy["username"]==user["username"] and proxy["password"]==user["password"]
        assert proxy["sni"]=="vpn.example.test" and proxy["skip-cert-verify"] is False
        assert proxy["quic"] is quic and proxy["udp"] is True
        assert listener["network"]==(["udp"] if quic else ["tcp"])
        print(protocol+": generated panel account imported with matching credentials, transport and strict TLS")
