#!/usr/bin/env python3
"""Smitch V4 launcher: starts V3 control and the untouched developer controller."""
from __future__ import annotations
import json
import socket
import subprocess
import sys
import threading
import time
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from urllib.parse import urlparse

ROOT = Path(__file__).resolve().parent
V3_DIR = ROOT / "smitchv3"
V3_SCRIPT = V3_DIR / "server.py"
DEV_DIR = ROOT / "dev-tools"
DEV_SCRIPT = DEV_DIR / "server.py"
V3_HOST, V3_PORT = "127.0.0.1", 8011
DEV_HOST, DEV_PORT = "127.0.0.1", 8000
HUB_HOST, HUB_PORT = "127.0.0.1", 8003
_children: dict[str, subprocess.Popen] = {}
_lock = threading.Lock()

PAGE = r'''<!doctype html>
<html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>Smitch V4 · Control Hub</title>
<style>
:root{color-scheme:dark;--bg:#0b0f17;--panel:#151c29;--line:#2a3548;--muted:#9baac0;--text:#f2f6ff;--blue:#91b9ff;--green:#6fe0ad}*{box-sizing:border-box}body{margin:0;background:radial-gradient(ellipse at 50% -10%,#263858,transparent 55%),var(--bg);color:var(--text);font:15px/1.55 'Segoe UI',system-ui,sans-serif;min-height:100vh;padding:28px 16px}.wrap{max-width:860px;margin:auto}.top{display:flex;align-items:center;justify-content:space-between;gap:20px;margin:8px 0 26px}.title{display:flex;align-items:center;gap:14px}.icon{width:48px;height:48px;border-radius:16px;display:grid;place-items:center;background:linear-gradient(140deg,#5274d5,#8f76e4);font-size:24px}h1{font-size:22px;margin:0;letter-spacing:.08em}.sub{color:var(--muted);font-size:13px}.pill{border:1px solid var(--line);border-radius:99px;padding:7px 12px;color:var(--muted);font-size:12px}.grid{display:grid;grid-template-columns:1.2fr .8fr;gap:15px}.card{background:linear-gradient(145deg,#1a2231,#121823);border:1px solid var(--line);border-radius:22px;padding:22px;box-shadow:0 18px 45px #0003}.main{grid-row:span 2;display:flex;flex-direction:column;justify-content:space-between;min-height:330px}.eyebrow{text-transform:uppercase;letter-spacing:.09em;font-size:11px;color:var(--blue);font-weight:700}.card h2{font-size:19px;margin:9px 0 5px}.card p{color:var(--muted);font-size:13px;margin:0 0 20px}.btn{display:inline-flex;justify-content:center;align-items:center;gap:8px;padding:12px 17px;border:1px solid #405a7b;border-radius:12px;background:#273a56;color:var(--text);text-decoration:none;font-weight:650;cursor:pointer}.btn:hover{border-color:var(--blue);transform:translateY(-1px)}.primary{background:linear-gradient(135deg,#456cc0,#635ab9);border-color:#7188d8}.status-list{display:grid;gap:8px;margin-top:20px}.status-row{display:flex;justify-content:space-between;gap:15px;padding:9px 11px;border-radius:10px;background:#0d131e;font-size:12px;color:var(--muted)}.state{color:var(--text)}.note{font-size:11px!important;margin:15px 0 0!important}.footer{color:#6f7d92;font-size:11px;text-align:center;margin:20px}@media(max-width:650px){body{padding:18px 12px}.grid{grid-template-columns:1fr}.main{grid-row:auto;min-height:260px}.top{align-items:flex-start;flex-direction:column}}
</style></head><body><main class="wrap"><header class="top"><div class="title"><div class="icon">✦</div><div><h1>SMITCH V4</h1><div class="sub">One launch point for everyday control and device setup</div></div></div><div class="pill" id="hubStatus">Services ready on demand</div></header>
<div class="grid"><section class="card main"><div><div class="eyebrow">Everyday control</div><h2>Smitch V3</h2><p>Open the color wheel, white temperature dial, brightness, presets, and connection settings. V4 starts both local services together so Developer Tools is ready when needed.</p><a class="btn primary" id="launch" href="/launch">Start both &amp; open V3 →</a><div class="status-list"><div class="status-row"><span>V3 color controller</span><span class="state" id="v3State">Checking…</span></div><div class="status-row"><span>Developer tools</span><span class="state" id="devState">Checking…</span></div></div></div><p class="note">Bulb commands still use its local Wi‑Fi. Connect this laptop to the bulb network before changing lights.</p></section>
<section class="card"><div class="eyebrow">Setup and recovery</div><h2>Developer Tools</h2><p>Power, recovery, firmware follow-up, and direct bulb setup controls from SmitchLocalCopy.</p><a class="btn" id="devLink" href="http://127.0.0.1:8000/" target="_blank" rel="noopener">Open Dev Tools ↗</a></section>
<section class="card"><div class="eyebrow">How V4 works</div><h2>Separate workspaces</h2><p>V4 contains its own V3 interface copy. The existing SmitchLocalCopy folder is launched as-is for developer controls.</p><a class="btn" href="http://127.0.0.1:8011/" target="_blank" rel="noopener">Open V3 directly ↗</a></section></div><footer class="footer">Smitch V4 launcher · V3 on 8011 · Dev Tools on 8000</footer></main>
<script>
const $=id=>document.getElementById(id);async function status(){try{const r=await fetch('/api/status');const d=await r.json();$('v3State').textContent=d.v3?'Running':'Stopped';$('devState').textContent=d.dev?'Running':'Stopped';$('hubStatus').textContent=d.v3&&d.dev?'Both services running':'Ready to start both'}catch{$('hubStatus').textContent='Launcher error'}}
$('launch').onclick=async e=>{e.preventDefault();$('hubStatus').textContent='Starting both services…';$('launch').textContent='Starting…';$('launch').style.pointerEvents='none';try{const r=await fetch('/api/start',{method:'POST'});const d=await r.json();if(!d.success)throw new Error(d.error||'Startup failed');$('hubStatus').textContent='Both ready · opening V3';setTimeout(()=>location.href='http://127.0.0.1:8011/',700)}catch(err){$('hubStatus').textContent='Could not start: '+err.message;$('launch').textContent='Retry start';$('launch').style.pointerEvents='auto'}};status();setInterval(status,3000);
</script></body></html>'''

def listening(host: str, port: int) -> bool:
    try:
        with socket.create_connection((host, port), timeout=0.35):
            return True
    except OSError:
        return False

def start_service(name: str, script: Path, cwd: Path, host: str, port: int) -> dict:
    if listening(host, port):
        return {"name": name, "running": True, "started_by_v4": False, "port": port}
    if not script.is_file():
        return {"name": name, "running": False, "error": f"Missing server: {script}"}
    creationflags = getattr(subprocess, "CREATE_NO_WINDOW", 0)
    try:
        out_path = ROOT / f"{name}.log"
        log = out_path.open("a", encoding="utf-8")
        proc = subprocess.Popen([sys.executable, str(script)], cwd=str(cwd), stdin=subprocess.DEVNULL,
            stdout=log, stderr=subprocess.STDOUT, creationflags=creationflags, close_fds=True)
        _children[name] = proc
        deadline = time.time() + 8
        while time.time() < deadline:
            if listening(host, port):
                return {"name": name, "running": True, "started_by_v4": True, "port": port, "pid": proc.pid}
            if proc.poll() is not None:
                return {"name": name, "running": False, "error": f"Process exited ({proc.returncode}); see {out_path.name}"}
            time.sleep(0.2)
        return {"name": name, "running": False, "error": f"Timed out waiting for port {port}; see {out_path.name}"}
    except OSError as exc:
        return {"name": name, "running": False, "error": str(exc)}

def ensure_services() -> dict:
    with _lock:
        dev = start_service("dev-tools", DEV_SCRIPT, DEV_DIR, DEV_HOST, DEV_PORT)
        v3 = start_service("smitch-v3", V3_SCRIPT, V3_DIR, V3_HOST, V3_PORT)
    return {"success": dev["running"] and v3["running"], "services": {"dev": dev, "v3": v3}}

class Handler(BaseHTTPRequestHandler):
    def log_message(self, fmt, *args):
        pass
    def send(self, code: int, value: dict | bytes, ctype: str = "application/json; charset=utf-8"):
        payload = value if isinstance(value, bytes) else json.dumps(value).encode("utf-8")
        self.send_response(code); self.send_header("Content-Type", ctype); self.send_header("Content-Length", str(len(payload))); self.end_headers(); self.wfile.write(payload)
    def do_GET(self):
        path = urlparse(self.path).path
        if path == "/": self.send(200, PAGE.encode("utf-8"), "text/html; charset=utf-8")
        elif path == "/api/status": self.send(200, {"v3": listening(V3_HOST,V3_PORT), "dev": listening(DEV_HOST,DEV_PORT)})
        elif path == "/launch":
            result = ensure_services()
            if result["success"]: self.send_response(302); self.send_header("Location", f"http://{V3_HOST}:{V3_PORT}/"); self.end_headers()
            else: self.send(503, result)
        else: self.send(404, {"error":"not found"})
    def do_POST(self):
        if urlparse(self.path).path != "/api/start": self.send(404,{"error":"not found"}); return
        result = ensure_services(); self.send(200 if result["success"] else 503, result)

def main():
    server = ThreadingHTTPServer((HUB_HOST,HUB_PORT),Handler)
    print(f"Smitch V4 launcher ready at http://127.0.0.1:{HUB_PORT}")
    print("Click Start both & open V3 to launch both local controllers.")
    try: server.serve_forever()
    except KeyboardInterrupt: pass
    finally: server.server_close()

if __name__ == "__main__": main()
