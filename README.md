# Smitch V4 — native app and local controller

V4 contains the portrait Android app, Windows MAUI app source, the V3 web controller, and a bundled developer-tools server. The launcher uses the local `dev-tools` folder, so it does not require the original `D:\antigravity` directory.

## Run the native app

Open `SmitchV4App/SmitchV4App.csproj` in Visual Studio with the .NET MAUI workload installed. Build for Android or Windows. For Android, install the generated APK and connect the phone to the bulb Wi-Fi network before refreshing.

## Run the local web hub

Install Python 3, then run `python server.py` from this folder. Open `http://127.0.0.1:8003`; choosing the launch action starts the V3 and developer-tools services. V3 runs on port 8011 and developer tools on port 8000.

The root `dist/` folder is intentionally not committed. Build artifacts and signing keys should be generated locally; never publish a private Android signing key. The previous Android APK was signed with a debug key and is suitable for sideload testing, not Play Store publication. A production Android release needs an owner-controlled release keystore and the same key for future updates.

The bulb's TCP endpoint cannot confirm its physical color or power state. This is an independent community project, not affiliated with Smitch. See the root `LICENSE` and `THIRD-PARTY-NOTICES.md`.
