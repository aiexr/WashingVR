# Releasing WashingVR

Build from a clean checkout of the commit you plan to tag. Run the [automated tests](Testing.md) and record the headset, runtime and results of [device testing](Testing.md#on-a-headset).

## Players

### Quest

1. In [WashingVR.csproj](../Quest/WashingVR.csproj), increase `ApplicationVersion` and set `ApplicationDisplayVersion` to the release version. Keep `dev.washingvr.rhythm` as the package ID.
2. Follow the [macOS setup](Playing.md#meta-quest). Set `QUEST_KEYSTORE` to the absolute path of the release keystore outside the checkout and `QUEST_KEY_ALIAS` to the signing alias. Use the original key for updates. Keep a secure backup.
3. With Android Build Tools on your path, build and inspect the APK. Enter passwords at the prompts.

   ```sh
   ./Quest/build-apk.sh
   apksigner verify --verbose --print-certs Builds/WashingVR.apk
   shasum -a 256 Builds/WashingVR.apk
   ```

4. Compare the signer fingerprint with the release key. Without signing variables, the script produces a local debug-signed APK. Keep that build out of Releases.
5. Check the merged manifest for the package ID, version, permissions and optional hand tracking. The build runs [quest_package.py](../Tools/quest_package.py) to compare native libraries, songs, fonts and notices in the APK with the staged files.
6. Test both a clean install on a fresh device and an update over the previous release. Check that songs, scores and settings survive the update.

### Windows PC VR

Build the [Windows x64 Mono player](Playing.md#windows-pc-vr) with **Development Build** and script debugging off. Review the resolved Unity packages and [notices](../THIRD_PARTY_NOTICES.md). Check `WashingVR_Data/StreamingAssets` for the runtime report and `WashingVR-Licenses.txt`.

Zip the complete player folder without debug symbols or Unity backup folders. If signed, verify with `signtool verify /pa /v WashingVR.exe`. Otherwise mark the download unsigned. Test the extracted ZIP on a clean Windows PC with OpenXR.

## GitHub Releases

Create a draft for the tested commit. Attach `WashingVR.apk` and any tested Windows ZIP. List the checksums, tested hardware, known issues and [update instructions](../README.md#update-on-quest). Download each attachment and compare its hash with the tested build before publishing.

## Before making the repository public

Review branches, history, release files, CI logs and artifacts for secrets, personal data, private recordings and unlicensed files. Check the source ZIP and confirm the [asset credits](../ASSET_PROVENANCE.md), distribution rights, project name and [rights contact](../CONTRIBUTING.md#rights-concerns). Publishing a release and changing repository visibility are separate decisions.
