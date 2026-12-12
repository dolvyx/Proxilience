import java.io.File
import java.net.URI
import java.security.MessageDigest

plugins {
    id("com.android.application")
    // The Flutter Gradle Plugin must be applied after the Android and Kotlin Gradle plugins.
    id("dev.flutter.flutter-gradle-plugin")
}

android {
    namespace = "com.dolvyx.proxilience"
    compileSdk = flutter.compileSdkVersion
    ndkVersion = flutter.ndkVersion

    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_17
        targetCompatibility = JavaVersion.VERSION_17
    }

    defaultConfig {
        // TODO: Specify your own unique Application ID (https://developer.android.com/studio/build/application-id.html).
        applicationId = "com.dolvyx.proxilience"
        // You can update the following values to match your application needs.
        // For more information, see: https://flutter.dev/to/review-gradle-config.
        minSdk = maxOf(flutter.minSdkVersion, 24)
        targetSdk = flutter.targetSdkVersion
        // Uses the version code from pubspec.yaml. When using split APKs, 1000 * ABI_VERSION
        // is added automatically by Flutter. (https://developer.android.com/studio/build/configure-apk-splits#configure-APK-versions)
        // You can force using the value of versionCode by specifying the `-P force-version-code-ignoring-abi=true`
        // flag during build.
        versionCode = flutter.versionCode
        versionName = flutter.versionName
    }

    buildTypes {
        release {
            // TODO: Add your own signing config for the release build.
            // Signing with the debug keys for now, so `flutter run --release` works.
            signingConfig = signingConfigs.getByName("debug")
        }
    }
}

kotlin {
    compilerOptions {
        jvmTarget = org.jetbrains.kotlin.gradle.dsl.JvmTarget.JVM_17
    }
}

flutter {
    source = "../.."
}

val libboxVersion = "1.14.7"
val libboxSha256 = "5876e77032dfecbe0f4d5f8ac2781a63dabcbdb9c0c121e0ed01213d55921157"
val libboxAar = file("libs/libbox.aar")

fun sha256(file: File): String {
    val digest = MessageDigest.getInstance("SHA-256")
    file.inputStream().use { input ->
        val buffer = ByteArray(1024 * 1024)
        while (true) {
            val read = input.read(buffer)
            if (read <= 0) break
            digest.update(buffer, 0, read)
        }
    }
    return digest.digest().joinToString("") { byte -> "%02x".format(byte) }
}

fun ensureLibbox() {
    if (libboxAar.exists() && sha256(libboxAar) == libboxSha256) return
    libboxAar.parentFile.mkdirs()
    val partial = File(libboxAar.parentFile, "libbox.aar.part")
    try {
        URI("https://github.com/singbox-android/libbox/releases/download/$libboxVersion/libbox.aar")
            .toURL()
            .openStream()
            .use { input -> partial.outputStream().use { output -> input.copyTo(output) } }
    } catch (error: Exception) {
        partial.delete()
        throw GradleException("Could not download libbox $libboxVersion: ${error.message}")
    }
    val actual = sha256(partial)
    if (actual != libboxSha256) {
        partial.delete()
        throw GradleException("libbox.aar SHA-256 mismatch: $actual")
    }
    if (libboxAar.exists()) libboxAar.delete()
    if (!partial.renameTo(libboxAar)) {
        partial.copyTo(libboxAar, overwrite = true)
        partial.delete()
    }
}

ensureLibbox()

dependencies {
    implementation(files("libs/libbox.aar"))
}
