# Release operations

Release builds run natively on Windows from a tag on master. PR workflows use no release signing secrets.

Active rulesets require PRs with passing Android and desktop CI for main/master. No approving review or owner-only merge restriction is required. Direct pushes are blocked. A separate ruleset blocks force pushes and deletion for every account. Version-tag deployments and release publication remain available.

1. Update Android versionName/versionCode, Windows version metadata and docs/releases versioned notes.
2. Build and test the PR, merge it, then push its numeric version tag such as v0.0.1.
3. The Release workflow verifies tag ancestry, runs core/storage/TLS and Android checks, builds the installer and signed APK, verifies the APK signature and publishes checksums and notes through a draft release.

The protected GitHub environment named release accepts version tags. It supplies ANDROID_KEYSTORE_BASE64, ANDROID_STORE_PASSWORD and ANDROID_KEY_PASSWORD. The signing file is decoded into runner temporary storage and removed after the build. Uploads contain the named installer, APK, notices and checksums.

Local signed builds need KEYFLOW_KEYSTORE_PATH, KEYFLOW_STORE_PASSWORD and KEYFLOW_KEY_PASSWORD in the process environment. The key alias is keyflow. Retain the stable key securely for future updates. The local password backup uses Windows DPAPI CurrentUser.

    .\packaging\Build-Release.ps1 -Version 0.0.2

The Windows installer is unsigned until an Authenticode identity is configured. Downloads and notes must say so. The installer tool is pinned to Inno Setup 6.7.4 with SHA-256 and Authenticode verification.

Full release builds also require `KEYFLOW_UPDATE_SIGNING_KEY_BASE64`: the project RSA private key, available only in the protected release environment. The embedded public key is `packaging/update-public-key.pem`. The build signs exact `release-manifest.json` bytes with RSA-PSS/SHA-256 and emits `release-manifest.sig`; checksums cover the payloads and metadata. Never export the private key into the repository or artifacts. The local backup is DPAPI CurrentUser protected outside the repository. Preserve that identity for future authenticated updates.

The tag workflow requires `UPDATE_SIGNING_KEY_BASE64` in the release environment and produces GitHub Artifact Attestations. Actual protected tag execution must be checked before release acceptance. PR builds do not receive signing secrets; `-WindowsOnly` produces a development installer without authenticated update metadata. Authenticode is optional and must never be claimed for unsigned files. SmartScreen may warn on unsigned downloads; users should verify the official release and checksums and retain Windows security protections.

The v0.0.1 application has no authenticated updater and requires a manual bootstrap upgrade. Later source builds offer opt-in daily updates, check signatures before installation, preserve Mark of the Web and wait for inactive pairing/connections. Authorization is not renewed by upgrades. Downloaded installers already launched may remain in `%LOCALAPPDATA%\Keyflow\Updates`; close setup before manually removing those cached `.exe` files. Do not delete pairing files unless revocation/removal is intended.

Failed uploads leave a draft that can be retried. The workflow rejects automatic replacement of a published release. Verify asset signatures/checksums after download. Record physical checks in docs/milestones/ and keep unverified requirements unchecked.
