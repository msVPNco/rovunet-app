#!/usr/bin/env python3
"""Exercise the installed macOS service on a disposable GitHub-hosted runner."""

import hashlib
import http.server
import json
import os
from pathlib import Path
import secrets
import select
import socket
import socketserver
import ssl
import struct
import subprocess
import tempfile
import threading
import time


APP = Path("/Applications/Rovunet.app/Contents")
TARGET = "203.0.113.19"
HOST = "tun-smoke.invalid"
PAYLOAD = secrets.token_bytes(128 * 1024)


def require(condition, message):
    if not condition:
        raise RuntimeError(message)


def command(*args, timeout=15):
    return subprocess.check_output(args, timeout=timeout)


def route_interface():
    output = command("/sbin/route", "-n", "get", TARGET).decode()
    return next(line.split()[1] for line in output.splitlines()
                if line.strip().startswith("interface:"))


def read_pipe(stream, size, deadline):
    result = bytearray()
    while len(result) < size:
        remaining = max(0, deadline - time.monotonic())
        require(select.select([stream], [], [], remaining)[0], "TUN reply timeout")
        chunk = stream.read(size - len(result))
        require(chunk, "TUN client closed its reply pipe")
        result.extend(chunk)
    return result


def exchange(client, timeout=8, **request):
    payload = json.dumps(request).encode()
    client.stdin.write(struct.pack("<I", len(payload)) + payload)
    client.stdin.flush()
    deadline = time.monotonic() + timeout
    size, = struct.unpack("<I", read_pipe(client.stdout, 4, deadline))
    require(0 < size <= 16384, "Invalid TUN reply size")
    return json.loads(read_pipe(client.stdout, size, deadline))


def tun_client():
    return subprocess.Popen([APP / "MacOS/engines/rovunet-tun", "--client"],
                            stdin=subprocess.PIPE, stdout=subprocess.PIPE, bufsize=0)


class Origin(http.server.BaseHTTPRequestHandler):
    def do_GET(self):
        self.send_response(200)
        self.send_header("Content-Length", str(len(PAYLOAD)))
        self.end_headers()
        self.wfile.write(PAYLOAD)

    def log_message(self, *_args):
        pass


class Relay(socketserver.StreamRequestHandler):
    """An authenticated SOCKS relay with exactly one permitted destination."""

    def take(self, size):
        data = self.rfile.read(size)
        if len(data) != size:
            raise EOFError
        return data

    def handle(self):
        self.request.settimeout(10)
        try:
            version, methods = self.take(2)
            if version != 5 or 2 not in self.take(methods):
                return
            self.wfile.write(b"\x05\x02")
            version, length = self.take(2)
            user = self.take(length)
            password = self.take(self.take(1)[0])
            if version != 1 or (user, password) != self.server.credentials:
                self.wfile.write(b"\x01\x01")
                return
            self.wfile.write(b"\x01\x00")
            # TUN startup also opens an authentication-only connection.
            version, operation, _, address_type = self.take(4)
            if (version, operation, address_type) != (5, 1, 1):
                return
            address = socket.inet_ntoa(self.take(4))
            port, = struct.unpack("!H", self.take(2))
            if (address, port) != (TARGET, 443):
                self.wfile.write(b"\x05\x02\x00\x01" + bytes(6))
                return
            with socket.create_connection(self.server.origin, timeout=8) as upstream:
                self.wfile.write(b"\x05\x00\x00\x01" + bytes(6))
                self.server.target_seen.set()
                while ready := select.select([self.request, upstream], [], [], 8)[0]:
                    for source in ready:
                        packet = source.recv(65536)
                        if not packet:
                            return
                        destination = upstream if source is self.request else self.request
                        destination.sendall(packet)
        except (EOFError, OSError):
            return


def test_tls_through_tun(relay, certificate, original_interface):
    user, password = (value.decode() for value in relay.credentials)
    with tun_client() as client:
        try:
            ready = exchange(client, timeout=40, Action="start", SocksPort=relay.server_address[1],
                             SocksUser=user, SocksPassword=password, KillSwitch=False)
            require(ready["State"] == "active" and ready["DNS"] and ready["IPv6"],
                    f"TUN activation failed: {ready['Error']}")
            interface = ready["Interface"]
            require(interface.startswith("utun") and route_interface() == interface,
                    "Fixture destination was not routed through the new utun device")
            body = command("/usr/bin/curl", "-q", "--noproxy", "*", "--silent", "--show-error",
                           "--fail", "--max-time", "8", "--cacert", certificate, "--resolve",
                           f"{HOST}:443:{TARGET}", f"https://{HOST}/", timeout=10)
            require(relay.target_seen.is_set(), "Fixture did not cross the authenticated SOCKS relay")
            require(body == PAYLOAD, "TLS response body did not match")
            stopped = exchange(client, timeout=10, Action="stop")
            require(stopped["State"] == "disconnected", f"TUN stop failed: {stopped['Error']}")
        finally:
            client.stdin.close()
            try:
                client.wait(timeout=10)
            except subprocess.TimeoutExpired:
                client.kill()
                client.wait()
    require(interface not in command("/sbin/ifconfig", "-l").decode().split(),
            "TUN interface survived disconnect")
    require(route_interface() == original_interface, "Original route was not restored")
    print(json.dumps({"interface": interface, "https_bytes": len(body),
                      "sha256": hashlib.sha256(body).hexdigest(), "route_restored": True}))


def main():
    require(os.environ.get("GITHUB_ACTIONS") == "true"
            and os.environ.get("RUNNER_ENVIRONMENT") == "github-hosted",
            "This test changes routes and must run on a disposable GitHub-hosted runner")
    require(os.geteuid() == Path("/dev/console").stat().st_uid and os.geteuid() >= 500,
            "The signed client must run as the macOS console user")
    original_interface = route_interface()
    with tun_client() as client:
        status = exchange(client, Action="status")
        require(status["State"] == "available", f"TUN service unavailable: {status['Error']}")

    with tempfile.TemporaryDirectory(prefix="rovunet-tun-tls-") as temp:
        certificate, key = (Path(temp) / name for name in ("certificate.pem", "key.pem"))
        config = Path(temp) / "openssl.cnf"
        config.write_text(f"[req]\nprompt=no\ndistinguished_name=dn\nx509_extensions=ext\n"
                          f"[dn]\nCN={HOST}\n[ext]\nsubjectAltName=DNS:{HOST}\n"
                          "basicConstraints=critical,CA:TRUE\n")
        subprocess.run(["/usr/bin/openssl", "req", "-x509", "-nodes", "-newkey", "rsa:2048",
                        "-days", "1", "-config", config, "-keyout", key, "-out", certificate],
                       check=True, timeout=15, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
        tls = ssl.SSLContext(ssl.PROTOCOL_TLS_SERVER)
        tls.load_cert_chain(certificate, key)
        with (http.server.ThreadingHTTPServer(("127.0.0.1", 0), Origin) as origin,
              socketserver.ThreadingTCPServer(("127.0.0.1", 0), Relay) as relay):
            origin.socket = tls.wrap_socket(origin.socket, server_side=True)
            relay.daemon_threads = True
            relay.credentials = tuple(secrets.token_hex(32).encode() for _ in range(2))
            relay.origin = origin.server_address
            relay.target_seen = threading.Event()
            for server in (origin, relay):
                threading.Thread(target=server.serve_forever, daemon=True).start()
            try:
                test_tls_through_tun(relay, certificate, original_interface)
            finally:
                relay.shutdown()
                origin.shutdown()


if __name__ == "__main__":
    main()
