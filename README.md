# Smitch Local Controller — V2

Standalone local-network controller for the Smitch SB-161001 RGB+CCT bulb.

## Run

1. Connect the computer to the bulb Wi-Fi network (commonly `Smitch_v152`).
2. Install Python 3 if needed.
3. In this folder, run `python server.py`.
4. Open `http://localhost:8000`.
5. Stop the server with Ctrl+C.

The page controls color, brightness, power, model recovery, and firmware follow-up. The firmware follow-up button sends one command and does not send a reset first. Recovery commands can change the bulb's behavior; use only when needed.

The bulb's local TCP interface does not report authoritative color or power state. A successful response means the command was written to the socket, not that the bulb's physical state was confirmed.

This is an independent project and is not affiliated with Smitch. See the root `LICENSE` and `THIRD-PARTY-NOTICES.md`.
