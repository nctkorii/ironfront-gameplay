# Iron Front

The game runs in a web browser with `npm run dev`. It can also be packaged as a desktop application without changing the game source.

## Desktop builds

Install dependencies with `npm ci`, then run:

| Platform | Command | Output |
| --- | --- | --- |
| macOS (Intel and Apple Silicon) | `npm run package:mac` | `release/Iron Front-0.1.0-universal.dmg` |
| Windows 64-bit installer | `npm run package:windows` | `release/Iron Front Setup 0.1.0.exe` |
| Windows 64-bit ZIP fallback | `npm run package:windows:zip` | `release/Iron Front-0.1.0-win.zip` |

`npm run desktop` builds and opens the app locally. Desktop saves stay in the app's Chromium storage under its user profile. They are separate from saves made in a web browser.

The macOS and Windows builds are unsigned. Public distribution without installation warnings requires an Apple Developer ID certificate and notarization for macOS, and a Windows code-signing certificate for Windows.
