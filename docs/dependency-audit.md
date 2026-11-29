# M5 dependency review

No runtime dependency was added by M5. Direct versions remain pinned in the project and Gradle files. NuGet auditing covers transitive packages, and Dependabot now checks NuGet, Gradle and workflow actions weekly.

| Component | Direct version | License and use |
| --- | --- | --- |
| BouncyCastle.Cryptography | 2.7.0 | MIT, maintained J-PAKE implementation on Windows. |
| bcprov-jdk18on | 1.87 | MIT, interoperable Android J-PAKE implementation. |
| AndroidX activity-compose | 1.10.1 | Apache-2.0, activity and Compose integration. |
| AndroidX Compose Material3 | 1.3.2 | Apache-2.0, native keyboard and setup UI. |
| Android Gradle plugin | 9.1.1 | Apache-2.0 build tooling. |
| Kotlin Compose plugin | 2.2.10 | Apache-2.0 build tooling. |

Bouncy Castle requires its copyright and permission notice with distributions. AndroidX/Kotlin and transitive Android dependencies require their applicable license notices. Packaging must include the resolved distribution notices in M6. [Bouncy Castle licensing](https://www.bouncycastle.org/about/license/) · [AndroidX license](https://android.googlesource.com/platform/frameworks/support/+/androidx-main/LICENSE.txt) · [Kotlin license](https://github.com/JetBrains/kotlin/blob/master/license/LICENSE.txt)

The local NuGet vulnerability audit reported no vulnerable packages in the configured source on 2026-11-29. This is a point-in-time dependency check. The Gradle resolved dependency graph was reviewed with the debug runtime configuration. An Android transitive advisory scan and release notice inventory remain M6 requirements.

```powershell
dotnet list desktop/RemoteKeyboard.slnx package --vulnerable --include-transitive
cd android
.\gradlew.bat :app:dependencies --configuration debugRuntimeClasspath
```
