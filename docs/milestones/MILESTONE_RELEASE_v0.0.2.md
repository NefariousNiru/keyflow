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

## M3 — Installer, updates and uninstall

Acceptance revised by the project owner for the early-stage v0.0.2 release. Security checks remain mandatory; unavailable platform checks are documented rather than claimed.

- [x] Apache-2.0 license acceptance, third-party notices, stable KeyFlow identity and per-user installer.
- [x] Unsigned Windows distributions; existing Android signing identity; RSA-PSS authenticated update manifests, checksum/version/key verification and preserved Windows prompts.
- [x] Baseline upgrade, retained settings/identity/original authorization, startup, launch and uninstall tested on Windows 10.
- [x] Focused failed upgrade: deny executable replacement, require setup failure and intact baseline executable, retry upgrade successfully, launch and uninstall successfully.
- [x] Essential cache cleanup: remove only stale GUID-named installer files, preserve recent/unrelated/active files, bound maintenance work. Noncritical cleanup enhancements deferred.
- [x] Mandatory PR Android and desktop CI passed on implementation commit `81cd234`; the merge remains gated by required checks on the final documentation head.

**Development gate:** closed under the revised acceptance criteria; required final-head CI still gates merge. The non-reproducible v0.0.1 uninstall warning is deferred; no cause or fix is claimed. Windows 11 and unavailable-device checks are unverified compatibility targets, deferred beyond this release by explicit owner instruction. See [actual validation](v0.0.2-m3-validation.md).

## M4 — Release v0.0.2

- [x] Owner explicitly authorized merge and release after revised M3 criteria pass.
- [x] Preserve existing security/privacy mechanisms and APK identity. Keep Windows unsigned and disclose SmartScreen warnings.
- [x] PR #14 merged at `ea47dc4` after all four final Android/desktop checks passed.
- [x] Run existing protected-tag pipeline for v0.0.2: installer, APK, checksums, signed update metadata, notices/license, release notes and GitHub Artifact Attestations.
- [x] Published assets downloaded; all checksums, pinned-key RSA-PSS manifest, existing APK identity and GitHub provenance verified. Public installer/APK URLs returned anonymous HTTP 200.

**Release gate:** revised M3 criteria, mandatory CI and release pipeline pass; published downloads pass integrity verification. No known security vulnerability, data loss or broken installation/update behavior may ship. Prior unverified compatibility/performance acceptance is retained in the archived checklist as deferred evidence, not marked passed.
**Release result:** [v0.0.2 published](https://github.com/NefariousNiru/keyflow/releases/tag/v0.0.2). [Release run 46348739324](https://github.com/NefariousNiru/keyflow/actions/runs/46348739324) passed. Revised release gate closed. The deferred checks above remain unverified.
