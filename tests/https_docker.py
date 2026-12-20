"""Verify JWT and Redis TLS across two containerized hosts, using temporary credentials."""
import base64
from datetime import datetime, timedelta, timezone
import json
import os
from pathlib import Path
import ssl
import subprocess
import tempfile
import time
from urllib.error import HTTPError, URLError
from urllib.request import Request, urlopen
from uuid import uuid4

from cryptography import x509
from cryptography.hazmat.primitives import hashes, serialization
from cryptography.hazmat.primitives.asymmetric import padding, rsa
from cryptography.x509.oid import ExtendedKeyUsageOID, NameOID

ROOT = Path(__file__).resolve().parents[1]
ISSUER = "https://oidc:8443"
REDIS = "redis@sha256:7f7d30b7fdd09467bac58198a1f166dd69789d348d4fe859cccb20e0cf287fbe"
DOTNET = "mcr.microsoft.com/dotnet/aspnet@sha256:48d998547a4ababd526e52f9d11420393ca8671648025978813ec7f46feae8b4"
PYTHON = "python@sha256:3ed2b2d6f92e4b4fce1ae0ea0e6759f05799626387ec288962e947565ab7d3dc"


def docker(*args, env=None):
    """Run Docker and return stdout. Example: docker('port', name) returns the fixture's port."""
    return subprocess.run(["docker", *args], check=True, stdout=subprocess.PIPE, text=True, env=env).stdout.strip()


def base64url(value):
    """Encode test JWT fields. Example: binary data is converted to URL-safe text without padding."""
    return base64.urlsafe_b64encode(value).rstrip(b"=").decode("ascii")


def certificate(key, name, signer, issuer, ca=False):
    """Issue a short-lived fixture certificate. Example: the server cert covers localhost, oidc, and redis."""
    now = datetime.now(timezone.utc)
    subject = x509.Name([x509.NameAttribute(NameOID.COMMON_NAME, name)])
    builder = (x509.CertificateBuilder().subject_name(subject).issuer_name(issuer or subject)
               .public_key(key.public_key()).serial_number(x509.random_serial_number())
               .not_valid_before(now - timedelta(minutes=5)).not_valid_after(now + timedelta(hours=1))
               .add_extension(x509.BasicConstraints(ca=ca, path_length=None), critical=True))
    if not ca:
        builder = builder.add_extension(x509.SubjectAlternativeName([x509.DNSName(n) for n in ["localhost", "oidc", "redis"]]), False)
        builder = builder.add_extension(x509.ExtendedKeyUsage([ExtendedKeyUsageOID.SERVER_AUTH]), False)
    return builder.sign(signer, hashes.SHA256())


def fixture(path):
    """Write private, disposable TLS files and public OIDC metadata. Example: Redis trusts ca.pem on this network."""
    ca_key = rsa.generate_private_key(public_exponent=65537, key_size=2048)
    ca = certificate(ca_key, "TokenDB Fixture CA", ca_key, None, ca=True)
    server_key = rsa.generate_private_key(public_exponent=65537, key_size=2048)
    server = certificate(server_key, "localhost", ca_key, ca.subject)
    (path / "ca.pem").write_bytes(ca.public_bytes(serialization.Encoding.PEM))
    (path / "server.pem").write_bytes(server.public_bytes(serialization.Encoding.PEM))
    (path / "server.key").write_bytes(server_key.private_bytes(serialization.Encoding.PEM, serialization.PrivateFormat.PKCS8, serialization.NoEncryption()))
    key = rsa.generate_private_key(public_exponent=65537, key_size=2048)
    public = key.public_key().public_numbers()
    jwk = {"kty": "RSA", "use": "sig", "alg": "RS256", "kid": "fixture",
           "n": base64url(public.n.to_bytes(256, "big")), "e": base64url(public.e.to_bytes(3, "big"))}
    (path / "public/.well-known").mkdir(parents=True)
    (path / "public/.well-known/openid-configuration").write_text(json.dumps({"issuer": ISSUER, "jwks_uri": ISSUER + "/jwks.json"}))
    (path / "public/jwks.json").write_text(json.dumps({"keys": [jwk]}))
    return key


def jwt(key, tenant, sources, audience="tokendb-fixture", admin=False):
    """Sign a synthetic access token with the fixture issuer. Example: tenant B has the same subject but a separate scope."""
    fields = [{"alg": "RS256", "kid": "fixture"}, {"iss": ISSUER, "aud": audience, "sub": "demo",
              "tenant_id": tenant, "tokendb_source": sources, "exp": int(time.time()) + 600}]
    if admin:
        fields[1]["tokendb_admin"] = "true"
    message = ".".join(base64url(json.dumps(part).encode()) for part in fields).encode()
    return message.decode() + "." + base64url(key.sign(message, padding.PKCS1v15(), hashes.SHA256()))


def rpc(url, tls, bearer, method, params):
    """Send one Streamable HTTP MCP request. Example: missing bearer returns HTTP 401."""
    headers = {"Content-Type": "application/json", "Accept": "application/json, text/event-stream",
               "MCP-Protocol-Version": "2025-06-18"}
    if bearer is not None:
        headers["Authorization"] = "Bearer " + bearer
    body = json.dumps({"jsonrpc": "2.0", "id": 1, "method": method, "params": params}).encode()
    try:
        with urlopen(Request(url, body, headers), context=tls, timeout=12) as reply:
            if reply.headers.get_content_type() == "text/event-stream":
                for line in reply:
                    if line.startswith(b"data:"):
                        return reply.status, json.loads(line[5:])
            return reply.status, json.load(reply)
    except HTTPError as error:
        return error.code, None


def tool(url, tls, bearer, name, **args):
    """Call a tool and unwrap its response. Example: list_sources returns a structured list."""
    status, response = rpc(url, tls, bearer, "tools/call", {"name": name, "arguments": args})
    assert status == 200 and "result" in response, (status, response)
    return response["result"]["structuredContent"]


def probe(url, tls):
    """Wait for the HTTPS listener, then require JWT. Example: a startup connection refusal is retried."""
    for _ in range(40):
        try:
            status, _ = rpc(url, tls, None, "tools/list", {})
            assert status == 401, status
            return
        except URLError:
            time.sleep(0.25)
    raise RuntimeError("HTTPS host did not become ready")


def admin_request(url, tls, path, bearer=None, draft=None):
    """Read the admin UI or validate JSON over HTTPS. Example: a regular bearer receives 403 at /admin/policy."""
    headers = {} if bearer is None else {"Authorization": "Bearer " + bearer}
    body = None
    if draft is not None:
        headers["Content-Type"] = "application/json"
        body = json.dumps(draft).encode()
    try:
        with urlopen(Request(url.removesuffix("/mcp") + path, body, headers), context=tls, timeout=12) as reply:
            return reply.status, reply.read().decode()
    except HTTPError as error:
        return error.code, error.read().decode()


def check_admin(url, tls, key, regular):
    """Verify the panel and guarded policy APIs. Example: validating policy 2 leaves policy 1 active."""
    assert "Validasi rancangan" in admin_request(url, tls, "/admin")[1]
    assert admin_request(url, tls, "/admin/policy")[0] == 401
    assert admin_request(url, tls, "/admin/policy", regular)[0] == 403
    admin = jwt(key, "lab", [], admin=True)
    status, current = admin_request(url, tls, "/admin/policy", admin)
    assert status == 200 and json.loads(current)["policyVersion"] == 1
    assert "TOKENDB_DB_HR" not in current
    assert admin_request(url, tls, "/admin/policy/validate", admin, {"version": 1, "sources": []})[0] == 400
    assert admin_request(url, tls, "/admin/policy/validate", admin, {"version": 1, "policyVersion": 2, "sources": None})[0] == 400
    status, draft = admin_request(url, tls, "/admin/policy/validate", admin, {"version": 1, "policyVersion": 2, "sources": []})
    assert status == 200 and json.loads(draft) == {"valid": True, "policyVersion": 2}
    assert json.loads(admin_request(url, tls, "/admin/policy", admin)[1])["policyVersion"] == 1


def main():
    """Start two hosts sharing Redis TLS. Example: host B closes a scope created by host A."""
    prefix = "tokendb-https-" + uuid4().hex[:8]
    publish = ROOT / "src/TokenDB.Host/bin/publish-https"
    assert (publish / "TokenDB.Host.dll").exists(), "Publish the host first (see docs/deployment.md)."
    names = []
    with tempfile.TemporaryDirectory(prefix="tokendb-https-") as temp:
        tls_dir = Path(temp).resolve()
        key = fixture(tls_dir)
        tls = ssl.create_default_context(cafile=str(tls_dir / "ca.pem"))
        docker("network", "create", prefix)
        try:
            oidc = prefix + "-oidc"
            names.append(oidc)
            docker("run", "--rm", "-d", "--network", prefix, "--network-alias", "oidc", "--name", oidc,
                   "-v", f"{tls_dir}:/fixture:ro", "-v", f"{ROOT / 'tests/https_issuer.py'}:/issuer.py:ro", PYTHON, "python", "/issuer.py")
            redis = prefix + "-redis"
            names.append(redis)
            docker("run", "--rm", "-d", "--network", prefix, "--network-alias", "redis", "--name", redis,
                   "-v", f"{tls_dir}:/fixture:ro", REDIS, "redis-server", "--port", "0", "--tls-port", "6379", "--tls-auth-clients", "no",
                   "--tls-cert-file", "/fixture/server.pem", "--tls-key-file", "/fixture/server.key", "--tls-ca-cert-file", "/fixture/ca.pem",
                   "--save", "", "--appendonly", "no", "--maxmemory-policy", "noeviction")
            config = {"TOKENDB_TRANSPORT": "http", "TOKENDB_HTTP_URL": "https://0.0.0.0:8443", "TOKENDB_JWT_AUTHORITY": ISSUER,
                      "TOKENDB_JWT_AUDIENCE": "tokendb-fixture", "TOKENDB_REDIS": "redis:6379,ssl=true,sslHost=redis",
                      "TOKENDB_REDIS_NAMESPACE": prefix, "TOKENDB_CATALOG_PATH": "/catalog.json", "SSL_CERT_FILE": "/fixture/ca.pem",
                      "ASPNETCORE_Kestrel__Certificates__Default__Path": "/fixture/server.pem",
                      "ASPNETCORE_Kestrel__Certificates__Default__KeyPath": "/fixture/server.key"}
            urls = []
            for index in range(2):
                name = f"{prefix}-{index}"
                names.append(name)
                flags = [word for k in config for word in ("-e", k)]
                docker("run", "--rm", "-d", "--network", prefix, "--name", name, "-p", "127.0.0.1::8443", *flags,
                       "-v", f"{tls_dir}:/fixture:ro", "-v", f"{publish}:/app:ro",
                       "-v", f"{ROOT / 'config/catalog.example.json'}:/catalog.json:ro", DOTNET, "dotnet", "/app/TokenDB.Host.dll",
                       env={**os.environ, **config})
                port = docker("port", name, "8443/tcp").split(":")[-1]
                urls.append(f"https://localhost:{port}/mcp")
            a, b = urls
            probe(a, tls)
            probe(b, tls)
            valid, other = jwt(key, "lab", ["hr"]), jwt(key, "other", ["hr"])
            assert rpc(a, tls, jwt(key, "lab", ["hr"], "wrong"), "tools/list", {})[0] == 401
            assert tool(a, tls, valid, "list_sources") == {"sources": ["hr"]}
            assert tool(a, tls, jwt(key, "lab", []), "list_sources") == {"sources": []}
            check_admin(a, tls, key, valid)
            scope = tool(a, tls, valid, "create_scope")["scopeId"]
            assert tool(b, tls, other, "close_scope", scopeId=scope) == {"code": "SCOPE_FORBIDDEN"}
            assert tool(b, tls, valid, "close_scope", scopeId=scope) == {"closed": True}
            assert tool(a, tls, valid, "close_scope", scopeId=scope) == {"code": "SCOPE_EXPIRED"}
            docker("stop", redis)
            assert tool(b, tls, valid, "create_scope") == {"code": "TOKEN_STORE_UNAVAILABLE"}
            print("HTTPS/JWT + Redis TLS, two processes, policy admin: passed")
        except Exception:
            for name in names:
                subprocess.run(["docker", "logs", "--tail", "20", name], check=False)
            raise
        finally:
            for name in reversed(names):
                subprocess.run(["docker", "rm", "-f", name], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, check=False)
            docker("network", "rm", prefix)


if __name__ == "__main__":
    main()
