import java.io.FileInputStream
import java.util.Properties

plugins {
    id("com.android.application")
    // The Flutter Gradle Plugin must be applied after the Android and Kotlin Gradle plugins.
    id("dev.flutter.flutter-gradle-plugin")
}

// ---------------------------------------------------------------------------
// release 签名（本机私有配置，不入库）
//
// 背景：此前的 release 包直接复用 debug 证书签名，带来三个问题：
//   1. debug 证书是每台开发机各自生成的（~/.android/debug.keystore），
//      换一台电脑打包，签名就变了，现场已装手机无法覆盖升级，只能卸载重装；
//   2. debug 证书有效期只有 365 天，过期后同样无法升级；
//   3. 部分 ROM 对 debug 证书签名的 APK 安装校验更严。
//
// 现在固定使用一套自签 release 证书（RSA 4096 / 100 年），
// 凭据放在 mobile/android/key.properties（已 gitignore），
// 仓库是公开的，证书与密码绝不能提交。
//
// key.properties 缺失时不签名（构建能过但 APK 不可安装），
// 绝不静默回落到 debug 证书——那正是要消灭的行为。
// ---------------------------------------------------------------------------
val keystorePropertiesFile = rootProject.file("key.properties")
val keystoreProperties = Properties().apply {
    if (keystorePropertiesFile.exists()) {
        FileInputStream(keystorePropertiesFile).use { load(it) }
    }
}
val hasReleaseKeystore = keystorePropertiesFile.exists()

android {
    namespace = "com.sinan.sinan_mobile"

    // SDK 口径显式锁定，不跟随 flutter.* 默认值漂移（Flutter 升级改默认值时不至于
    // 悄悄抬高最低版本，把现场旧手持机踢出安装范围）：
    // - compileSdk 36 = Android 16，与 Flutter 3.50 引擎的编译目标一致；
    // - targetSdk 36 = 按 Android 16 行为适配（edge-to-edge、16 KB 页等），
    //   这是"适配到哪一版"，不是"最高只能装到哪一版"；
    // - minSdk 24 = Android 7.0，Flutter 3.50 引擎的最低要求，覆盖主流现场手机。
    // Android 没有 maxSdkVersion（<uses-sdk android:maxSdkVersion> 早已废弃且被 Play 忽略），
    // 装机上限由设备厂商的 Android 版本决定，App 侧只能声明下限与适配目标。
    compileSdk = 36
    ndkVersion = flutter.ndkVersion

    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_17
        targetCompatibility = JavaVersion.VERSION_17
    }

    defaultConfig {
        // TODO: Specify your own unique Application ID (https://developer.android.com/studio/build/application-id.html).
        applicationId = "com.sinan.sinan_mobile"
        // You can update the following values to match your application needs.
        // For more information, see: https://flutter.dev/to/review-gradle-config.
        minSdk = 24
        targetSdk = 36
        // Uses the version code from pubspec.yaml. When using split APKs, 1000 * ABI_VERSION
        // is added automatically by Flutter. (https://developer.android.com/studio/build/configure-apk-splits#configure-APK-versions)
        // You can force using the value of versionCode by specifying the `-P force-version-code-ignoring-abi=true`
        // flag during build.
        versionCode = flutter.versionCode
        versionName = flutter.versionName
    }

    // 现场端只提供中文界面（英文仅作 Material 组件兜底），
    // 但 AndroidX / image_picker 等依赖自带几十种语言的字符串资源。
    // 裁剪到 zh + en，release 包里不再携带用不到的语言，减小 APK。
    // AGP 9 的公开 DSL 是 androidResources.localeFilters（旧 resourceConfigurations 已废弃）。
    androidResources {
        localeFilters += listOf("zh", "en")
    }

    packaging {
        // Flutter 默认把 libflutter.so / libapp.so 以“未压缩”方式存进 APK
        // （启动时直接 mmap，省一次解压）。现场端主要靠 U 盘/微信分发 APK，
        // 传输体积比首次启动快几十毫秒更重要，因此改为压缩存储：
        // APK 内 .so 压掉约一半，安装时由系统解压，运行时行为不变。
        jniLibs {
            useLegacyPackaging = true
        }
    }

    signingConfigs {
        if (hasReleaseKeystore) {
            create("release") {
                keyAlias = keystoreProperties.getProperty("keyAlias")
                keyPassword = keystoreProperties.getProperty("keyPassword")
                storeFile = rootProject.file(keystoreProperties.getProperty("storeFile"))
                storePassword = keystoreProperties.getProperty("storePassword")
                // minSdk 24（Android 7.0）不需要 v1（JAR）签名；
                // v2 覆盖 7.0+，v3 覆盖 9.0+（密钥轮换等增强），两者同时写入不冲突。
                enableV1Signing = false
                enableV2Signing = true
                enableV3Signing = true
                enableV4Signing = false
            }
        }
    }

    buildTypes {
        release {
            // 正式证书签名；缺 key.properties 时保持未签名（不可安装），不回落 debug 证书。
            if (hasReleaseKeystore) {
                signingConfig = signingConfigs.getByName("release")
            } else {
                logger.warn("缺少 mobile/android/key.properties：release 包将不签名，无法安装。")
            }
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
