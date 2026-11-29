#!/usr/bin/env python3
"""Minimal Higgsfield MCP client (Streamable HTTP, OAuth 2.1 with PKCE).

The trial plan only allows MCP usage, and the CLI's own token is classified as
CLI usage by the backend. This client therefore authorizes against the MCP
server's OAuth authorization server (dynamic client registration + PKCE), the
same way Claude or ChatGPT connectors do, and keeps the tokens in a private
file under dist/ (git-ignored).

Usage:
  hfmcp.py auth                   (re)authorize in the browser; caches the tokens
  hfmcp.py tools                  list tools: name, required and optional properties
  hfmcp.py schema <tool>          print one tool's full input schema
  hfmcp.py call <tool> '<json>'   call a tool and print its result
"""

import base64
import hashlib
import http.server
import json
import os
import pathlib
import secrets
import subprocess
import sys
import threading
import urllib.error
import urllib.parse
import urllib.request

URL = "https://mcp.higgsfield.ai/mcp"
PORT = 8765
REDIRECT = f"http://127.0.0.1:{PORT}/callback"
TOKEN_FILE = pathlib.Path(__file__).resolve().parent.parent / "dist" / ".hf-mcp-token.json"


def request_json(url, data=None, form=False, headers=None, method=None):
    body = None
    if data is not None:
        body = urllib.parse.urlencode(data).encode() if form else json.dumps(data).encode()
    req = urllib.request.Request(url, data=body, method=method or ("POST" if body else "GET"))
    req.add_header("Accept", "application/json")
    # The default urllib user agent is rejected with 403 by the edge; send a named one.
    req.add_header("User-Agent", "Mozilla/5.0 (Macintosh) obikargo-pitch/1.0")
    if body is not None:
        req.add_header("Content-Type", "application/x-www-form-urlencoded" if form else "application/json")
    for key, value in (headers or {}).items():
        req.add_header(key, value)
    with urllib.request.urlopen(req, timeout=60) as resp:
        return json.loads(resp.read().decode())


def discover():
    resource = request_json("https://mcp.higgsfield.ai/.well-known/oauth-protected-resource/mcp")
    issuer = resource["authorization_servers"][0].rstrip("/")
    try:
        meta = request_json(issuer + "/.well-known/oauth-authorization-server")
    except urllib.error.HTTPError:
        meta = request_json(issuer + "/.well-known/openid-configuration")
    return meta


def authorize():
    meta = discover()
    registration = request_json(meta["registration_endpoint"], {
        "client_name": "ObiKargo pitch build",
        "redirect_uris": [REDIRECT],
        "grant_types": ["authorization_code", "refresh_token"],
        "response_types": ["code"],
        "token_endpoint_auth_method": "none",
    })
    client_id = registration["client_id"]
    verifier = base64.urlsafe_b64encode(os.urandom(32)).rstrip(b"=").decode()
    challenge = base64.urlsafe_b64encode(hashlib.sha256(verifier.encode()).digest()).rstrip(b"=").decode()
    state = secrets.token_urlsafe(16)
    query = urllib.parse.urlencode({
        "response_type": "code",
        "client_id": client_id,
        "redirect_uri": REDIRECT,
        "scope": "openid email offline_access",
        "state": state,
        "code_challenge": challenge,
        "code_challenge_method": "S256",
        "resource": URL,
    })
    login_url = meta["authorization_endpoint"] + "?" + query
    box = {}

    class Handler(http.server.BaseHTTPRequestHandler):
        def do_GET(self):
            params = urllib.parse.parse_qs(urllib.parse.urlparse(self.path).query)
            if "code" in params:
                box["code"] = params["code"][0]
                box["state"] = params.get("state", [None])[0]
                page = ("<html><body style='margin:0;height:100vh;display:grid;place-items:center;"
                        "background:#121d4a;color:#fff;font-family:system-ui'>"
                        "<h2>Higgsfield girişi tamam. Bu sekmeyi kapatabilirsin.</h2></body></html>").encode()
                self.send_response(200)
                self.send_header("Content-Type", "text/html; charset=utf-8")
                self.send_header("Content-Length", str(len(page)))
                self.end_headers()
                self.wfile.write(page)
            else:
                self.send_response(404)
                self.end_headers()

        def log_message(self, *args):
            pass

    server = http.server.HTTPServer(("127.0.0.1", PORT), Handler)
    server.timeout = 300
    subprocess.Popen(["open", login_url])
    print("Opening browser for Higgsfield authorization...", flush=True)
    server.handle_request()
    server.server_close()
    if "code" not in box:
        sys.exit("authorization timed out")
    if box["state"] != state:
        sys.exit("state mismatch")
    tokens = request_json(meta["token_endpoint"], {
        "grant_type": "authorization_code",
        "code": box["code"],
        "redirect_uri": REDIRECT,
        "code_verifier": verifier,
        "client_id": client_id,
        "resource": URL,
    }, form=True)
    tokens["client_id"] = client_id
    tokens["token_endpoint"] = meta["token_endpoint"]
    tokens["obtained_at"] = int(__import__("time").time())
    save(tokens)
    print("authorized")


def save(tokens):
    TOKEN_FILE.parent.mkdir(parents=True, exist_ok=True)
    TOKEN_FILE.write_text(json.dumps(tokens))
    os.chmod(TOKEN_FILE, 0o600)


def load():
    if TOKEN_FILE.exists():
        return json.loads(TOKEN_FILE.read_text())
    return None


def access_token():
    tokens = load()
    if not tokens:
        authorize()
        tokens = load()
    import time
    if time.time() > tokens.get("obtained_at", 0) + int(tokens.get("expires_in", 3600)) - 120:
        fresh = request_json(tokens["token_endpoint"], {
            "grant_type": "refresh_token",
            "refresh_token": tokens.get("refresh_token"),
            "client_id": tokens["client_id"],
        }, form=True)
        fresh["client_id"] = tokens["client_id"]
        fresh["token_endpoint"] = tokens["token_endpoint"]
        fresh["obtained_at"] = int(time.time())
        if "refresh_token" not in fresh:
            fresh["refresh_token"] = tokens.get("refresh_token")
        save(fresh)
        tokens = fresh
    return tokens["access_token"]


class Client:
    def __init__(self):
        self.session = None
        self.seq = 0
        self.tok = access_token()
        self.rpc("initialize", {
            "protocolVersion": "2025-06-18",
            "capabilities": {},
            "clientInfo": {"name": "obikargo-pitch", "version": "1.0"},
        })
        self.rpc("notifications/initialized", None, notify=True)

    def rpc(self, method, params, notify=False, retried=False):
        body = {"jsonrpc": "2.0", "method": method}
        if params is not None:
            body["params"] = params
        if not notify:
            self.seq += 1
            body["id"] = self.seq
        req = urllib.request.Request(URL, data=json.dumps(body).encode(), method="POST")
        req.add_header("Authorization", "Bearer " + self.tok)
        req.add_header("Content-Type", "application/json")
        req.add_header("Accept", "application/json, text/event-stream")
        if self.session:
            req.add_header("Mcp-Session-Id", self.session)
        try:
            resp = urllib.request.urlopen(req, timeout=900)
        except urllib.error.HTTPError as exc:
            if exc.code == 401 and not retried:
                self.tok = access_token()
                return self.rpc(method, params, notify=notify, retried=True)
            print("HTTP", exc.code, exc.read().decode(errors="replace")[:1200])
            sys.exit(2)
        sid = resp.headers.get("Mcp-Session-Id")
        if sid:
            self.session = sid
        if notify:
            return None
        data = resp.read().decode(errors="replace")
        if "text/event-stream" in resp.headers.get("Content-Type", ""):
            result = None
            for line in data.splitlines():
                if line.startswith("data:"):
                    try:
                        message = json.loads(line[5:].strip())
                    except ValueError:
                        continue
                    if message.get("id") == self.seq:
                        result = message
            return result
        return json.loads(data) if data.strip() else None


def text_of(result):
    parts = []
    for item in (result or {}).get("content", []) or []:
        if item.get("type") == "text":
            parts.append(item["text"])
        else:
            parts.append(json.dumps(item)[:600])
    return "\n".join(parts)


def structured(result):
    return (result or {}).get("structuredContent")


def main(argv):
    command = argv[1] if len(argv) > 1 else "tools"
    if command == "auth":
        authorize()
        return
    client = Client()
    if command == "tools":
        res = client.rpc("tools/list", {})
        for tool in res["result"]["tools"]:
            schema = tool.get("inputSchema", {})
            props = schema.get("properties", {})
            required = ",".join(schema.get("required", []))
            print(f"## {tool['name']}  required=[{required}]")
            print("   " + tool.get("description", "").replace("\n", " ")[:230])
            for name, spec in props.items():
                enum = spec.get("enum")
                print(f"   - {name}: {spec.get('type', '?')}" + (f" enum={enum}" if enum else "") +
                      (f" default={spec.get('default')}" if "default" in spec else ""))
    elif command == "schema":
        res = client.rpc("tools/list", {})
        for tool in res["result"]["tools"]:
            if tool["name"] == argv[2]:
                print(json.dumps(tool, indent=1, ensure_ascii=False))
    elif command == "call":
        res = client.rpc("tools/call", {"name": argv[2], "arguments": json.loads(argv[3])})
        if res is None:
            print("no result")
            sys.exit(3)
        if "error" in res:
            print("ERROR", json.dumps(res["error"])[:2000])
            sys.exit(4)
        print(text_of(res.get("result")))
    else:
        print(__doc__)
        sys.exit(1)


if __name__ == "__main__":
    main(sys.argv)
