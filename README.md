# Smitch local bulb controller

Independent local-network control software for compatible Smitch SB-161001
RGB+CCT bulbs. It communicates directly with the bulb over the bulb's Wi-Fi
network; the cloud service is not required.

## Version branches

- `v2-local-controller` — standalone local controller and firmware follow-up.
- `v3-luma-controller` — V3 web interface and local command backend.
- `v4-app` — V4 Android/Windows app and its bundled V3 interface.

The earlier V1 source was not present in the supplied project folders, so this
repository does not claim to contain a V1 branch. Each version branch is a
separate snapshot; use `main` for the version index and publication notes.

## Important limits

The bulb's local TCP path does not report authoritative color, power, or
firmware state. A successful write means the local socket accepted the command,
not that the light physically changed. Recovery commands can change bulb
behavior; use them only when needed.

This project is not affiliated with Smitch. The `LICENSE` covers original
project code only. Third-party and font notices are in
[`THIRD-PARTY-NOTICES.md`](THIRD-PARTY-NOTICES.md).

