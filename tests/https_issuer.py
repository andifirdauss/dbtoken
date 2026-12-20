"""Serve only the synthetic OIDC documents on the private Docker test network."""
import ssl
from functools import partial
from http.server import SimpleHTTPRequestHandler, ThreadingHTTPServer

if __name__ == "__main__":
    server = ThreadingHTTPServer(("0.0.0.0", 8443), partial(SimpleHTTPRequestHandler, directory="/fixture/public"))
    tls = ssl.SSLContext(ssl.PROTOCOL_TLS_SERVER)
    tls.load_cert_chain("/fixture/server.pem", "/fixture/server.key")
    server.socket = tls.wrap_socket(server.socket, server_side=True)
    server.serve_forever()
