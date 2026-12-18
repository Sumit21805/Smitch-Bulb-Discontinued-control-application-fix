# LUMA / Smitch Local Controller — V3

Historical V3 web-controller snapshot, kept on its own branch for reference. It combines the LUMA dial interface with direct local TCP control.

## Run

1. Connect the computer to the bulb Wi-Fi network (commonly `Smitch_v152`).
2. Install Python 3 if needed.
3. In this folder, run `python server.py`.
4. Open `http://localhost:8001`.
5. Stop the server with Ctrl+C.

The bulb's local TCP interface does not report authoritative color or power state. A successful socket write does not prove the physical bulb state. See the root `LICENSE` and `THIRD-PARTY-NOTICES.md`.

This is an independent project and is not affiliated with Smitch. The earlier V1 source was not present in the supplied project folders.
