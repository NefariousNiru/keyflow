# MILESTONE.md — Implementation roadmap

Follow AGENTS.md. Development gates govern when implementation can advance. Production release gates are mandatory and require recorded evidence. Unavailable hardware or OS environments leave their validation pending and do not by themselves block subsequent development. Check boxes only after recording actual evidence. Windows 10 22H2 x64 and Windows 11 x64 are mandatory production targets. Develop on Windows; no Linux components. Do not build the full product in one change.

## M0 — Scaffold and risk discovery

- [x] Scaffold the monorepo, desktop and Android projects, test projects, protocol and docs, and baseline Windows/Android CI.
- [x] Record the transport, framing, OS adapter boundaries, trusted-LAN and privacy design, and J-PAKE feasibility evidence.
- [x] Demonstrate initial feasibility on Windows 10 22H2 and LAVA Android 14 using synthetic inputs.

**Development gate closed.** Windows 10 passed the native UIA, SendInput and TLS 1.2 probes. The LAVA demonstrated foreground launch, notification fallback after a background launch denial, and fallback posting while asleep and during forced Doze. Both platforms confirmed matching J-PAKE codes and rejected mismatched codes. See the [validation matrix](docs/m0-validation.md).

M1 implemented production identity binding. Remaining release validation is tracked in [M6](#m6--packaging-release-and-documentation).

## M1 — Protocol and secure transport

- [x] Define versioned messages for capabilities, focus generations, key and Unicode input, release, heartbeat, errors and pause, with strict limits and canonical keys.
- [x] Implement the desktop core and Android trust paths, OTP pairing, mutual TLS, protected storage, revocation and fixed 30-day authorization.
- [x] Run the Windows in-memory focus/input harness against the Android test client with no production OS injection.
- [x] Test interoperability, wrong OTP, throttling, unknown and substituted identities, replay, malformed frames, expiry during an active session, clock rollback, revocation, disconnect and stale focus.
- [x] Bind the protocol context and both long-term device identities to the OTP-authenticated exchange and verify TLS proof of possession before trust is persisted.

**Development gate closed.** The Windows 10 and LAVA end-to-end workflow paired, exchanged authenticated application frames and reconnected from persisted credentials. Negative security cases passed on the connected device and in component tests. See the [M1 validation notes](docs/m1-validation.md) for evidence and [M6](#m6--packaging-release-and-documentation) for remaining release validation.

## M2 — LAN discovery, VPN and recovery
- [x] Implement trusted Wi-Fi selection, interface/network callbacks, mDNS/NSD and manual IP entry, with scoped firewall setup for Private and explicitly selected Public Wi-Fi.
- [x] Implement per-network binding where permitted, reconnect/backoff, heartbeat/watchdog, sleep/resume and route-change handling.
- [x] Verify refusal of Public Wi-Fi without explicit approval, off-subnet and mismatched Wi-Fi rejection, live phone network callbacks, session watchdog and held-key cleanup on route denial.
- Development gate: reconnect without re-pairing inside authorization window; blocked LAN fails safely with meaningful status; no off-LAN input.

**Development gate closed.** Windows 10 and LAVA paired over explicitly selected Public Wi-Fi, exchanged authenticated synthetic input and automatically reconnected after real Wi-Fi loss with the original authorization. See the [M2 validation notes](docs/m2-validation.md) for evidence and [M6](#m6--packaging-release-and-documentation) for remaining release validation.

## M3 — Android keyboard and lifecycle
- [x] Implement keyboard renderer, canonical key mapping, Unicode commits, shortcuts, sticky and held modifiers, repeat, rotation, haptics and setup controls.
- [x] Implement foreground service, focus-scoped automatic activation and dismissal, Android companion chooser, opt-in wake/keyguard presentation and notification fallback.
- [x] Run the Windows test harness and LAVA over Wi-Fi. Verify keyboard ordering, repeat, Unicode, rotation, dismissal, trusted reconnect, awake/background activation paths, screen-off focus, secure keyguard, forced Doze and no automatic service start after reboot.

**Development gate closed.** LAVA and Windows 10 demonstrated a usable keyboard over authenticated Wi-Fi, safe dismissal and reconnect, and the phone's foreground and notification activation paths. See the [M3 validation notes](docs/m3-validation.md) for evidence and [M6](#m6--packaging-release-and-documentation) for remaining release validation.

## M3.5 — KeyFlow visual identity
- [x] Use shared KeyFlow icon artwork for the Android launcher and splash and the Windows executable and tray.
- [x] Apply the KeyFlow name and soft glass styling to setup and keyboard, with a matching Windows palette and native high-contrast support.
- [Visual identity and validation](docs/m3.5-validation.md)

## M4 — Windows native integration
- [x] Interactive user agent, UIA editable focus detection and bounded click fallback, debounce, focus generation and session-lock monitor.
- [x] Win32 injection, Unicode and scan-code mapping, modifier ownership/release; manual mode, sensitive-field policy and secure desktop protection.
- [x] Tray, startup opt-in, DPAPI storage, pairing/revocation window, pause/exit, single instance and bounded shutdown.
- [x] Verify native editable input, Unicode, scan codes, automatic password suppression, pause and stale-target rejection in the production adapter. Pair and type from LAVA over Wi-Fi and recover without re-pairing.

**Development gate closed.** The Windows 10 production adapter accepted authenticated LAVA input in a dedicated editable fixture and rejected the tested unsafe target states. See [M4 validation](docs/m4-validation.md). Remaining production application and platform checks are tracked in M6.

## M5 — Hardening and performance
- [x] Review threat model and dependency licensing, add seeded protocol/focus stress tests and inspect protected storage and bounded TCP-stream ciphertext with synthetic content.
- [x] Harden corrupted trust records and native key ownership/release. Run stale-focus, replay, expiry, rollback, route-loss and watchdog regressions.
- [x] Measure desktop idle CPU/working set and native input latency on Windows 10, recording actual results and target gaps.
- [x] Review production logging, persistence and network endpoints and document residual privacy and OS risks.
- [x] Verify authenticated native typing and reconnect on the connected Samsung with PC VPN only, mobile VPN only and both VPNs enabled.
- [x] Validate Samsung keyboard, rotation, dismissal, notification fallback, screen-off behavior, secure keyguard and forced Doze. Add Samsung battery guidance through ordinary app settings.
- [x] Validate TLS 1.2 ECDHE/AEAD and mutual pin authentication on Windows 10. Add protected storage and TLS regressions to CI and weekly dependency updates.

**Development gate closed.** The [M5 validation notes](docs/m5-validation.md) record local hardening, privacy, Samsung and performance results. M6 tracks remaining battery, end-to-end latency, memory and release-platform evidence. Physical testing for M5 is limited to the connected Samsung and Windows 10 development PC.

## M6 — Packaging, release and documentation
- [x] Final README with installation, pairing, feature overview, permissions, VPN/lock-screen caveats, actual screenshots, architecture, build commands, troubleshooting and security reporting.
- [x] Implement self-contained Windows x64 publish and standalone per-user setup EXE, opt-in startup, upgrade, graceful shutdown and uninstall. Smoke-test installation, bundled runtime loading, startup opt-in, upgrade and uninstall on the available Windows 10 PC.
- [ ] Complete clean install, upgrade, startup and uninstall on clean Windows 10 22H2 and Windows 11 VMs, including firewall-rule enforcement and interactive credential removal.
- [x] Stable signed Android release APK; verify signature, release metadata, install and same-key update on LAVA Android 14. Android SDK/ABI support documented.
- [x] Implement PR checks and a tag release workflow that tests sources, builds setup EXE and signed APK, verifies signatures, and publishes SHA-256 checksums, dependency notices and versioned release notes through a draft.
- [x] Provision protected stable signing secrets, publish v0.0.1 and independently verify the downloaded APK, installer and checksums. Windows artifacts are explicitly unsigned.
- Development gate: build and smoke-test the installer and APK on available targets.

**Packaging development gate closed.** v0.0.1 is published with the signed APK, unsigned self-contained Windows installer, checksums and release notes. Installation/update and downloaded-asset checks passed on the available LAVA and Windows 10 PC. See [M6 validation](docs/m6-validation.md). The user requested initial artifact delivery using available hardware. Unverified production assurance items below remain visible and unchecked.

### Release validation carried forward from M0–M3

- [ ] **M0/M1 — Production pairing and Windows safety.** Exercise production pairing UI, identity binding and proof of possession, wrong OTP and substituted identities, revocation and fixed expiry on the release platforms. Verify ordinary-user UIA and input injection in external apps, including elevated-app/UIPI boundaries, Windows lock and secure desktop.
- [ ] **M0/M1 — Target devices and TLS.** Complete Windows 10 22H2 and Windows 11 x64 coverage and physical Samsung and supported Android coverage. Record actual Android-to-Windows TLS versions, cipher suites and mutual identity checks. Verify hosted PR and release checks.
- [ ] **M2 — Discovery and firewall.** Verify Private-network mDNS/NSD and manual IP fallback, and enforce installed Private and explicitly opted-in Public firewall rules, including rejection of a Public source other than the approved on-link phone IPv4 address.
- [ ] **M2 — Network changes and VPN.** Verify recovery without re-pairing after actual IP/DHCP changes, roaming and Windows/Android sleep or resume. Test same-SSID/different-BSSID and a separate untrusted AP, VPN LAN-allowed and LAN-blocked profiles, AP isolation and Android 17 local-network permission variants. Verify blocked access fails securely.
- [ ] **M0/M3 — Android activation.** Verify real companion consent and removal with a discoverable Windows desktop, background launch exemptions, and notification fallback when Bluetooth is unavailable, the association is removed, or Android denies a launch. Test notification permission allowed and denied, notification tap from secure keyguard, and opt-in wake and lock-screen display with typing disabled while locked.
- [ ] **M0/M3 — Android lifecycle.** Verify force-stop recovery and explicit post-boot restart with persisted trust on release builds. Measure natural Doze and battery drain against idle baseline, test battery saver, and verify foreground, background, screen-off, secure keyguard, companion and notification behavior under Samsung OEM power management.
- [ ] **M3 — Released keyboard.** Verify hardware touch-held modifiers, haptic feedback and latency with the signed APK, plus end-to-end focus and native SendInput with the production Windows agent.
- [ ] **M3.5 — Release branding.** Verify the Android launcher icon and cold-start splash on supported Android versions, including API 29–30 and themed icon launchers. Verify Windows executable, tray and installer icon presentation on Windows 10 and Windows 11, including high contrast and display scaling.
- [ ] **M4 — Windows applications and boundaries.** Test Notepad, Chrome/Edge input and contenteditable, VS Code, Office, terminals, read-only and password fields, same-field clicks, focus changes, Windows lock and unlock, elevated apps/UIPI, secure desktop and disconnect mid-shortcut. Verify manual arming, one-minute expiry, exclusion controls, session-owned key release and fail-closed target checks on supported Windows versions.
- [ ] **M4 — Desktop lifecycle and controls.** Validate tray pair/revoke, OTP expiry and success dismissal, pause/resume, startup opt-in, single instance and clean shutdown in the installed product. Verify revocation, lock and network changes close active sessions and that input stays blocked until a fresh authorized target exists.
- [ ] **M5 — Performance and battery.** Measure full LAN key-to-injection p95 and awake activation p95 with synchronized measurement boundaries, plus unplugged Samsung battery drain against an idle baseline. Tune desktop memory toward the target after the measured 61.36 MiB mean. Preserve existing security checks.
- [ ] **M5 — Release hardening evidence.** Complete long-duration focus/concurrency, sleep and battery-saver stress, Android transitive advisory scanning and distribution license notices, packet-level release privacy review and remaining Windows 11/platform checks. Prefer TLS 1.3 on Windows 11 and retain TLS 1.2 ECDHE/AEAD on Windows 10.

**Production release gate.** Resolve release-blocking security failures and complete all mandatory AGENTS.md security, privacy, performance, compatibility and packaging checks. Tagged artifacts must install independently, tests must pass, and compatibility claims must match recorded evidence. Release only with explicit approval.
