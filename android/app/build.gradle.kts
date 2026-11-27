plugins {
    id("com.android.application")
    id("org.jetbrains.kotlin.android")
}

val runNumber = (System.getenv("RUN_NUMBER") ?: "0").toIntOrNull() ?: 0

android {
    namespace = "ir.wingart.screen"
    compileSdk = 34

    defaultConfig {
        applicationId = "ir.wingart.screen"
        minSdk = 21
        targetSdk = 34
        versionCode = if (runNumber > 0) runNumber else 1
        versionName = "1.0.$runNumber"
    }

    buildTypes {
        release {
            isMinifyEnabled = true
            isShrinkResources = true
            proguardFiles(getDefaultProguardFile("proguard-android-optimize.txt"))
            // Signed with the debug key so the APK installs directly. Swap in your own keystore for Play Store.
            signingConfig = signingConfigs.getByName("debug")
        }
    }

    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_17
        targetCompatibility = JavaVersion.VERSION_17
    }
    kotlinOptions {
        jvmTarget = "17"
    }
}
