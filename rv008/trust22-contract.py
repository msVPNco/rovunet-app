"""Verify actual panel exporter against Windows profile parser and runtime."""
from pathlib import Path
import tempfile, subprocess, json, os
root=Path.cwd()
for protocol in ("trusttunnel","trusttunnel-quic"):
        target=root/"panel-contract-fixtures"/protocol
        raw=(target/"device-001.txt").read_text().strip()
        core=root/"work8/source/tests/Rovunet.Tests/bin/Release/net10.0/Rovunet.Tests.dll"
        p=subprocess.run(["dotnet",str(core),"--trust22-runtime"],input=raw,encoding="utf-8",capture_output=True,check=True)
        proxy=json.loads(p.stdout)["outbounds"][0]["settings"]
        listener=json.loads((target/"server.json").read_text())["listeners"][0]
        user=listener["users"][0]
        quic=protocol.endswith("-quic")
        assert proxy["username"]==user["username"] and proxy["password"]==user["password"]
        assert proxy["sni"]=="vpn.example.test" and proxy["skip-cert-verify"] is False
        assert proxy["quic"] is quic and proxy["udp"] is True
        assert listener["network"]==(["udp"] if quic else ["tcp"])
        print(protocol+": actual panel export imported by Windows with exact account and secure transport")
(root/"work8/reports/trust22-contract.json").write_text(json.dumps({"passed":True,"modes":["HTTP/2","HTTP/3"]}))
