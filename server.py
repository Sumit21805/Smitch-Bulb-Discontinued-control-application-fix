#!/usr/bin/env python3
"""Fresh local-only Smitch controller, based on the extracted Android APK."""
from __future__ import annotations

import json
import socket
import threading
import time
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from urllib.parse import urlparse

HOST = "127.0.0.1"
PORT = 8000
BULB_IP = "192.168.4.1"
BULB_PORT = 80
_transaction_lock = threading.Lock()

PAGE = r'''<!doctype html>
<html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>Smitch Local</title><style>
:root{color-scheme:dark;--bg:#10131a;--panel:#191e28;--line:#2b3443;--muted:#9da9ba;--blue:#75a9ff;--green:#76d7a2}
*{box-sizing:border-box}body{margin:0;background:radial-gradient(ellipse at 50% -15%,#26395c 0,transparent 55%),var(--bg);color:#f3f6fb;font:16px system-ui,Segoe UI,sans-serif;min-height:100vh;padding:24px}
main{max-width:680px;margin:30px auto}.brand{display:flex;justify-content:space-between;align-items:center;margin-bottom:22px}.brand h1{font-size:22px;margin:0}.sub{color:var(--muted);font-size:13px;margin-top:3px}.status{border:1px solid var(--line);border-radius:30px;padding:8px 12px;color:var(--muted);font-size:13px}
.card{background:linear-gradient(145deg,#1b2230,#151a23);border:1px solid var(--line);border-radius:22px;padding:22px;margin:14px 0;box-shadow:0 18px 60px #0003}.row{display:flex;gap:12px;align-items:center;flex-wrap:wrap}.between{justify-content:space-between}.label{font-size:13px;color:var(--muted);margin-bottom:10px}button,input{font:inherit}button{background:#26344b;color:white;border:1px solid #3b4d69;border-radius:12px;padding:12px 16px;cursor:pointer}button:hover{border-color:var(--blue)}button.primary{background:#315991;border-color:#4778bc}button.power{min-width:118px}.buttons{display:flex;gap:10px;flex-wrap:wrap}.colorline{display:flex;gap:12px;align-items:center}.colorline input[type=color]{width:64px;height:52px;padding:4px;background:#111722;border:1px solid var(--line);border-radius:12px}.hex{font:600 18px ui-monospace,monospace}.range{width:100%;accent-color:var(--blue)}.value{color:#dce8ff;min-width:48px;text-align:right}.hint{color:var(--muted);font-size:13px;line-height:1.5}.log{background:#0d1118;border:1px solid #252c37;border-radius:12px;padding:14px;min-height:92px;white-space:pre-wrap;overflow-wrap:anywhere;font:12px ui-monospace,monospace;color:#cfdbeb}.grid{display:grid;grid-template-columns:1fr 1fr;gap:10px}@media(max-width:520px){body{padding:14px}.card{padding:17px}.brand{align-items:flex-start;gap:10px}.grid{grid-template-columns:1fr}}
</style></head><body><main>
<header class="brand"><div><h1>Smitch Local</h1><div class="sub">Direct control over your bulb’s Wi‑Fi network</div></div><div class="status" id="status">Not checked</div></header>
<section class="card"><div class="row between"><div><div class="label">Bulb connection</div><div id="target">192.168.4.1 · TCP 80</div></div><button id="check" type="button">Check connection</button></div><p class="hint">Connect this laptop to Smitch_v152 or the hotspot the bulb is on. Checking only probes the TCP port; it sends no light command.</p></section>
<section class="card"><div class="label">Power and recovery</div><div class="buttons"><button class="power" id="on">Turn on</button><button class="power" id="off">Turn off</button><button id="restart">Run model recovery</button><button id="restartFollowup">Send firmware follow-up (any firmware)</button></div><p class="hint">The local firmware follow-up sends only 0000xx03 once, with no firmware-version gate, and does not send model reset. This is a direct local command; the APK recovery menu separately sends reset first and conditionally follows up based on device metadata. The bulb may briefly disconnect while processing recovery.</p></section>
<section class="card"><div class="label">Choose a color</div><div class="row between"><div class="colorline"><input id="color" type="color" value="#000080"><span id="hex" class="hex">#000080</span></div><button id="apply" class="primary">Apply color</button></div><div class="grid" style="margin-top:14px"><button data-color="#000080">Dark blue</button><button data-color="#0000FF">Blue</button><button data-color="#00FF00">Green</button><button data-color="#FFFFFF">White</button></div><p class="hint">Each selection sends one command using the APK's local TCP behavior. No command repeats after you apply it.</p></section>
<section class="card"><div class="row between"><div class="label" style="margin:0">Brightness</div><div class="value" id="brightnessText">80%</div></div><input class="range" id="brightness" type="range" min="5" max="100" value="80"><button id="applyBrightness" style="margin-top:12px">Apply brightness</button><p class="hint">Brightness sends the APK-style <code>0001xx07</code> command separately from RGB.</p></section>
<section class="card"><div class="label">Last command and bulb response</div><div class="log" id="log">No command sent yet.</div><p class="hint">The extracted app reads returned bytes but does not decode an authoritative color or power state. A successful write is not proof the bulb applied the command.</p></section>
</main><script>
const $=id=>document.getElementById(id);let busy=false;const color=$('color');
function showColor(){ $('hex').textContent=color.value.toUpperCase() } color.addEventListener('input',showColor);showColor();
document.querySelectorAll('[data-color]').forEach(b=>b.onclick=()=>{color.value=b.dataset.color;showColor()});
function setStatus(t){$('status').textContent=t}
async function req(path,data={}){if(busy){$('log').textContent='A command is already running; wait for its result.';return}busy=true;setStatus('Sending…');$('log').textContent='Sending one command…';try{const r=await fetch(path,{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(data)});const x=await r.json();$('log').textContent=JSON.stringify(x,null,2);setStatus(x.acknowledged?'Reply received':x.success?'Sent · no reply':'Failed');return x}catch(e){$('log').textContent='Request failed: '+e.message;setStatus('Error');return {success:false,error:e.message}}finally{busy=false}}
$('check').onclick=async()=>{setStatus('Checking…');try{const r=await fetch('/api/check');const x=await r.json();$('log').textContent=JSON.stringify(x,null,2);setStatus(x.reachable?'Port reachable':'Unavailable')}catch(e){setStatus('Error')}};
$('apply').onclick=()=>req('/api/color',{hex:color.value});$('on').onclick=()=>req('/api/power',{state:'ON'});$('off').onclick=()=>req('/api/power',{state:'OFF'});
$('restart').onclick=async()=>{if(!confirm('Send the APK restart command once? The bulb may briefly disconnect.'))return;const result=await req('/api/recovery',{kind:'restart'});if(result?.success)setStatus('Restart sent · state unconfirmed')};
$('restartFollowup').onclick=async()=>{if(!confirm('Send 0000xx03 once for this bulb, regardless of reported firmware? This sends no model reset. The bulb may briefly disconnect.'))return;await req('/api/recovery',{kind:'firmware-followup'})};
$('brightness').oninput=e=>$('brightnessText').textContent=e.target.value+'%';$('applyBrightness').onclick=()=>req('/api/brightness',{value:Number($('brightness').value)});
</script></body></html>'''


def send_ap_command(command: str) -> dict:
    """Mirror APK I1: fresh TCP socket, write command + CR, then close immediately."""
    with _transaction_lock:
        sock = socket.socket(socket.AF_INET, socket.SOCK_STREAM)
        sock.settimeout(3.0)
        try:
            sock.connect((BULB_IP, BULB_PORT))
            payload = command.rstrip("\r\n") + "\r"
            sock.sendall(payload.encode("ascii"))
            sent = True
            # Decompiled I1 closes the channel after the write. It does not wait
            # on this local socket for the separate two-second MQTT response.
            sock.shutdown(socket.SHUT_WR)
            return {"success": True, "transport": "tcp", "target": f"{BULB_IP}:{BULB_PORT}",
                    "command": command.rstrip("\r\n"), "terminator": "CR", "reply": "",
                    "acknowledged": False, "state_confirmed": False,
                    "message": "Command written and socket closed as in APK local path. This path does not confirm the resulting light state."}
        except OSError as exc:
            return {"success": False, "target": f"{BULB_IP}:{BULB_PORT}", "command": command.rstrip("\r\n"), "error": str(exc)}
        finally:
            sock.close()


class Handler(BaseHTTPRequestHandler):
    def log_message(self, fmt, *args):
        pass

    def respond(self, code: int, data: dict, content_type="application/json; charset=utf-8"):
        body = data if isinstance(data, bytes) else json.dumps(data).encode()
        self.send_response(code)
        self.send_header("Content-Type", content_type)
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        self.wfile.write(body)

    def do_GET(self):
        path = urlparse(self.path).path
        if path == "/":
            self.respond(200, PAGE.encode(), "text/html; charset=utf-8")
        elif path == "/api/check":
            try:
                with socket.create_connection((BULB_IP, BULB_PORT), timeout=1.5):
                    self.respond(200, {"reachable": True, "target": f"{BULB_IP}:{BULB_PORT}", "sent_command": False})
            except OSError as exc:
                self.respond(200, {"reachable": False, "target": f"{BULB_IP}:{BULB_PORT}", "sent_command": False, "error": str(exc)})
        else:
            self.respond(404, {"error": "Not found"})

    def do_POST(self):
        try:
            length = int(self.headers.get("Content-Length", "0"))
            body = json.loads(self.rfile.read(length) or b"{}")
            path = urlparse(self.path).path
            effect_cleanup = []
            if path == "/api/color":
                # APK z1() clears active Random, Candle, and Strobe modes before a static color.
                effect_cleanup = ["0001xx050", "0001xx060", "0001xx040"]
                value = str(body.get("hex", "#000080")).upper().lstrip("#")
                if len(value) != 6 or any(c not in "0123456789ABCDEF" for c in value):
                    self.respond(400, {"success": False, "error": "Expected six digit RGB hex."}); return
                rgb = [int(value[i:i+2], 16) for i in (0, 2, 4)]
                # APK formats each channel with %03d, after lookup via ColorPickerView.
                command = "0001xx01" + "".join(f"{v:03d}" for v in rgb)
            elif path == "/api/power":
                state = str(body.get("state", "")).upper()
                if state not in ("ON", "OFF"):
                    self.respond(400, {"success": False, "error": "state must be ON or OFF"}); return
                command = "0001xx09xxx1" if state == "ON" else "0001xx09xxx0"
            elif path == "/api/brightness":
                value = max(5, min(100, int(body.get("value", 80))))
                command = f"0001xx07{value:03d}"
            elif path == "/api/recovery":
                kind = str(body.get("kind", ""))
                if kind == "restart":
                    command = "0000xx05SMTH"
                elif kind == "firmware-followup":
                    command = "0000xx03"
                else:
                    self.respond(400, {"success": False, "error": "kind must be restart or firmware-followup"}); return
            else:
                self.respond(404, {"success": False, "error": "Unknown endpoint"}); return
            effect_results = []
            for effect_command in effect_cleanup:
                effect_result = send_ap_command(effect_command)
                effect_results.append(effect_result)
                if not effect_result["success"]:
                    self.respond(502, {"success": False, "error": "Effect cleanup failed; color was not sent.", "effect_results": effect_results}); return
            result = send_ap_command(command)
            if effect_cleanup:
                result.update({"effect_cleanup_commands": effect_cleanup, "effect_cleanup_success": True, "message": "APK effect-off commands were written before the selected color; bulb state remains unconfirmed."})
            if path == "/api/recovery" and body.get("kind") == "firmware-followup":
                result.update({"firmware_version_gate": "none", "model_reset_sent": False})
            self.respond(200 if result["success"] else 502, result)
        except (ValueError, json.JSONDecodeError) as exc:
            self.respond(400, {"success": False, "error": f"Bad request: {exc}"})


def main():
    server = ThreadingHTTPServer((HOST, PORT), Handler)
    print(f"Smitch Local Copy ready at http://localhost:{PORT}")
    print(f"Bulb target: {BULB_IP}:{BULB_PORT}; APK-style TCP commands, one transaction at a time.")
    print("Press Ctrl+C to stop.")
    try:
        server.serve_forever()
    except KeyboardInterrupt:
        print("\nStopping Smitch Local Copy.")
    finally:
        server.server_close()


if __name__ == "__main__":
    main()
