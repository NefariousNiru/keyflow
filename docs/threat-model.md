# KeyFlow threat model and M5 review

## Assets and trust boundaries

Identity private keys, the authenticated peer pin, fixed authorization deadline and active focus target authorize keyboard input. The phone, desktop user session and their OS credential stores are trusted endpoints. Wi-Fi, access points, discovery advertisements and other LAN devices are untrusted. The foreground UIA provider is external code and may fail or stall.

| Threat | Implemented control | M5 evidence |
| --- | --- | --- |
| Passive LAN observation and active peer substitution | OTP J-PAKE binds both identities and context, followed by TLS proof of possession. Reconnect requires mutual pinned TLS with the existing authorization. | Existing pairing negative tests, peer pin rejection and bounded TCP-stream ciphertext inspection with synthetic text. |
| OTP guessing or replay | Explicit desktop arming, two-minute expiry, five attempts, single use, throttling and cooldown. | Core pairing-window regression. |
| Stale or replayed input | Session IDs, ordered sequence, fresh focus generation, bounded queues and no replay after recovery. | Seeded focus-churn and replay tests, Android model tests and physical reconnect tests. |
| A compromised paired phone | Strict canonical-key and Unicode schema, traffic limits, per-event target validation, password suppression, exclusions, pause and revocation. A trusted peer can still type into an authorized editable field. | Core and native safety fixtures. |
| Locked, elevated or changed desktop target | Input desktop and foreground checks, UIA identity and read-only checks, ordinary-user SendInput/UIPI, session lock cancellation, session-owned key release. | Available native fixtures. Full boundary and application matrix remains in M6. |
| Malformed or corrupted records | Frame bounds, strict UTF-8 and schema validation, DPAPI/Keystore, atomic protected writes and fixed expiry. Corrupt pins now produce a controlled invalid-data rejection. | Seeded frame tests, corrupt pin tests, DPAPI tamper rejection and storage allowlist. |
| Route changes and VPN restrictions | Trusted network metadata, local endpoint restrictions, per-network binding only when VPN is absent, normal app route with VPN, fail-closed status when local access is denied. | Samsung/Windows VPN configuration results in M5 validation. |
| External UIA provider stalls | Coalesced bounded MTA work, injection deadline and a background worker with bounded shutdown wait. | Native fixture and source review. A provider can deny service to its own target. |
| Android background suspension | Connected-device foreground notification, focus-scoped fallback, explicit wake opt-in, no keyguard dismissal, no permanent wake lock. Samsung guidance opens ordinary app settings. | Samsung lifecycle results in M5 validation. |

## Privacy review

Production sources contain no key-content logging or analytics endpoints. Windows persists DPAPI identity/peer records, selected Wi-Fi, exclusions and optional startup configuration. Android persists Keystore-backed identity and peer data, trusted network metadata, companion selection and minimal keyboard settings. Input batches are bounded transient memory. The test-only storage check verifies the Windows storage allowlist and DPAPI ciphertext and rejects tampering. The TLS test captures at most 64 KiB of encrypted socket writes in memory and discards them.

Discovery emits a randomized local service label. Pairing and TLS connect only to accepted local endpoints. Build tools and dependency audits use package repositories during development. The production transport has no relay or external HTTP client.

## Residual risks and release work

An unlocked trusted device or compromised OS can abuse its authorized access. OS paging, user-generated crash dumps and other software can expose process memory. A focus switch can race a Win32 input enqueue because Windows offers no atomic focus-check-and-inject API. UIA coverage varies by application. Key ownership is limited by Windows input APIs and cannot perfectly distinguish a physical key pressed after a remote key-down. VPN kill switches and access-point isolation may block all local traffic. Samsung battery policies can delay background delivery.

M6 retains packet-level privacy review on release builds, full boundary validation, long-duration stress, battery baseline and unresolved performance measurements. Development testing uses synthetic content only.
