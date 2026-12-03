# BT Clipboard Bridge (Android -> Windows 11)

Phone sends text over Bluetooth Classic (RFCOMM). Laptop puts it on the clipboard. You press a hotkey to type it word by word.

## Get the files
Push this repo to GitHub -> **Actions** tab -> latest run -> **Artifacts**: `windows-exe` (BtClipboardBridge.exe) and `android-apk` (app-debug.apk).

## Install
1. Pair phone and laptop in Bluetooth settings.
2. Laptop: put `BtClipboardBridge.exe` in a permanent folder (e.g. `C:\Tools`) and run it. SmartScreen: **More info -> Run anyway**. Answer the startup question. Nothing else appears: no window, no tray icon.
3. Phone: install the APK (allow unknown apps), open it, allow "Nearby devices", pick the laptop, tap Connect.
4. Send text. Click where you want typing, press **Ctrl+Alt+V**.

## Hotkeys
Ctrl+Alt+V type clipboard | Ctrl+Alt+P pause/resume | Ctrl+Alt+X stop. New Bluetooth text never starts typing.

## Settings
Run `BtClipboardBridge.exe` again while it is running: a settings window opens (typing delay, start/stop receiver, Windows startup, status). Settings and log: `%APPDATA%\BtClipboardBridge\` (`log.txt`).

## Protocol
`[4-byte big-endian length][UTF-8 bytes]`, reply 1 byte `0x06` OK / `0x15` failed. Max 8 MB. Service UUID `8c6f4b1e-5d3a-4f7e-9a2b-1c0d6e8f3a45`. Clipboard changes only after the full message is received and decoded.

## Notes
- The phone connects to the laptop (the laptop listens). The app auto-reconnects on send and on launch.
- Typing into apps running as Administrator won't work unless the receiver is also elevated (Windows limitation).
- Typing waits until you release Ctrl/Alt after pressing the hotkey.

## Tests that need your devices (not run by the author)
- [ ] Phone lists/selects paired laptop; Connect succeeds
- [ ] Send -> Windows clipboard updated (Win+V or paste)
- [ ] Ctrl+Alt+V types; P pauses/resumes at same spot; X stops at once
- [ ] Unicode (e.g. "café 日本語 😀") and multi-paragraph text preserved
- [ ] Turn Bluetooth off/on -> Reconnect works; send after laptop sleep/wake
- [ ] Reboot -> receiver starts (if you chose startup); no window/tray icon
