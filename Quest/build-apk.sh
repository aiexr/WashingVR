#!/usr/bin/env bash
# Build only. Deploy separately with Tools/install_quest.py.
set -euo pipefail
cd "$(dirname "$0")"
sdk=${ANDROID_HOME:-${ANDROID_SDK_ROOT:-$HOME/Library/Android/sdk}}
ndk=${ANDROID_NDK_HOME:-$sdk/ndk/28.2.13676358}
tools="$sdk/build-tools/35.0.0"
export PATH="$sdk/cmake/3.22.1/bin:$PATH"
export JAVA_HOME=${JAVA_HOME:-$(/usr/libexec/java_home)}
version=1.1.49
aar="build/openxr-$version.aar"
mkdir -p build/{xr,lib/arm64-v8a,assets/licenses}
if [[ ! -f "$aar" ]]; then
    curl -fLsS "https://repo.maven.apache.org/maven2/org/khronos/openxr/openxr_loader_for_android/$version/openxr_loader_for_android-$version.aar" -o "$aar.tmp"
    mv "$aar.tmp" "$aar"
fi
echo "9a731db8a21bfc5c4be47c8862a508a2e4db3d7167062dc65683cedf7563f0cd  $aar" | shasum -a 256 -c -
unzip -qo "$aar" 'jni/arm64-v8a/*' 'prefab/modules/headers/*' 'META-INF/LICENSE' -d build/xr
cmp licenses/Apache-2.0.txt build/xr/META-INF/LICENSE
python3 prepare.py
cmake -S . -B build/android -G Ninja -DCMAKE_BUILD_TYPE=Release \
    -DCMAKE_TOOLCHAIN_FILE="$ndk/build/cmake/android.toolchain.cmake" \
    -DANDROID_ABI=arm64-v8a -DANDROID_PLATFORM=android-32 -DANDROID_STL=c++_static \
    -DXR_DIR="$PWD/build/xr"
cmake --build build/android
cp build/xr/jni/arm64-v8a/libopenxr_loader.so build/lib/arm64-v8a/
"$ndk"/toolchains/llvm/prebuilt/*/bin/llvm-strip --strip-unneeded \
    -o build/lib/arm64-v8a/libwashing.so build/android/libwashing.so
fonts=../Assets/WashingVR/Resources/WashingVR
java -Djava.awt.headless=true FontAtlas.java build/assets/display.bin "$fonts/LilitaOne-Regular.ttf"
java -Djava.awt.headless=true FontAtlas.java build/assets/labels.bin "$fonts/VarelaRound-Regular.ttf"
if [[ ! -s build/assets/titles.bin || FontAtlas.java -nt build/assets/titles.bin || "$fonts/NotoSansJP-Regular.ttf" -nt build/assets/titles.bin ]]; then
    java -Djava.awt.headless=true FontAtlas.java build/titles.tmp "$fonts/NotoSansJP-Regular.ttf" titles
    mv build/titles.tmp build/assets/titles.bin
fi
cp licenses/*.txt ../Licenses/*OFL.txt "$ndk"/{NOTICE,NOTICE.toolchain} build/assets/licenses/
cp ../Assets/ThirdParty/SimaiSharp/LICENSE.md build/assets/licenses/SimaiSharp.txt
cp ../LICENSE build/assets/licenses/WashingVR.txt
dotnet build WashingVR.csproj -c Release -p:AndroidSdkDirectory="$sdk" -p:JavaSdkDirectory="$JAVA_HOME"

base=bin/Release/net10.0-android/android-arm64/dev.washingvr.rhythm
apk="$base-Signed.apk"
if [[ -n ${QUEST_KEYSTORE:-} || -n ${QUEST_KEY_ALIAS:-} ]]; then
    : "${QUEST_KEYSTORE:?Missing release keystore}" "${QUEST_KEY_ALIAS:?Missing release alias}"
    [[ "$QUEST_KEYSTORE" = /* && -f "$QUEST_KEYSTORE" ]] || { echo "Use an absolute keystore path"; exit 1; }
    apk=build/release.apk
    "$tools/zipalign" -f -P 16 4 "$base.apk" build/aligned.apk
    "$tools/apksigner" sign --ks "$QUEST_KEYSTORE" --ks-key-alias "$QUEST_KEY_ALIAS" --out "$apk" build/aligned.apk
fi
"$tools/apksigner" verify --verbose --print-certs "$apk" > build/certificate
if [[ -n ${QUEST_KEYSTORE:-} ]] && grep -qi 'Android Debug' build/certificate; then
    echo 'Use a release certificate for distribution.'
    exit 1
fi
"$tools/zipalign" -c 4 "$apk"
"$tools/aapt2" dump badging "$apk" > build/badging
grep -q "^package: name='dev.washingvr.rhythm'" build/badging
grep -q "^launchable-activity: .*label='WashingVR'" build/badging
grep -q "android.hardware.vr.headtracking" build/badging
if grep -Eq 'application-debuggable|android.permission.(INTERNET|WRITE_EXTERNAL_STORAGE|READ_EXTERNAL_STORAGE)' build/badging; then
    echo "Unexpected Android permission or debug flag."
    exit 1
fi
python3 ../Tools/quest_package.py "$apk"
mkdir -p ../Builds
cp "$apk" ../Builds/WashingVR.apk.tmp
mv ../Builds/WashingVR.apk.tmp ../Builds/WashingVR.apk
echo "Verified standalone APK at Builds/WashingVR.apk"
