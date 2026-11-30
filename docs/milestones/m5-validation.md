# M5 hardening and performance validation

Validation is scoped to the Windows 10 build 19045 development PC and the connected Samsung SM-S908E running Android 16. The PC uses an Intel Core i7-1165G7 with eight logical processors. Both endpoints used B10 Public Wi-Fi and an explicitly approved on-link phone address.

## Security and privacy

| Check | Actual result |
| --- | --- |
| Seeded desktop hardening | 5,000 bounded malformed frames and 1,000 message round-trip, focus-churn and replay cases passed. Corrupted stored pins produced controlled invalid-data rejection. Existing authorization, fixed-expiry, rollback, throttle and owned-key tests passed. |
| Samsung protocol instrumentation | 2,000 seeded malformed frames and 500 valid round trips passed, alongside existing framing, authorization and keyboard-state tests. |
| Samsung lifecycle with both VPNs on | Keyboard keys, shortcuts, repeat, Unicode, portrait/landscape rotation, dismissal suppression, background notification tap, Wi-Fi recovery, screen-off focus, secure keyguard input rejection and forced Doze passed. The fixture waits for rotation layout and activates the notification's clickable container to accommodate Samsung's notification structure. |
| Protected Windows storage | The isolated store produced only identity.bin and peer.bin, round-tripped through DPAPI, concealed the peer pin in ciphertext, rejected tampering and removed peer authorization on revocation. |
| Samsung post-test storage | The test namespace cleanup completed. Listing KeyFlow-owned files and preferences afterward showed the runtime profile marker and framework preference file, with no retained test peer file or input history. |
| Transport privacy | A bounded test-only capture at the TCP stream boundary contained no synthetic text sentinel, while the authenticated TLS receiver recovered the synthetic message. The capture stayed in memory and was erased. |
| TLS regression | Mutual peer pin checks, wrong-pin rejection, TLS 1.2 ECDHE ECDSA AES-256 GCM, route-loss key release, heartbeat and silent-peer watchdog checks passed. |
| Dependencies | NuGet reported no vulnerable packages from the configured source. Android's resolved runtime graph and direct dependency licensing were reviewed. Weekly dependency checks and transitive NuGet auditing are enabled. |

The review and residual risks are recorded in [the threat model](../threat-model.md) and [dependency audit](../dependency-audit.md).

## VPN configurations

| PC VPN | Samsung VPN | Actual result |
| --- | --- | --- |
| On | Off | OTP pairing, native synthetic typing and authenticated recovery after phone Wi-Fi loss passed. The PC reported ProtonVPN. |
| Off | On | Pairing, native typing and recovery passed. The PC reported only B10 and the Samsung had an active tun0 interface. |
| On | On | Pairing, native typing and recovery passed. ProtonVPN and the Samsung tun0 interface were present. |

These results cover the user's current LAN-allowed VPN configuration. Policies that block local access remain subject to the existing fail-closed network rules. KeyFlow did not change VPN settings or routing. The user switched the VPN configurations. Samsung both-off testing was outside the requested sequence. Earlier LAVA LAN evidence remains in the M2–M4 notes.

The native fixture is restricted to its own window. Some initial attempts authenticated but timed out before observed input. The original native smoke check and a repeat production-adapter run passed. The fixture now restores its own foreground field for each session and stays above other windows during the test. Those initial failed attempts are excluded from the passing results.

## Measurements

| Measurement | Result and conditions |
| --- | --- |
| Desktop idle CPU | 0.124% averaged over 300.5 seconds, normalized across eight logical processors, after a 15-second warm-up. The self-contained Release tray agent ran with its native focus adapter. |
| Desktop working set | Mean 61.36 MiB, sampled peak 62.41 MiB over the same interval. This exceeds the 60 MB target. |
| Native adapter latency | 100 synthetic text commits to the production adapter and observation in its dedicated WinForms field. p50 3.66 ms, p95 5.31 ms. This measurement excludes LAN transit and phone activation. |
| Android battery | Samsung remained USB-powered and charging at 86%. A valid battery-drain comparison against an unplugged idle baseline could not be obtained in this configuration. |

M6 tracks full LAN key-to-injection and awake-activation p95 measurements, an unplugged Android battery comparison and memory tuning. The native latency result establishes the Windows adapter cost only.

## Reproduce

Use the existing build commands in M4 validation, then run the hardening checks, storage/privacy test and native input fixture. The core executable includes the seeded checks in CI.

```powershell
dotnet run --project desktop/tests/RemoteKeyboard.Core.Tests -c Release
dotnet run --project desktop/tests/RemoteKeyboard.Windows.Spike -c Release -- --storage-privacy
dotnet run --project desktop/tests/RemoteKeyboard.Windows.Spike -c Release -- --production-input
dotnet run --project desktop/tests/RemoteKeyboard.Windows.Spike -c Release
dotnet publish desktop/RemoteKeyboard.Windows -c Release -r win-x64 --self-contained -o artifacts/m5-production
.\desktop\tests\RemoteKeyboard.Windows.Spike\Measure-Idle.ps1 -Executable artifacts/m5-production/RemoteKeyboard.Windows.exe
```

For each VPN configuration, run Test-LanInterop.ps1 with the Samsung serial, adb path, approved phone address and NativeInput switch as described in M4 validation. The user controls VPN configuration and unlocks the device.
