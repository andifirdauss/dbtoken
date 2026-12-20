"""Exercise the installed tool with an isolated, disposable profile."""
import json
import os
from pathlib import Path
import subprocess
import sys
import tempfile
from urllib.error import HTTPError
from urllib.request import Request, urlopen

from smoke_mcp import collect, request, send
import queue
import threading
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer


class RouterFixture(BaseHTTPRequestHandler):
    """Return deterministic 9router-compatible classification for synthetic metadata."""

    def do_POST(self):
        """Check outbound metadata and return actions. Example: nik gets TOKENIZE; other columns are denied."""
        payload = json.loads(self.rfile.read(int(self.headers["Content-Length"])))
        columns = json.loads(payload["messages"][1]["content"])
        assert self.path == "/v1/chat/completions" and self.headers["Authorization"] == "Bearer fixture-key"
        assert all(set(c) == {"schema", "table", "column", "type", "canTokenize"} for c in columns)
        assert "0012345678901234" not in json.dumps(payload)
        actions = ["ALLOW" if payload["model"] == "invalid" else "TOKENIZE" if c["column"] == "nik" else "DENY" for c in columns]
        data = json.dumps({"choices": [{"message": {"content": json.dumps({"actions": actions})}}]}).encode()
        self.send_response(200)
        self.end_headers()
        self.wfile.write(data)


def check_scan(url, key, provider, schema, router_url):
    """Verify scan modes and no implicit saving. Example: AI scan returns a token draft without writing the profile."""
    scan = {"provider": provider, "source": "hr", "secretReference": "TOKENDB_DB_HR", "schema": schema}
    status, body = api(url, "/api/scan", key, {**scan, "inventoryOnly": True})
    assert status == 200 and set(json.loads(body)) == {"inventory"}, body
    status, body = api(url, "/api/scan", key, scan)
    assert status == 200, body
    result = json.loads(body)
    assert {"approved_employee", "approved_attendance"}.issubset(t["name"] for t in result["source"]["tables"]), result
    assert all(c["action"] == "Redact" and not c["filterEnabled"] for t in result["source"]["tables"] for c in t["columns"])
    scan.update(aiProvider="9router", model="demo")
    assert api(url, "/api/scan", key, scan)[0] == 400
    scan["allowMetadataSharing"] = True
    scan["aiUrl"] = router_url
    assert json.loads(api(url, "/api/scan", key, {**scan, "aiUrl": "https://example.com/v1/chat/completions"})[1])["code"] == "INVALID_AI_ENDPOINT"
    status, body = api(url, "/api/scan", key, scan)
    assert status == 200, body
    assert any(c["name"] == "nik" and c["action"] == "Tokenize" for t in json.loads(body)["source"]["tables"] for c in t["columns"])
    scan["model"] = "invalid"
    assert json.loads(api(url, "/api/scan", key, scan)[1])["code"] == "INVALID_AI_RESPONSE"
    assert json.loads(api(url, "/api/catalog", key)[1])["sources"] == []


def api(url, path, key=None, data=None):
    """Call the loopback API. Example: GET without the setup key returns 403."""
    headers = {} if key is None else {"X-TokenDB-Setup": key}
    if data is not None:
        headers["Content-Type"] = "application/json"
        data = json.dumps(data).encode()
    try:
        with urlopen(Request(url + path, data=data, headers=headers), timeout=10) as response:
            return response.status, response.read()
    except HTTPError as error:
        return error.code, error.read()


def main():
    """Save a synthetic profile, then read it from an installed MCP process. Example: list_sources returns hr."""
    tool = str(Path(sys.argv[1]).resolve())
    catalog = {"version": 1, "policyVersion": 1, "sources": [{"id": "hr", "provider": "SqlServer",
        "secretReference": "TOKENDB_DB_HR", "tables": [{"id": "employee", "schema": "dbo",
        "name": "approved_employee", "columns": [{"name": "nik", "action": "TOKENIZE", "group": "NIK"}]}]}]}
    live = sys.argv[2:] == ["--live"]
    if live:
        assert os.environ.get("TOKENDB_DB_HR"), "Set the fixture connection first"
        if fixture := os.environ.get("TOKENDB_TEST_CATALOG"):
            catalog = json.loads(Path(fixture).read_text())
            catalog["policyVersion"] = 1
            catalog["sources"][0]["tables"] = catalog["sources"][0]["tables"][:1]
    with tempfile.TemporaryDirectory(prefix="tokendb-setup-") as profile, ThreadingHTTPServer(("127.0.0.1", 0), RouterFixture) as router:
        threading.Thread(target=router.serve_forever, daemon=True).start()
        env = {**os.environ, "TOKENDB_PROFILE_DIR": profile, "TOKENDB_9ROUTER_API_KEY": "fixture-key",
               "TOKENDB_9ROUTER_URL": f"http://127.0.0.1:{router.server_port}/v1/chat/completions"}
        for key in ("TOKENDB_CATALOG_PATH", "TOKENDB_TRANSPORT", "TOKENDB_REDIS"):
            env.pop(key, None)
        if not live:
            env.pop("TOKENDB_DB_HR", None)
        with subprocess.Popen([tool, "--no-browser"], stdout=subprocess.PIPE, text=True, env=env) as dashboard:
            try:
                output = queue.Queue()
                threading.Thread(target=collect, args=(dashboard.stdout, output), daemon=True).start()
                line = output.get(timeout=20)
                assert line and line.startswith("TokenDB setup: "), line
                url, key = line.strip().removeprefix("TokenDB setup: ").split("/#")
                assert url.startswith("http://127.0.0.1:")
                page = api(url, "/")[1]
                assert b"Simpan profil" in page and b'/bootstrap.min.css' in page
                assert b'id="databaseTable"' in page and b'id="tableId"' not in page
                assert b"Bootstrap  v5.3.8" in api(url, "/bootstrap.min.css")[1]
                assert api(url, "/setup.js")[0] == 200
                assert api(url, "/api/catalog")[0] == 403
                assert api(url, "/api/catalog", key, {"version": 666})[0] == 400
                status, body = api(url, "/api/test", key, catalog)
                if live:
                    assert status == 200 and "nik" in json.loads(body)["columns"], body
                    source = catalog["sources"][0]
                    check_scan(url, key, source["provider"], source["tables"][0]["schema"], env["TOKENDB_9ROUTER_URL"])
                else:
                    assert status == 400 and json.loads(body)["code"] == "DATABASE_SECRET_UNAVAILABLE"
                assert api(url, "/api/catalog", key, catalog)[0] == 200
                assert api(url, "/api/catalog", key, catalog)[0] == 409
                assert json.loads(api(url, "/api/catalog", key)[1]) == catalog
            finally:
                dashboard.terminate()

        with subprocess.Popen([tool, "mcp"], stdin=subprocess.PIPE, stdout=subprocess.PIPE,
                              text=True, env=env) as host:
            try:
                output = queue.Queue()
                threading.Thread(target=collect, args=(host.stdout, output), daemon=True).start()
                request(host, output, 1, "initialize", {"protocolVersion": "2025-06-18", "capabilities": {},
                    "clientInfo": {"name": "Setup smoke", "version": "1"}})
                send(host, {"method": "notifications/initialized"})
                sources = request(host, output, 2, "tools/call", {"name": "list_sources", "arguments": {}})
                assert sources["structuredContent"] == {"sources": ["hr"]}
                host.stdin.close()
                assert host.wait(timeout=10) == 0
            finally:
                if host.poll() is None:
                    host.kill()
        router.shutdown()
    print("Installed TokenDB setup and MCP passed")


if __name__ == "__main__":
    main()
