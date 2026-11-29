# M4 validation

M4 connects the existing authenticated LAN session to the production Windows focus and input adapter. The Windows 10 build 19045 x64 host and LAVA LXX503 Android 14 used B10 Public Wi-Fi. ProtonVPN was active on the desktop. The test used the explicitly approved on-link phone IPv4 address and kept the existing routing policy.

| Check | Actual evidence |
| --- | --- |
| Build and core regression | Release solution compiled with zero warnings and errors. Core focus, framing, authorization, input-session and pairing-window checks passed. |
| Native production adapter | The dedicated interactive WinForms fixture used WindowsInput to inspect an editable target and inject synthetic Unicode, including a supplementary character, and scan-code Backspace. Password automatic activation, pause and stale-target input were rejected. Pause released a remotely held Control key. Every canonical key had a Windows mapping. |
| Physical Wi-Fi typing | Test-LanInterop with NativeInput paired the LAVA with the Windows harness. Android emitted synthetic input over authenticated TLS and the production adapter injected it into the dedicated field. The fixture compared only the synthetic expected value and immediately cleared the field. |
| Network recovery | The runner disabled and restored phone Wi-Fi. The LAVA authenticated again from persisted credentials and the production adapter injected fresh synthetic text. The Android test verified the original pairing timestamp was unchanged. |
| TLS and disconnect regression | Windows loopback verified TLS 1.2 with ECDHE ECDSA AES-256 GCM, pin rejection on both peers, route-denial input rejection and owned-key release, heartbeat and watchdog timeout. |

The first physical attempt from a new executable path reported local access blocked. A retry from the established test executable path succeeded. Firewall enforcement and the reason for the first denial were not established by this test.

## Reproduce

Use the existing local .NET 10 SDK, build the solution, and run the core checks and the Windows harness. The production-input check opens a dedicated synthetic field on the interactive desktop.

```powershell
dotnet build desktop/RemoteKeyboard.slnx -c Release
dotnet run --project desktop/tests/RemoteKeyboard.Core.Tests -c Release --no-build
dotnet run --project desktop/tests/RemoteKeyboard.Windows.Spike -c Release --no-build -- --production-input
dotnet run --project desktop/tests/RemoteKeyboard.Windows.Spike -c Release --no-build
dotnet publish desktop/tests/RemoteKeyboard.Windows.Spike -c Release -r win-x64 --self-contained -o artifacts/m2-windows
.\desktop\tests\RemoteKeyboard.Windows.Spike\Test-LanInterop.ps1 -Serial '<serial>' -Adb '<adb.exe>' -PublicPhoneAddress '<phone IPv4>' -NativeInput
```

The physical native fixture currently requires an explicitly selected Public Wi-Fi profile. It uses isolated temporary pairing storage. ADB installs and drives the phone and toggles Wi-Fi. Test traffic uses Wi-Fi.

M6 tracks external application coverage, secure desktop and elevation boundaries, Windows 11, startup/uninstall, manual-mode UX and full release validation. The available fixture establishes native editable input and secure transport interoperability. No claim of universal application coverage is made.
