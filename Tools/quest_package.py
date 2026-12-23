"""Check the native Quest payload before handing it to the installer or Butler."""
from pathlib import Path
import sys
from zipfile import ZipFile

LIB = 'lib/arm64-v8a/'
RUNTIME = {'AndroidManifest.xml', 'classes.dex', LIB + 'lib_WashingVR.dll.so',
           LIB + 'libmonosgen-2.0.so', LIB + 'libmonodroid.so',
           LIB + 'libwashing.so', LIB + 'libopenxr_loader.so'}
ASSETS = {'readings.tsv.gz', 'licenses/UniDic.txt', 'display.bin', 'labels.bin', 'titles.bin', 'licenses/NotoSansJP-OFL.txt', 'licenses/NOTICE', 'licenses/NOTICE.toolchain',
          'licenses/SimaiSharp.txt', 'licenses/LilitaOne-OFL.txt', 'licenses/VarelaRound-OFL.txt',
          'licenses/WashingVR.txt', 'licenses/OpenTaiko.txt', 'licenses/USC.txt',
          'licenses/Apache-2.0.txt', 'licenses/Components.txt',
          'licenses/Android-Mono-LICENSE.txt', 'licenses/Android-Mono-THIRD-PARTY-NOTICES.txt',
          'licenses/DotNet-LICENSE.txt', 'licenses/DotNet-THIRD-PARTY-NOTICES.txt',
          'licenses/JsonCpp.txt', 'licenses/jnipp.txt', 'licenses/android-jni-wrappers.txt'}
ASSETS.update(title + ext for title in ('Pulse', 'Drift', 'Redline') for ext in ('.wav', 'Chart.txt'))


def verify(apk, root):
    names = set(apk.namelist())
    if not RUNTIME <= names or any(name.endswith(('libunity.so', 'libil2cpp.so')) for name in names):
        raise ValueError('Expected a standalone ARM64 .NET and OpenXR build.')
    # The untrimmed Mono host uses dynamic JNI registration. Without this table
    # Android fails at MainActivity.onCreate before the game can log anything.
    if b'n_onCreate:(Landroid/os/Bundle;)V:GetOnCreate_' not in apk.read('classes.dex'):
        raise ValueError('Missing Android activity startup registration.')
    for name in ASSETS:
        source = root / 'Quest/build/assets' / name
        if not source.is_file() or source.stat().st_size == 0 or apk.read('assets/' + name) != source.read_bytes():
            raise ValueError(f'Missing or stale Quest asset: {name}')
    for name in ('libwashing.so', 'libopenxr_loader.so'):
        if apk.read(LIB + name) != (root / 'Quest/build/lib/arm64-v8a' / name).read_bytes():
            raise ValueError(f'Unexpected native library: {name}')


if __name__ == '__main__':
    with ZipFile(sys.argv[1]) as package:
        verify(package, Path(__file__).resolve().parents[1])
