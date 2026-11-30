# MILESTONE_RELEASE_v0.0.2.md — KeyFlow

Follow `AGENTS.md`. Build on v0.0.1; this release focuses on bug fixes, usability, and distribution quality. Preserve existing security, privacy, local-network, and 30-day authorization guarantees. Windows 10 and 11 remain mandatory targets. Complete and validate each milestone before advancing.

## M1 — Desktop UI, pairing and connection experience
- [x] Investigate Windows lock-screen PIN entry. Unsupported within the ordinary-user security model: keep locked/secure desktops blocked; do not add elevation, a credential provider or a service. See the investigation in the validation notes.
- [x] Replace the right-click-dependent workflow with a polished, modern desktop window accessible by clicking the tray icon. Use consistent iconography, typography, spacing, and themes. Keep the tray and background behavior.
- [x] Provide clear first-time setup guidance, pairing instructions, connection status, trusted Wi-Fi settings, pause, disconnect and device removal. Explain unfamiliar options briefly where they appear.
- [x] Display the computer's relevant local Wi-Fi IP address with a copy action for manual pairing when discovery fails. Handle multiple adapters, VPNs and changing addresses without showing a misleading default.
- [x] Enforce a single authorized phone–computer pairing on both sides. Hide the pairing action while paired; show the connected device and reconnect status instead. Require explicit removal/replacement or authorization expiry before pairing again. Never allow simultaneous peers.
- [ ] Make automatic reconnect seamless after Wi-Fi interruption, app restart and sleep/resume without a new OTP within the original authorization window. Preserve revocation and expiry behavior; never replay stale input.
- [ ] Make the desktop UI per-monitor DPI aware and responsive at 100%, 125%, 150%, 200%, 250% and 300% Windows display scaling. Pairing codes, IP addresses, controls and text must remain visible and usable on small screens and across monitors; use adaptive layouts and scrolling as needed.

**Development gate:** Verify implementation, pairing/security, reconnect and responsive layouts on the available Windows 10/Android targets. Windows 11 and remaining physical acceptance checks stay mandatory release validations, without blocking development. No clipped codes or inaccessible actions in tested layouts.

**M1 development gate satisfied on the available Windows 10/LAVA targets.** Per the user's scope clarification, Windows 11 validation is a pending release requirement, not a development gate. Compatibility is estimated from the shared WinForms, PerMonitorV2, UIA, DPAPI and Schannel APIs; no Windows 11 pass is claimed. Reconnect is implemented and real Wi-Fi interruption/recovery plus process-restart authentication passed without a new OTP. DPI layout and pairing-code checks passed at six synthetic scales, including constrained-window scrolling. Actual Windows sleep/resume, physical display-scaling/monitor transitions and interactive discovery/setup acceptance remain explicitly pending release checks; the final two boxes remain unchecked until their complete validation is recorded. See [v0.0.2 M1 validation](v0.0.2-m1-validation.md). This PR does not begin M2.

## M2 — Android UI and native typing experience

**M2 development gate satisfied on Windows 10/LAVA.** Native editor/protocol tests and the complete real-Wi-Fi Gboard/toolbar/lifecycle fixture passed after fixing an Fn-layer key-handler reuse defect. See [M2 validation](v0.0.2-m2-validation.md). Samsung-specific IME, language/suggestion, long-name/large-font and broader OEM acceptance remain explicitly pending release checks, without provisioning more devices or operating systems. No unverified physical check is marked passed.

- [x] Simplify and polish the Android setup and connection screens. Clearly distinguish discovery, manual IP entry, pairing, permissions and connection status. Fix overflowing Windows Bluetooth/discovery names and long text using responsive layouts.
- [x] Replace the custom QWERTY keyboard with the user's existing Android input method (e.g., Gboard or Samsung Keyboard). Anchor the keyboard at the bottom and forward committed text to Windows; retain native suggestions, language switching and composition where supported. Avoid duplicate or premature text transmission.
- [x] Provide a compact accessory toolbar above the native keyboard for Ctrl, Alt, Shift, Win, Esc, Tab, Fn/function keys (F1–F12), navigation and other Windows-specific shortcuts. Fn is a toolbar layer, not a universal Windows key. Support modifiers, combinations and safe release on disconnect.
- [x] Preserve automatic activation/dismissal and supported screen-wake/lock-screen behavior. Use the existing notification fallback where Android prevents native IME activation; do not bypass secure keyguard or require users to replace their preferred keyboard.
- [x] Mirror the desktop single-device state: no redundant pairing action when already paired, clear reconnect feedback and explicit device removal. Keep the Android experience minimal and consistent with desktop styling.

**Development gate:** Verify native typing, edits/composition, shortcuts, rotation, reconnect and activation on available physical Android. Samsung-specific, language/suggestion, long-name and larger-font acceptance stay release requirements. Document IME/context and lock-screen limits; do not claim unsupported or untested behavior.

## M3 — Installer, signing, updates and uninstall

- [ ] Improve the Windows installer with a clean setup flow, the actual project open-source license and acceptance step, required third-party notices, and clear startup/installation options. Use `KeyFlow` as the installed program, shortcut and uninstall display name; retain version information in metadata and About.
- [ ] Distribute clearly unsigned Windows executables/installers through GitHub Releases with SHA-256 checksums and GitHub Artifact Attestations. Keep Authenticode optional for future releases; no paid certificates, Microsoft service or additional account is required. Never install self-signed certificates into users' trusted stores or disable Windows security protections. Document potential SmartScreen warnings.
- [ ] Implement cryptographically authenticated automatic updates through official GitHub Releases using project-controlled signing keys held in protected GitHub Actions secrets and a pinned public verification key in the app. Verify signed release metadata and installer integrity; reject tampering, substituted keys and downgrades. Preserve Windows security prompts and provide clear update controls. No arbitrary remote execution, telemetry or keystroke data.
- [ ] Perform upgrades by replacing application binaries through the installer, preserving trusted Wi-Fi, pairing credentials, authorization expiry and preferences. Use a stable installer/application identity across versions; recover safely from failed upgrades and avoid duplicate uninstall entries. Retain Android APK signing identity for in-place updates.
- [ ] Investigate the v0.0.1 uninstall warning. Identify the exact leftover files/directories, why they remain, and whether they are safe to remove. Clean application-owned artifacts where possible; offer an explicit option to remove saved settings and pairing data. Report exact remaining paths and manual removal instructions when cleanup fails. Never delete unrelated user files.

**Development gate:** Verify clean install, cryptographically authenticated upgrade from v0.0.1, retained settings/pairing, failed/tampered update handling and uninstall on the available Windows 10 PC. Windows 11 compatibility is estimated and physical acceptance remains tracked for release without blocking development. Document actual residual paths. Project-controlled update signatures, SHA-256 checksums and release provenance are required; Authenticode is optional and is not a release blocker.

## M4 — Release v0.0.2

- [ ] Resolve the still-unverified security, platform, lifecycle and performance requirements carried forward in the [v0.0.1 release checklist](v0.0.1-milestones.md#m6--packaging-release-and-documentation). The new roadmap does not waive them.

- [ ] Run regression tests for pairing, LAN/VPN, reconnect, native keyboard, shortcuts, DPI, activation, installer, updates and uninstall. Record evidence and resolve release-blocking failures.
- [ ] Update README, first-time setup instructions, screenshots, update/uninstall guidance, limitations and changelog to match the shipped experience.
- [ ] Build and verify the unsigned Windows setup EXE and existing-key signed Android APK through GitHub Actions; publish project-signed update metadata, SHA-256 checksums, GitHub Artifact Attestations and release notes with the `v0.0.2` tag after explicit release approval. Document SmartScreen warnings. Optional Authenticode must never be falsely claimed.

**Release gate:** M1–M3 pass with recorded evidence. No unresolved release-blocking defects or misleading compatibility claims. Update `MILESTONE_RELEASE_v0.0.2.md` only after actual validation and commit each completed milestone.
