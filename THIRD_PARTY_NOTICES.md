# Third-party notices

The [MIT license](LICENSE) covers original WashingVR code and documentation. [Asset provenance](ASSET_PROVENANCE.md) describes the demo and artwork. External components retain their own terms.

## SimaiSharp

Copyright (c) 2025 Reflektone Games. [MIT license](Assets/ThirdParty/SimaiSharp/LICENSE.md). The parser is vendored from [revision 5ef06f91ffdcc77d494baba46d2df4c8d67ca1d6](https://github.com/reflektone-games/SimaiSharp/tree/5ef06f91ffdcc77d494baba46d2df4c8d67ca1d6/SimaiSharp/src). The 30 retained C# files are unchanged. The unused file loader and encoding helpers (`SimaiFile.cs` and `Internal/Extensions.cs`) are omitted. The project supplies Unity metadata and an assembly definition. A [Resources copy](Assets/ThirdParty/SimaiSharp/Resources/Notices/SimaiSharp.txt) preserves the original notice.

## Fonts

The original font files are bundled under the SIL Open Font License 1.1. Their full notices are included in the player.

- [Lilita One](https://github.com/google/fonts/tree/ba5b6e57f9ba58c967fbe54dafb5eaa12fcc77c9/ofl/lilitaone), copyright 2011 Juan Montoreano. [License and reserved name](Licenses/LilitaOne-OFL.txt).
- [Varela Round](https://github.com/google/fonts/tree/ba5b6e57f9ba58c967fbe54dafb5eaa12fcc77c9/ofl/varelaround), copyright 2023 The Varela Round Project Authors. [License and reserved names](Licenses/VarelaRound-OFL.txt).
- [Noto Sans JP](https://github.com/notofonts/noto-cjk), copyright 2014–2021 Adobe. [License and reserved name](Licenses/NotoSansJP-OFL.txt). The unmodified Regular font comes from the OpenTaiko Japanese language pack (SHA-256 `fb3df01b4182734d021d79ec5bac17903bb681e926a059c59ed81a373d612241`).

## Native Quest player

The OpenXR session, rendering helpers, font atlas builder and packaging adapt the MIT-licensed VRTaiko and USC VR ports. The optional Quest hand model adapts USC VR’s glove geometry. See the [OpenTaiko notice](Quest/licenses/OpenTaiko.txt), [USC notice](Quest/licenses/USC.txt) and [component inventory](Quest/licenses/Components.txt). The APK includes these notices, the .NET and Android Mono notices, the Khronos loader and dependency licenses, NDK notices, font licenses and SimaiSharp and WashingVR licenses in `assets/licenses/`.

## Unity desktop and legacy Android project

Install the editor separately under the [Unity Editor terms](https://unity.com/legal/editor-terms-of-service/software). The runtime and packages are not covered by WashingVR's MIT license. The [manifest](Packages/manifest.json) requests the following packages. The actual versions and license files must be checked after Unity resolves the dependency graph.

| Package | Requested version | Terms or notice source |
| --- | --- | --- |
| Input System | 1.19.0 | Unity Companion License |
| XR Core Utilities | 2.4.0 | Unity Companion License |
| XR Hands | 1.7.2 | Unity Package Distribution License, OpenXR SDK and Oculus SDK notices |
| XR Interaction Toolkit | 3.3.2 | Unity Companion License, Google AR gesture code under Apache 2.0 |
| XR Plug-in Management | 4.6.1 | Unity Companion License |
| OpenXR Plugin | 1.18.1 | Unity Companion License for source, Unity Package Distribution License otherwise, OpenXR SDK under Apache 2.0 |
| Universal Render Pipeline | 17.3.0 | Editor package |
| Unity UI | 2.0.0 | Editor package |
| Test Framework | 1.6.0 | Editor package, including its NUnit integration |
| Audio, JSON serialization, XR modules | 1.0.0 | Editor modules |

The [package notices](Licenses/unity-packages.txt) include the six registry packages above, Mathematics 1.2.6 (including the MIT noise routines) and XR Legacy Input Helpers 2.1.11 (including Google arm models). These last two versions are declared dependencies and may be superseded during resolution. See the [Unity Companion License](Licenses/unity-companion-license.txt) and [Unity Package Distribution License](Licenses/unity-package-distribution-license.txt).

The legacy Unity project also has Android support. The standalone APK uses the native build above. The OpenXR notice identifies the Oculus OpenXR Mobile SDK, copyright © Facebook Technologies, LLC and its affiliates, and the [Meta Platforms Technologies SDK License Agreement](https://developers.meta.com/vr/licenses/oculussdk/). Check applicable distribution and end-user requirements for the actual SDK in the APK before sharing it.

The following unmodified reports come from [Unity 6000.3.31f1, Third Party Notices](https://unity.com/releases/editor/whats-new/6000.3.31f1). They cover the player runtime for each backend.

- [Android IL2CPP](Licenses/Player-Android-IL2CPP-6000.3.31f1.pdf)
- [Windows Mono](Licenses/Player-Windows-Mono-6000.3.31f1.pdf)

[PlayerNotices](Assets/WashingVR/Editor/PlayerNotices.cs) stages the matching report and a readable `WashingVR-Licenses.txt` in StreamingAssets. This includes both MIT notices, both font licenses, the Unity license texts and package notices above, a resolved package inventory and recognized top-level license files. Review nested notices, fonts, native libraries and platform additions separately. See the [release checklist](Docs/Release.md).

## Portable checks

The .NET test host restores [NUnit](https://www.nuget.org/packages/NUnit/4.3.2) and [NUnitLite](https://www.nuget.org/packages/NUnitLite/4.3.2) 4.3.2. Their [MIT license and upstream notices](Tools/Checks/NUnit-notices.txt) accompany the check output. The test host and its NuGet dependencies stay outside the game.

## Desktop importer

The importer uses the same SimaiSharp source and copies its MIT notice alongside the executable. Audio conversion calls a separately installed [FFmpeg](https://ffmpeg.org/). No FFmpeg binaries, converter code from other projects, beatmaps or audio from external games are bundled.
