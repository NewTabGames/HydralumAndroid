import java.util.Properties

plugins {
    id("com.android.application")
    id("com.google.protobuf")
    id("kotlin-parcelize")
}

// The menu itself, packed into the app: the setup screen puts these files in place.
val menuDlls = rootDir.resolve("../Others/out")
val menuPlugins = listOf("HydraMenu.dll", "HydralumMenu.dll", "MalumMenuPlus.dll")
val menuPatchers = listOf("HydralumAndroidFixes.dll")
// Compiled ahead for the phone, so the game starts faster. Others/out keeps the plain files.
val precompiled = layout.buildDirectory.dir("precompiled")
val precompile = tasks.register<Exec>("precompile") {
    val files = (menuPlugins + menuPatchers).map { menuDlls.resolve(it) }
    val script = rootDir.resolve("../tools/precompile.ps1")
    inputs.files(files, script)
    outputs.dir(precompiled)
    doFirst { files.forEach { check(it.isFile) { "Build the menu first, missing: ${it.name}" } } }
    commandLine("powershell", "-NoProfile", "-ExecutionPolicy", "Bypass", "-Command", "& '$script' -Files '${files.joinToString(";")}' " +
            "-To '${precompiled.get().asFile}' -With '${rootDir.resolve("../Others/refs/interop")}','$menuDlls'")
}
val menuFiles = tasks.register<Zip>("menuFiles") {
    dependsOn(precompile)
    from(precompiled) { include(menuPlugins); into("plugins") }
    from(precompiled) { include(menuPatchers); into("patchers") }
    archiveFileName = "hydralum.zip"
    destinationDirectory = layout.buildDirectory.dir("menu-assets")
    isPreserveFileTimestamps = false
    isReproducibleFileOrder = true
}
// What BepInEx otherwise makes on the phone (tools/make-ready-files.ps1). Made from the game, so it isn't in the repo, and
// a build without it works too: the first start then needs more memory and time.
val readyMade = tasks.register<Copy>("readyMade") {
    from(rootDir.resolve("../Others/ready-made")) { include("ready-made.zip") }
    into(layout.buildDirectory.dir("ready-made-assets"))
}
tasks.named("preBuild") { dependsOn(menuFiles, readyMade) }

dependencies {
    testImplementation("junit:junit:4.13.2")
    testImplementation("org.robolectric:robolectric:4.18.1")
    implementation("androidx.core:core:1.19.0")
    implementation("androidx.annotation:annotation:1.10.0")
    implementation("androidx.appcompat:appcompat:1.8.0")
    implementation("androidx.coordinatorlayout:coordinatorlayout:1.3.0")
    implementation("com.google.android.material:material:1.14.0")
    implementation("com.google.protobuf:protobuf-javalite:4.36.1")
}

// The key for public releases, made once by tools/make-release-key.ps1. Without it a release build comes out unsigned.
val signing = Properties().apply {
    val file = File(System.getenv("HYDRALUM_SIGNING") ?: (System.getProperty("user.home") + "/.android/hydralum-release.properties"))
    if (file.isFile) file.reader().use { load(it) }
}

android {
    namespace = "dev.allofus.fusioncore"
    compileSdk = 37

    sourceSets["main"].assets.srcDir(layout.buildDirectory.dir("menu-assets").get().asFile)
    sourceSets["main"].assets.srcDir(layout.buildDirectory.dir("ready-made-assets").get().asFile)

    testOptions {
        unitTests {
            isIncludeAndroidResources = true
            all {
                val shots = layout.buildDirectory.dir("shots").get().asFile
                it.maxHeapSize = "2g"; it.maxParallelForks = 3; it.systemProperty("shots", shots.path)
                it.doFirst { shots.mkdirs() }
            }
        }
    }

    buildFeatures {
        prefab = true
        buildConfig = true
    }

    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_17
        targetCompatibility = JavaVersion.VERSION_17
    }

    defaultConfig {
        minSdk = 26
        targetSdk = 36
        applicationId = "com.newtabgames.hydralum"     // never change it: phones would see a different app
        versionCode = 46
        versionName = "1.1.5"
        buildConfigField("String", "GAME_VERSION", "\"2026.12.1\"")     // the Among Us version the menu is built for
        ndk {
            abiFilters.add("arm64-v8a")
            // abiFilters.add("armeabi-v7a")
        }
        externalNativeBuild {
            cmake {
                // Keeps this PC's folder names out of the app
                val home = System.getProperty("user.home")
                for (path in listOf(home, home.replace('\\', '/'), rootDir.path, rootDir.path.replace('\\', '/'))) {
                    cppFlags("-ffile-prefix-map=$path=.")
                }
            }
        }
    }

    externalNativeBuild {
        cmake {
            path = File("./src/main/jni/CMakeLists.txt")
            version = "3.22.1"
        }
    }

    signingConfigs {
        if (!signing.isEmpty) create("release") {
            storeFile = File(signing.getProperty("file"))
            storePassword = signing.getProperty("password")
            keyAlias = signing.getProperty("alias")
            keyPassword = signing.getProperty("password")
        }
    }

    buildTypes {
        release {
            signingConfig = signingConfigs.findByName("release")
            vcsInfo.include = false
            // we don't need minify tbh
            isMinifyEnabled = false
            //noinspection NotShrinkingResources
            isShrinkResources = false
            proguardFiles("proguard-unity.txt", getDefaultProguardFile("proguard-android-optimize.txt"))
        }
    }

    packaging {
        jniLibs {
            useLegacyPackaging = true
            keepDebugSymbols += listOf("*/armeabi-v7a/*.so", "*/arm64-v8a/*.so")
        }
    }

    lint {
        checkOnly += "NewApi"       // something Android 8 to 12 don't have only fails on the phone itself
        fatal += "NewApi"
    }
}


protobuf {
    protoc {
        artifact = "com.google.protobuf:protoc:4.35.1"
    }
    generateProtoTasks {
        all().forEach { task ->
            task.builtins {
                create("java") {
                    option("lite")
                }
            }
        }
    }
}