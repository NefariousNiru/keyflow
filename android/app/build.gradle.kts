plugins {
    id("com.android.application") version "9.5.3"
    id("org.jetbrains.kotlin.plugin.compose") version "2.4.21"
}

android {
    namespace = "io.keyflow.remotekeyboard"
    compileSdk = 37

    defaultConfig {
        applicationId = "io.keyflow.remotekeyboard"
        minSdk = 29
        testInstrumentationRunner = "io.keyflow.remotekeyboard.protocol.ProtocolInstrumentation"
        targetSdk = 37
        versionCode = 1
        versionName = "0.0.1"
    }

    buildFeatures {
        compose = true
    }

    val releaseStore = System.getenv("KEYFLOW_KEYSTORE_PATH")
    if (releaseStore != null) {
        signingConfigs {
            create("stableRelease") {
                storeFile = file(releaseStore)
                storePassword = System.getenv("KEYFLOW_STORE_PASSWORD")
                    ?: error("Missing release store password.")
                keyAlias = "keyflow"
                keyPassword = System.getenv("KEYFLOW_KEY_PASSWORD")
                    ?: error("Missing release key password.")
            }
        }
        buildTypes.getByName("release") {
            signingConfig = signingConfigs.getByName("stableRelease")
        }
    }
}

dependencies {
    implementation("org.bouncycastle:bcprov-jdk18on:1.87")
    implementation("androidx.activity:activity-compose:1.10.1")
    implementation("androidx.compose.material3:material3:1.3.2")
}
