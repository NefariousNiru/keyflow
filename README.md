<div align="center">
  <img src="android/app/src/main/res/drawable-nodpi/keyflow_icon.png" width="96" alt="KeyFlow icon">
  <h1>KeyFlow</h1>
  <p>An Android keyboard for your Windows PC.</p>
  <p><a href="https://github.com/NefariousNiru/keyflow/releases/latest">Download</a> · <a href="#getting-started">Get started</a> · <a href="#how-it-connects">How it connects</a> · <a href="https://github.com/NefariousNiru/keyflow/issues">Report an issue</a></p>
</div>

KeyFlow turns your Android phone into a dedicated keyboard for Windows. Focus a supported editable field on your PC and the phone receives a keyboard request over your selected Wi-Fi. Type letters, use Windows shortcuts, navigate with arrow keys, or enter Unicode characters.

The Windows app lives in the notification area. Android provides setup, a keyboard surface and a foreground connection notification. Pairing and input stay on your local network.

<p align="center">
  <img src="docs/media/android-setup.png" width="240" alt="Actual KeyFlow setup screen on LAVA Android">
  <img src="docs/media/windows-setup.png" width="460" alt="Actual KeyFlow Windows setup welcome screen">
</p>

## Download

KeyFlow is licensed under [Apache-2.0](LICENSE). Bundled dependencies retain their [third-party notices](docs/THIRD-PARTY-NOTICES.txt).

| Device | Install |
| --- | --- |
| Windows x64 | [KeyFlow v0.0.2 setup EXE](https://github.com/NefariousNiru/keyflow/releases/download/v0.0.2/KeyFlow-0.0.2-windows-x64-setup.exe) |
| Android | [KeyFlow v0.0.2 APK](https://github.com/NefariousNiru/keyflow/releases/download/v0.0.2/KeyFlow-0.0.2-android.apk) |
| Verify | [SHA-256 checksums](https://github.com/NefariousNiru/keyflow/releases/download/v0.0.2/SHA256SUMS.txt) |

The Windows installer includes the .NET runtime and installs for the current user. Startup is optional. Windows binaries are **unsigned**. Check the published checksum and publisher information before deciding to run a download.

The APK is signed with KeyFlow's release identity and distributed through GitHub. Android may ask you to allow installation from your browser or file manager. Future updates must use the same signing identity.

**New in v0.0.2:** M1 adds a desktop window opened with a left tray click, first-time guidance, current Wi-Fi IP/copy, connection controls and explicit single-phone replacement. The release includes these changes. See the [current roadmap](docs/milestones/MILESTONE_RELEASE_v0.0.2.md) and [M1 test evidence](docs/milestones/v0.0.2-m1-validation.md). Windows sign-in/PIN entry remains unsupported.

v0.0.2 uses the phone's existing Android keyboard and a Windows shortcut toolbar. They keep local composition until commit and do not mirror the Windows field; autocorrection/context support depends on the selected IME. Track actual results and remaining checks in [M2 validation](docs/milestones/v0.0.2-m2-validation.md). v0.0.1 retains its original custom keyboard.

Roadmaps, milestone checklists and validation evidence live in [docs/milestones/](docs/milestones/). Start with the [milestone index](docs/milestones/MILESTONE.md) for the current release roadmap and archived results.

v0.0.2 adds **About / Check for updates** and optional daily automatic updates. Updates use official GitHub Releases and require project-signed metadata, the pinned project public key and matching installer SHA-256. Automatic installation waits until pairing and keyboard connections are inactive. Windows installers remain unsigned by default and may show SmartScreen warnings; no certificate installation or security setting changes are required. The v0.0.1 app must be upgraded manually to gain the updater. See [M3 validation](docs/milestones/v0.0.2-m3-validation.md) for current acceptance status.

## What you can do

- Type with QWERTY, digits and punctuation.
- Use Esc, Tab, Enter, Backspace, Delete and F1–F12.
- Combine Ctrl, Alt, Shift and Win using sticky or held modifiers.
- Navigate with arrows, Home, End, Page Up and Page Down.
- Enter Unicode characters through the built-in code-point keypad.
- Repeat supported keys, enable haptics, and rotate between portrait and landscape.
- Reconnect after Wi-Fi interruptions within the original authorization period.
- Pause input, revoke a phone, exclude applications or explicitly arm manual keyboard mode from the tray.

## Getting started

1. Install the Windows setup EXE and Android APK. Open KeyFlow on both devices.
2. Connect to the same Wi-Fi. On Android, grant Wi-Fi identity permissions and select **Trust current Wi-Fi**.
3. On Windows, right-click the KeyFlow notification-area icon and choose your network under **Trusted Wi-Fi**. For a Public profile, enter the phone IPv4 displayed in Android.
4. If Windows blocks the connection, choose **Configure selected Wi-Fi firewall…** and approve the Windows prompt. The helper scopes the rule to the selected interface and ports. Public Wi-Fi is restricted to the approved phone address.
5. Tap **Start connection** on Android. Select **Pair phone** in the Windows tray and enter its six-digit code on Android within two minutes.
6. Allow keyboard notifications. Focus an editable field on your PC. Keep KeyFlow visible on the phone for foreground automatic activation, or tap the notification when Android requires it.

Discovery is optional. If the desktop is not found, enter the desktop IPv4 shown in its pairing window into Android's address field, apply it and retry.

Authorization expires **30 days after pairing**. Reconnecting keeps the original expiry. Pair explicitly again after expiry, or choose **Revoke phone** to remove access immediately.

## Activation and daily use

Automatic activation depends on Windows control metadata and Android background-launch rules. Standard editable fields are the primary path. Custom controls and terminals may need **Manual keyboard for current window**. Manual mode lasts up to one minute and is invalidated by an unexpected focus change.

Password fields suppress automatic activation. Explicit manual mode can permit entry on the ordinary unlocked desktop. Locked and secure desktops reject input. The agent runs without elevation.

Dismissing the phone keyboard suppresses reopening for the same request. A fresh focus or click can request it again. Optional companion association can improve activation where the OS permits it. Opt-in wake and lock-screen presentation keep secure keyguard in place and disable typing while locked.

On Samsung, check **Settings → Battery → Background usage limits** if background delivery stops. Remove KeyFlow from Sleeping or Deep sleeping apps, or add it to Never sleeping apps when needed. Android setup links to app settings. Battery exemptions can increase drain.

After reboot or force-stop, open KeyFlow and start the connection again.

## How it connects

| Component | Responsibility |
| --- | --- |
| Windows tray agent | Observe editable-focus metadata, validate the current target and inject canonical keys/Unicode through SendInput |
| Selected Wi-Fi | Direct mutually authenticated TLS connection, optional discovery and manual IP fallback |
| Android keyboard | Pairing/setup, keyboard layout, lifecycle and notification fallback |

Pairing uses an OTP-authenticated J-PAKE exchange binding both long-term identities and protocol context. Reconnect uses mutual pinned TLS. Windows protects credentials with DPAPI CurrentUser, and Android uses Keystore-backed storage.

KeyFlow has no accounts, cloud relay, ads or analytics. It does not persist typed text, field values or input history. Input exists briefly in bounded memory. OS paging, dumps and compromised endpoints remain residual risks. Read the [threat model](docs/threat-model.md).

## VPN and network behavior

Windows 10 and Samsung passed authenticated typing and Wi-Fi recovery with the PC VPN on, mobile VPN on and both VPNs on under their tested LAN-allowed configuration.

Your VPN must permit local access. KeyFlow respects routing and kill-switch policy. Public Wi-Fi client isolation can block communication. Mobile data and Android Ethernet are outside the connection path.

Public Windows profiles require explicit selection and one approved on-link phone IPv4 address. If that address changes, update the selection and scoped firewall rule.

## Compatibility and validation

| Platform | Target | Recorded physical evidence |
| --- | --- | --- |
| Windows | Windows 10 22H2 build 19045 x64 and supported Windows 11 x64 | Windows 10 development PC. Windows 11 validation remains pending. |
| Android | Android 10 / API 29 and newer | LAVA LXX503 on Android 14 and Samsung SM-S908E on Android 16 |
| Architectures | Windows x64, universal Android APK | Windows ARM64/x86 and other desktop operating systems are outside MVP scope. |

Application coverage varies with UI Automation support. The initial release's remaining checks are in the [archived release checklist](docs/milestones/v0.0.1-milestones.md). Actual results are in the [M4](docs/milestones/m4-validation.md), [M5](docs/milestones/m5-validation.md) and [M6](docs/milestones/m6-validation.md) notes.

The five-minute Windows idle run averaged **0.124% CPU** and **61.36 MiB working set**. The native adapter measured **5.31 ms p95** to observed input over 100 synthetic commits, excluding Wi-Fi transit and phone activation. Battery-drain and full end-to-end latency measurements remain pending.

Windows 10 regular servicing has ended. Use current updates and applicable ESU coverage. [Microsoft servicing information](https://learn.microsoft.com/en-us/windows/release-health/supported-versions-windows-client)

## Troubleshooting

| Symptom | Check |
| --- | --- |
| Local access blocked | Same selected Wi-Fi, correct addresses, scoped firewall rule, VPN LAN policy and AP isolation |
| No keyboard request | Editable enabled field, paused state, exclusions and password suppression. Try manual mode for a custom control. |
| Keyboard stays hidden | Tap the notification, check notification permission and unlock the phone. Android can restrict background launches. |
| Background disconnects on Samsung | App battery settings, Sleeping/Deep sleeping apps and the foreground connection notification |
| Pairing required again | Fixed expiry, revocation/replacement, clock rollback or changed app signing identity |
| APK signature conflict | Remove the development APK before installing the release APK. This resets that development build's pairing. |

Windows uninstall removes startup registration, requests cleanup of app-configured firewall rules and offers removal of pairing/settings. Firewall cleanup needs administrator consent. Silent uninstall preserves pairing data. Android uninstall removes app data and its Keystore identity.

## Build on Windows

Install .NET 10 SDK, JDK 17 or newer, Android SDK platform 37 and Build Tools 36.0.0. Set JAVA_HOME and ANDROID_HOME.

    dotnet build desktop/RemoteKeyboard.slnx -c Release
    dotnet run --project desktop/tests/RemoteKeyboard.Core.Tests -c Release --no-build
    dotnet run --project desktop/tests/RemoteKeyboard.Windows.Spike -c Release --no-build
    cd android
    .\gradlew.bat --no-daemon lintDebug testDebugUnitTest assembleDebug
    cd ..
    .\packaging\Build-Release.ps1 -WindowsOnly

Signed builds use protected signing variables. See [release operations](packaging/RELEASE.md), [dependency licensing](docs/dependency-audit.md) and [bundled notices](docs/THIRD-PARTY-NOTICES.txt).

## Feedback and security

Include OS versions, network type and synthetic reproduction steps when [reporting an issue](https://github.com/NefariousNiru/keyflow/issues). Omit OTPs, private keys, typed content and field values. See [SECURITY.md](SECURITY.md) for vulnerability reporting.

Windows 11 and unavailable Android devices are **unverified compatibility targets** for v0.0.2. Windows 10/LAVA validation does not establish equivalent behavior on other operating systems or devices.
