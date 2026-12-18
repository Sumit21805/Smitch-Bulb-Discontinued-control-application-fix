SMITCH LOCAL COPY

This is a fresh standalone local controller. It does not modify or start LUMA.

1. Connect the laptop to the bulb's Wi-Fi AP / hotspot (for this bulb: Smitch_v152).
2. Open PowerShell and run:

   cd "$env:USERPROFILE\OneDrive\Documents\ChatGPT\win lighting\SmitchLocalCopy"
   python .\server.py

3. Open http://localhost:8000
4. Use Check connection first. It only checks TCP reachability and sends no bulb command.
5. Pick a color, then press Apply color once. Each action uses one direct TCP command.
6. Stop the server with Ctrl+C in PowerShell.

Protocol implemented from the extracted APK:
- New TCP connection to 192.168.4.1:80 per command.
- Append a single carriage return (CR).
- Close the local socket after writing. The two-second wait in the APK is part
  of a separate MQTT response path, not this direct TCP path.
- RGB: 0001xx01 + red/green/blue channels, each formatted as three decimal digits.
- Brightness: 0001xx07 + a three digit value.
- Power: 0001xx09xxx1 (on), 0001xx09xxx0 (off).
- Model recovery: the Android app's menu action sends 0000xx05SMTH. The app
  exposes this as Run model recovery, one command per click.
- Firmware follow-up 0000xx03 is a separate APK branch for firmware versions
  1.2.0, 1.3.0, or 1.4.0. Use it only after confirming one of those versions.
- 0000xx0S11 is only the legacy white-bulb branch, so this RGB+CCT model omits it.
- Do not use effect toggle commands (candle, flicker, strobe, beat) as restart
  attempts; they can leave the bulb cycling.

The direct TCP path does not provide a confirmed color or power state. This app
reports that the command was written without claiming the physical state changed.
