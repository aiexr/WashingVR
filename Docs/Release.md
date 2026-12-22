# Release checklist

## Source

- Start from a clean checkout. Review all commits, including author and committer addresses, old vendor files, tags and any attached releases, logs or artifacts before changing repository visibility. Keep personal contact details, keys, Unity activations, imported music and generated outputs out of public history.
- Follow the [contribution and rights review](../CONTRIBUTING.md). Check project name conflicts in the intended markets. Confirm permissions for the [demo and art](../ASSET_PROVENANCE.md), and record the public contact for rights reports.
- Run the [portable and Unity checks](Testing.md). Check the source archive in a fresh directory. Update the README with actual player captures and tested hardware only after verification.

## Players

1. For the desktop build, import with the pinned editor. Review `Packages/packages-lock.json` and commit the verified lock. Compare package sources and versions with the [notices](../THIRD_PARTY_NOTICES.md). Review nested licenses, both bundled fonts, Android dependencies and native plug-ins. Update notices and obtain any required terms before distribution. Keep Unity Editor, SDKs, signing material and test tools out of the build.
2. Follow [Build and play](Playing.md) with **Development Build** and script debugging off. Use clean output directories. A Unity version or backend change requires the matching player report from Unity's release page.
3. **Quest** — Set `QUEST_KEYSTORE` to an absolute path outside this checkout and `QUEST_KEY_ALIAS` to your release key alias. Run `./Quest/build-apk.sh` and enter the passwords at the signer prompts. Back up the key securely, keep the same signing identity for updates and increment `ApplicationVersion` in `Quest/WashingVR.csproj`. Use [apksigner](https://developer.android.com/tools/apksigner) with `verify --verbose --print-certs Builds/WashingVR.apk`. Check the certificate fingerprint against the intended publisher, review its public subject fields, and inspect the final manifest for `dev.washingvr.rhythm`, Quest support, permissions and debug flags. Check fresh install and update on the headset.
4. **Windows** — Use the x64 Mono player. Decide whether to sign the distributed executable with Authenticode. If signed, timestamp it and run [SignTool](https://learn.microsoft.com/windows/win32/seccrypto/using-signtool-to-verify-a-file-signature) with `verify /pa /v Builds\Windows\WashingVR.exe` on Windows. If unsigned, disclose that on the download page. Test the extracted folder with an OpenXR headset on a clean PC.
5. Check the native notices in the APK's `assets/licenses/` and the packaged `WashingVR-Licenses.txt` and Unity report in Windows' `WashingVR_Data/StreamingAssets/`. Inspect actual files for unintended content, symbols, paths, signing credentials and personal information. Test controller placement, lighting on/off and persistence, audio, scoring and retries on both targets. Record results and the hashes of the signed files.

## itch.io

[Install Butler](https://itch.io/docs/butler/installing.html) and run `butler login`. From the project root, use the same checkout and package lock used for the build. Put Android SDK Build Tools on PATH for APK signature verification.

| File or folder | Preview | Channel on aiexr/washingvr |
| --- | --- | --- |
| `Builds/WashingVR.apk` | `python3 Tools/itch.py quest` | `android-quest` |
| `Builds/Windows/` | `python3 Tools/itch.py windows` | `windows-pcvr` |

The preview checks the player layout, embedded notices and package inventory. The Windows upload includes the whole folder except Unity backup and Burst debug folders and PDB files. Review every change and the project's visibility. A push can immediately reach everyone with download access.

Only for an approved release, append `--upload` to the preview command. Verify with `butler status aiexr/washingvr`, download the processed files from itch.io and repeat the checks against those downloads before advertising them.
