# M6 packaging validation

The release implementation builds a per-user Windows x64 setup EXE, a signed Android APK and SHA-256 checksums. Windows artifacts include the .NET runtime. Tag publication uses a dedicated GitHub release environment and the release identity retained for Android updates.

| Check | Recorded evidence |
| --- | --- |
| Windows Release build | Solution build passed with zero warnings and errors. Self-contained Windows x64 publish completed. |
| Installer compilation | Inno Setup 6.7.4 download matched its pinned SHA-256 and passed Authenticode verification. The KeyFlow installer compiled successfully. KeyFlow's own Windows binaries remain unsigned. |
| Install and upgrade | The installer installed twice into an isolated per-user directory on Windows 10 build 19045. Required executable, runtime, firewall helpers, notices and uninstaller were present. |
| Startup opt-in | Initial silent install left startup unchanged. An explicit startup task on upgrade created the expected HKCU entry. Uninstall removed it. The test restored any pre-existing value afterward. |
| Bundled runtime | The installed process loaded coreclr.dll from its installation directory. It stayed running, a second invocation exited, and the supported exit signal stopped the original process. |
| Uninstall | Silent uninstall removed the installed application executable and startup entry while preserving existing pairing data. Interactive credential deletion and UAC firewall cleanup are implemented but were not exercised in the silent test. |
| Android source build | Debug, instrumentation and unsigned Release APK builds and Android lint passed on the local toolchain. JVM unit tests reported NO-SOURCE. |
| Stable Android signing | Created the approved RSA-3072 release identity outside the workspace with restricted local ACLs and a DPAPI CurrentUser password backup. Encrypted GitHub secrets are restricted to version-tag deployments. Signed Release build and release lint passed. |
| Signed LAVA installation/update | Replaced the disposable development APK after confirming no saved pairing existed. The signed v0.0.1 APK installed, updated with the same identity and cold-launched on LAVA Android 14. Installed package metadata reported versionCode 1, minSdk 29 and targetSdk 37 without DEBUGGABLE. |
| Published artifacts | The protected Release workflow and tag CI passed. Public v0.0.1 contains the signed APK, unsigned Windows installer, SHA256SUMS.txt and dependency notices. All assets were downloaded again and their published checksums verified. |
| Downloaded installer | The GitHub-built installer passed install, upgrade, startup opt-in, bundled-runtime loading, single-instance, graceful shutdown and silent uninstall checks on Windows 10. |
| Downloaded APK | The GitHub-built APK matched the stable signer certificate and updated and cold-launched successfully on the LAVA. |
| Core and transport regression | Seeded protocol/focus checks, DPAPI privacy/tamper checks, TLS pinning/ciphertext checks, route-loss cleanup and heartbeat/watchdog checks passed. |
| Screenshots | README images capture the actual LAVA setup screen and Windows installer welcome page. |

Stable signing provisioning, signed-APK installation/update and published-asset verification are complete with the user's explicit approval. The tag workflow verified the APK signature and published from its draft after the build/test steps passed.

The Android signer certificate SHA-256 fingerprint is 593767ec7b288abe5c66dd19a8a0c01f55a4230b9a50cd2f0c1e78b291bfba90.

| Published file | SHA-256 |
| --- | --- |
| KeyFlow-0.0.1-android.apk | b04be8e4ef5d793ba7842b94a637f7dd61a3a3eed348112e6e816a19c53a30ec |
| KeyFlow-0.0.1-windows-x64-setup.exe | cb8bc31da0db60acfddb53a688d216181c71045ff3e96f3fac520f68d692cb5e |

[Public release](https://github.com/NefariousNiru/keyflow/releases/tag/v0.0.1) · [Release workflow](https://github.com/NefariousNiru/keyflow/actions/runs/46309910302) · [Tag CI](https://github.com/NefariousNiru/keyflow/actions/runs/46309910286)

## Scope and limits

The installer smoke test used the available Windows 10 machine, with the runtime loaded from the package. It was not a clean Windows VM test. Windows 11, interactive credential deletion, UAC firewall enforcement, the full application/security-boundary matrix, end-to-end latency and unplugged battery validation remain explicitly tracked in M6. Earlier M1–M5 evidence supplies the tested pairing, native input, Samsung/LAVA lifecycle and VPN outcomes.

The release notes describe v0.0.1 as an initial release and identify the outstanding checks. Packaging implementation does not turn unverified production assurance items into passed tests.

## Reproduce

    .\packaging\Build-Release.ps1 -Version 0.0.1 -WindowsOnly
    .\packaging\windows\Test-Installer.ps1 -Installer artifacts/release/KeyFlow-0.0.1-windows-x64-setup.exe

For signed builds, supply the protected signing environment variables described in packaging/RELEASE.md, then run Build-Release.ps1 without WindowsOnly. Use apksigner verify and compare the published SHA-256 checksums after downloading.
