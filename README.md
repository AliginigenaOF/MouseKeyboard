# Mouse&Keyboard

[Português (BR)](README.pt-BR.md)

A small Windows macro recorder/player for keyboard keys and mouse clicks that records and plays **while the game window has focus**. Single `.exe`, no installer, no runtime to install (uses the .NET Framework already bundled with Windows 10/11).

## Download

Get the latest `MouseKeyboard-*.zip` from [Releases](../../releases/latest), extract it and run `MouseKeyboard.exe`.
Prefer to build it yourself? See [Build from source](#build-from-source).

## Hotkeys (global, work inside games)

| Default | Action |
|---------|--------|
| **F7** | Start / stop recording |
| **F8** | Start / stop playback |

Both are configurable. Click the **Record** or **Play** key button in the window, then press the new key or a mouse button (3 = middle, 4 and 5 = side buttons). `Esc` cancels. Left/right click and modifier keys (Shift, Ctrl, Alt, Win) cannot be used.

A key bound as a hotkey is consumed by the app while it runs and is **not forwarded to the game**, so prefer keys you do not use in-game (F-keys, `Pause`, `Insert`, mouse side buttons). The choice is saved in `%AppData%\MouseKeyboard\hotkeys.txt`.

## Features

- Records key presses/releases (scan codes) and mouse clicks (left/right/middle, with screen position) with millisecond timing.
- Recording length includes the idle time before you press F7 to stop, so repeated loops keep the original rhythm.
- Playback options: **repeats** (`0` = infinite), **pause between repeats** (ms), **speed multiplier** (`1` = normal, `2` = double).
- Save / load macros as plain-text `.macro` files.
- Optional *Always on top* window.
- Resizable, DPI-aware UI.
- 9 languages, sorted by English name: Chinese, English, French, German, Italian, Korean, Portuguese, Russian, Spanish. English is the default; the last choice is remembered in `%AppData%\MouseKeyboard\language.txt`.

## Limitations

- Mouse **movement** is not recorded, only clicks. Clicks are replayed at the recorded absolute positions on the primary monitor.
- Games or tools running as Administrator ignore input from non-elevated programs: run Mouse&Keyboard as Administrator in that case.
- Games with anti-cheat may block or flag simulated input.
- Translations were not reviewed by native speakers. Corrections are welcome via issues or pull requests.

## Privacy and security

- The program has **no networking code**. Nothing is sent anywhere.
- Keystrokes are captured only between F7 (start) and F7 (stop), kept in memory and shown in the action list. They are written to disk only if you click **Save**.
- The only other files it writes are the language and hotkey settings mentioned above.

### Antivirus detections

The app installs global low-level keyboard and mouse hooks (`SetWindowsHookEx`) and injects input (`SendInput`). That is exactly how it records with a game focused, and it is also the behavior heuristic/ML engines associate with keyloggers, so some scanners flag unsigned builds as generic trojans (`Spy.Gen`, `Anomalous`, `ml.score`). This is a false positive, but you do not have to take my word for it: the full source is in this repository (`MouseKeyboard.cs`) and you can build the `.exe` yourself.

VirusTotal result for the release binary: https://www.virustotal.com/gui/file/86e7b738e0de3020de1657a1c8fc941936c71e4acc4ad0af0c1acc6ff1478500

## Build from source

Requirements: Windows 10/11 (the compiler is part of the built-in .NET Framework 4.x). Nothing to install.

1. Put `MouseKeyboard.cs`, `icon.ico` and `Compilar.bat` in the same folder.
2. Double-click `Compilar.bat`.
3. `MouseKeyboard.exe` is created in that folder.

## Disclaimer

Use at your own risk. Automating input can violate the rules of online games and may result in a ban. The author is not responsible for any consequence of using this software.

## License

[MIT](LICENSE) © 2026 AliginigenaOF
