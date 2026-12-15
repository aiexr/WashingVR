# Third-party notices

The root MIT license applies to eligible original WashingVR source. External components retain their own terms. Distribution requires checking the actual resolved package set and carrying forward the notices that apply to the build.

## SimaiSharp

Copyright (c) 2025 Reflektone Games. [Source revision 5ef06f91ffdcc77d494baba46d2df4c8d67ca1d6](https://github.com/reflektone-games/SimaiSharp/tree/5ef06f91ffdcc77d494baba46d2df4c8d67ca1d6/SimaiSharp/src). The unmodified C# source subtree and [complete MIT notice](Assets/ThirdParty/SimaiSharp/LICENSE.md) are under `Assets/ThirdParty/SimaiSharp`. The project supplies Unity metadata and an assembly definition. The same notice is included as a Resources text asset for player packaging. The upstream project targets .NET Standard 2.1, uses C# 9 and declares no package dependencies.

## Unity environment

The [Unity Editor](https://unity.com/releases/editor/whats-new/6000.3.11f1) and Unity packages remain subject to their own license files and applicable [Unity terms](https://unity.com/legal). Package Manager supplies these components separately. The manifest specifies the following direct dependencies.

| Component | Version | Terms or review source |
| --- | --- | --- |
| Input System | 1.19.0 | Unity Companion License |
| XR Core Utilities | 2.4.0 | Unity Companion License |
| XR Interaction Toolkit | 3.3.2 | Unity Companion License |
| XR Plug-in Management | 4.6.1 | Unity Companion License |
| OpenXR Plugin | 1.18.1 | Unity Companion License for package source, Unity Package Distribution License otherwise |
| Universal Render Pipeline | 17.3.0 | Editor-supplied core package |
| Unity UI | 2.0.0 | Editor-supplied core package |
| Test Framework | 1.6.0 | Editor-supplied core package, including its NUnit integration |
| Audio, JSON serialization and XR modules | 1.0.0 | Editor-supplied modules |

The [Unity Companion License](https://unity.com/legal/licenses/unity-companion-license) applies to Unity-dependent use. The OpenXR package also identifies the [Unity Package Distribution License](https://unity3d.com/legal/licenses/Unity_Package_Distribution_License). Registry archives were checked for the direct input and XR packages, plus the declared Mathematics 1.2.6 and XR Legacy Input Helpers 2.1.11 dependency versions. Both of those support packages specify the Companion License. Core package and transitive versions must still be confirmed against the editor-generated lock and the installed package notices before distribution. Include required platform, loader, font and runtime notices in any release.

## Portable checks

The .NET 10 test host restores [NUnit](https://www.nuget.org/packages/NUnit/4.3.2) and [NUnitLite](https://www.nuget.org/packages/NUnitLite/4.3.2) 4.3.2 under MIT. Copyright (c) Charlie Poole, Rob Prouse and contributors. See the packages for the complete license. Their versions and content hashes are in `Tools/Checks/packages.lock.json`. These tools stay outside the player.
