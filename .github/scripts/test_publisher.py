"""Exercise the actual VSIX publisher with a loopback-only authentication stub."""

from http.server import BaseHTTPRequestHandler, HTTPServer
import os
from pathlib import Path
import subprocess
import sys
from threading import Thread
from urllib.parse import urlsplit


class RejectAuthentication(BaseHTTPRequestHandler):
    def do_GET(self):
        if urlsplit(self.path).path.lower().endswith("/_apis/connectiondata"):
            self.server.connection_attempted = True
        self.send_error(403, "Intentional VSIX publisher test rejection")


def check_publisher(tool):
    package, = Path("bin/Release").glob("*.vsix")
    with HTTPServer(("127.0.0.1", 0), RejectAuthentication) as server:
        server.connection_attempted = False
        thread = Thread(target=server.serve_forever, daemon=True)
        thread.start()
        try:
            result = subprocess.run(
                [tool, "publish", "-marketplaceUrl", f"http://127.0.0.1:{server.server_port}/",
                 "-personalAccessToken", "local-test-only", "-payload", str(package),
                 "-publishManifest", ".github/marketplace.json"],
                # The VSS client rejects HTTP before sending even a dummy token.
                # Scope the opt-in to this child and its fixed loopback URL only.
                env={**os.environ, "VSS_ALLOW_UNSAFE_BASICAUTH": "true"},
                stdout=subprocess.PIPE, stderr=subprocess.STDOUT, timeout=60, check=False,
            )
        finally:
            server.shutdown()
            thread.join()

    # A missing assembly also causes an authentication error, before any HTTP request.
    if (not server.connection_attempted or result.returncode != 31
            or b"VsixPub0031" not in result.stdout):
        detail = " ".join(result.stdout.decode(errors="replace").split())[:600]
        raise SystemExit(f"::error::Publisher authentication probe failed (HTTP request observed: "
                         f"{server.connection_attempted}, exit code: {result.returncode}): {detail}")
    print("VsixPublisher reached the local authentication endpoint and handled the rejection.")


if __name__ == "__main__":
    check_publisher(sys.argv[1])
