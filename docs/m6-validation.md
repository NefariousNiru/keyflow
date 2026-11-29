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
| Core and transport regression | Seeded protocol/focus checks, DPAPI privacy/tamper checks, TLS pinning/ciphertext checks, route-loss cleanup and heartbeat/watchdog checks passed. |
| Screenshots | README images capture the actual LAVA setup screen and Windows installer welcome page. |

Stable signing provisioning, signed-APK installation/update and final release-asset verification must complete before publication. The tag workflow verifies the APK signature and publishes a draft only after its build/test steps pass. Signed Android key provisioning requires explicit approval for protected local storage and encrypted GitHub secret transfer.

## Scope and limits

The installer smoke test used the available Windows 10 machine, with the runtime loaded from the package. It was not a clean Windows VM test. Windows 11, interactive credential deletion, UAC firewall enforcement, the full application/security-boundary matrix, end-to-end latency and unplugged battery validation remain explicitly tracked in M6. Earlier M1–M5 evidence supplies the tested pairing, native input, Samsung/LAVA lifecycle and VPN outcomes.

The release notes describe v0.0.1 as an initial release and identify the outstanding checks. Packaging implementation does not turn unverified production assurance items into passed tests.

## Reproduce

    .\packaging\Build-Release.ps1 -Version 0.0.1 -WindowsOnly
    .\packaging\windows\Test-Installer.ps1 -Installer artifacts/release/KeyFlow-0.0.1-windows-x64-setup.exe

For signed builds, supply the protected signing environment variables described in packaging/RELEASE.md, then run Build-Release.ps1 without WindowsOnly. Use apksigner verify and compare the published SHA-256 checksums after downloading.
