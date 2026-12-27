# Hydralum Android

[![Download](https://img.shields.io/badge/Download-Latest%20Release-00FFAA?style=flat-square&logo=github)](https://github.com/NewTabGames/HydralumAndroid/releases/latest)
[![License: GPL-3.0](https://img.shields.io/badge/License-GPL--3.0-blue.svg?style=flat-square)](https://www.gnu.org/licenses/gpl-3.0)
[![Discord](https://img.shields.io/badge/Discord-Join%20Community-5865F2?style=flat-square&logo=discord&logoColor=white)](https://discord.gg/GBg7hp7qAX)

[Hydralum](https://github.com/NewTabGames/Hydralum) for Android

Hydralum by TyGamer4 (GPL-3.0)

## Features

See the [Features Documentation](https://github.com/NewTabGames/Hydralum/blob/main/Features.md).

## Installation

You need a 64-bit phone with Android 8 or newer, and Among Us 2026.12.1 from the Play Store.

1. Download the APK from the [Releases page](https://github.com/NewTabGames/HydralumAndroid/releases/latest) and install it.
2. Open Hydralum and press the big button until it says **Start Among Us**.
3. Start the game. The first start takes a while.
4. Tap the Hydralum logo to open the menu.

To update, install the new APK over the old one.

### Free Chat

Before you start the game, open Hydralum and tap **Sign In**.

**With microG (stays signed in):**

1. Tap **Sign In with microG**. If you don't have microG yet, Hydralum opens [the page to get it](https://morphe.software/microg). Install it, then tap the button again.
2. Pick your Google account.
3. Start the game.

microG is a separate app that isn't made by us. Your Google account is signed in there, not in Hydralum. The official microG doesn't work for this.

**With a link (if microG doesn't work on your phone):**

1. Tap **Open Sign-In**, and sign in.
2. After signing in, do one of these:
   - Copy the page's URL, go back to Hydralum and tap **Paste & Save**.
   - Or tap **Share** in the browser's menu, then **Hydralum**.
3. Start the game.

Never send that URL to anyone, it can let people into your account.

A link lasts about an hour. Hydralum shows when you need a new one.

## Building from Source

You need Windows, the .NET 10 SDK, a JDK and the Android SDK.

```powershell
git clone https://github.com/NewTabGames/Hydralum.git
cd Hydralum
git clone https://github.com/NewTabGames/HydralumAndroid.git Others/AndroidVer/HydralumAndroid
cd Others/AndroidVer/HydralumAndroid

.\tools\get-build-files.ps1
dotnet build Menu/HydralumMenu.Android.csproj -c Release
dotnet build Patcher/HydralumAndroidFixes.csproj -c Release
cd App
.\gradlew.bat :fusionApp:assembleDebug
```

## Credits

- [MalumMenu](https://github.com/scp222thj/MalumMenu) by scp222thj & astra1dev
- [Hydra](https://github.com/MrDiamond64/Hydra) by MrDiamond64
- [FusionCore](https://github.com/All-Of-Us-Mods/FusionCore) by All Of Us Mods
- [SickoMenu](https://github.com/g0aty/SickoMenu) by g0aty
- [OnyxMenu](https://github.com/Veltrix-s/OnyxMenu) by Veltrix-s

All of them, and this project, are licensed under [GPL-3.0](LICENSE).
