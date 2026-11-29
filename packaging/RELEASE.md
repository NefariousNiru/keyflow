# Release operations

Release builds run natively on Windows from a tag on master. PR workflows use no release signing secrets.

Active rulesets restrict updates and PR merges into main/master to the NefariousNiru account. A separate ruleset blocks force pushes and deletion of those branches for every account. These branch rules leave version-tag deployments and release-asset publication available.

1. Update Android versionName/versionCode, Windows version metadata and docs/releases versioned notes.
2. Build and test the PR, merge it, then push its numeric version tag such as v0.0.1.
3. The Release workflow verifies tag ancestry, runs core/storage/TLS and Android checks, builds the installer and signed APK, verifies the APK signature and publishes checksums and notes through a draft release.

The protected GitHub environment named release accepts version tags. It supplies ANDROID_KEYSTORE_BASE64, ANDROID_STORE_PASSWORD and ANDROID_KEY_PASSWORD. The signing file is decoded into runner temporary storage and removed after the build. Uploads contain the named installer, APK, notices and checksums.

Local signed builds need KEYFLOW_KEYSTORE_PATH, KEYFLOW_STORE_PASSWORD and KEYFLOW_KEY_PASSWORD in the process environment. The key alias is keyflow. Retain the stable key securely for future updates. The local password backup uses Windows DPAPI CurrentUser.

    .\packaging\Build-Release.ps1 -Version 0.0.1

The Windows installer is unsigned until an Authenticode identity is configured. Downloads and notes must say so. The installer tool is pinned to Inno Setup 6.7.4 with SHA-256 and Authenticode verification.

Failed uploads leave a draft that can be retried. The workflow rejects automatic replacement of a published release. Verify asset signatures/checksums after download. Record physical checks in docs/m6-validation.md and keep unverified requirements unchecked.
