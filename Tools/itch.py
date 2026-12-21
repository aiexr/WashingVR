"""Preview or upload a WashingVR player build with itch.io's Butler CLI."""
import argparse
import json
from pathlib import Path
import shutil
import subprocess
from zipfile import BadZipFile, ZipFile


PROJECT = 'aiexr/washingvr'
ROOT = Path(__file__).resolve().parents[1]
BUILDS = ROOT / 'Builds'
NOTICES = 'WashingVR-Licenses.txt'


def check_notices(read, platform):
    version = (ROOT / 'ProjectSettings/ProjectVersion.txt').read_text().splitlines()[0].split()[-1]
    report = f'Player-{platform}-{version}.pdf'
    if read(report) != (ROOT / 'Licenses' / report).read_bytes():
        raise ValueError(f'Incorrect Unity notice report: {report}')
    packaged = read(NOTICES)
    text = packaged.decode('utf-8-sig').replace('\r\n', '\n')
    if not text.rstrip().endswith('WashingVR release build'):
        raise ValueError('Expected a non-development player with release notices.')
    for path in ('LICENSE', 'Assets/ThirdParty/SimaiSharp/LICENSE.md',
                 'Licenses/LilitaOne-OFL.txt', 'Licenses/VarelaRound-OFL.txt',
                 'Licenses/unity-companion-license.txt', 'Licenses/unity-package-distribution-license.txt',
                 'Licenses/unity-packages.txt'):
        if (ROOT / path).read_text(encoding='utf-8-sig').strip() not in text:
            raise ValueError(f'Missing or stale notice for {path}')
    lock = ROOT / 'Packages/packages-lock.json'
    if not lock.is_file():
        raise ValueError('Check this build against its Unity Packages/packages-lock.json.')
    packages = json.loads(lock.read_text(encoding='utf-8-sig'))['dependencies']
    direct = json.loads((ROOT / 'Packages/manifest.json').read_text())['dependencies']
    lines = set(text.splitlines())
    for name, version in direct.items():
        if packages.get(name, {}).get('version') != version:
            raise ValueError(f'Review the resolved version of {name} before uploading.')
    for name, package in packages.items():
        if f"{name}@{package['version']}" not in lines:
            raise ValueError(f'Missing or stale package entry for {name}')
    if packaged != (ROOT / 'Library' / NOTICES).read_bytes():
        raise ValueError('Packaged license text differs from the Unity build output.')


def check_file(path):
    name = Path(path).name.lower()
    private = ('.key', '.pem', '.p12', '.pfx', '.jks', '.keystore', '.ulf', '.alf', '.p8', '.mobileprovision')
    if name.startswith('.env') or any(ext in Path(name).suffixes for ext in private):
        raise ValueError(f'Remove private files from the build: {path}')


def check_signature(source):
    signer = shutil.which('apksigner')
    if not signer:
        raise ValueError('Add Android SDK Build Tools to PATH to verify the release APK.')
    result = subprocess.run([signer, 'verify', '--print-certs', str(source)], capture_output=True, text=True)
    if (result.returncode or 'certificate SHA-256 digest:' not in result.stdout
            or 'android debug' in result.stdout.lower()):
        raise ValueError('APK signature verification failed or uses an Android debug certificate.')


def main():
    parser = argparse.ArgumentParser(description=__doc__, allow_abbrev=False)
    parser.add_argument('platform', choices=['quest', 'windows'])
    parser.add_argument('--upload', action='store_true', help='Upload changes instead of previewing them')
    args = parser.parse_args()
    try:
        return run(args)
    except (BadZipFile, KeyError, OSError, ValueError) as error:
        parser.error(str(error))


def run(args):
    options = []
    if args.platform == 'quest':
        source = BUILDS / 'WashingVR.apk'
        channel = 'android-quest'
        if source.is_symlink() or not source.is_file():
            raise ValueError(f'Build the Quest APK at {source}')
        with ZipFile(source) as apk:
            for name in apk.namelist():
                check_file(name)
            required = {'AndroidManifest.xml', 'lib/arm64-v8a/libunity.so', 'lib/arm64-v8a/libil2cpp.so'}
            if not required <= set(apk.namelist()):
                raise ValueError(f'Expected an ARM64 IL2CPP Unity APK at {source}')
            check_notices(lambda name: apk.read('assets/' + name), 'Android-IL2CPP')
        if args.upload:
            check_signature(source)
    else:
        source = BUILDS / 'Windows'
        channel = 'windows-pcvr'
        for name in ('WashingVR.exe', 'UnityPlayer.dll', 'WashingVR_Data/globalgamemanagers'):
            if not (source / name).is_file():
                raise ValueError(f'Incomplete Windows build. Missing {source / name}')
        for path in [source, *source.rglob('*')]:
            if path.is_symlink():
                raise ValueError(f'Remove symbolic links from the build: {path}')
            check_file(path)
        assets = source / 'WashingVR_Data/StreamingAssets'
        check_notices(lambda name: (assets / name).read_bytes(), 'Windows-Mono')
        for pattern in ('*_BurstDebugInformation_DoNotShip', '*_BackUpThisFolder_ButDontShipItWithYourGame', '*.pdb'):
            options.extend(['--ignore', pattern])

    butler = shutil.which('butler') or shutil.which(str(Path.home() / '.local/bin/butler'))
    if not butler:
        raise ValueError('Install butler and run "butler login" first.')

    target = f'{PROJECT}:{channel}'
    command = ['push', '--if-changed'] if args.upload else ['push-preview', '--changes-only']
    print(f'{"Uploading" if args.upload else "Previewing"} {source} → {target}', flush=True)
    return subprocess.call([butler, *command, *options, str(source), target])


if __name__ == '__main__':
    raise SystemExit(main())
