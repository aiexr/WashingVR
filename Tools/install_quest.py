"""Install WashingVR on one authorized Quest, preserving scores and imported songs."""
import argparse
import os
from pathlib import Path
import re
import shutil
import subprocess


APK = Path(__file__).resolve().parents[1] / 'Builds' / 'WashingVR.apk'
PACKAGE = 'dev.washingvr.rhythm'


def query(*args):
    return subprocess.check_output(args, text=True).strip()


def aapt():
    tool = shutil.which('aapt')
    if tool:
        return tool
    home = os.getenv('ANDROID_HOME') or os.getenv('ANDROID_SDK_ROOT') or Path.home() / 'Library/Android/sdk'
    name = 'aapt.exe' if os.name == 'nt' else 'aapt'
    tools = Path(home) / 'build-tools'
    for candidate in sorted(tools.glob('*/' + name), reverse=True):
        if candidate.is_file():
            return str(candidate)
    raise ValueError('Add aapt from Android SDK Build Tools to PATH.')


def headset():
    devices = [line.split()[0] for line in query('adb', 'devices').splitlines()
               if line.endswith('\tdevice')]
    if len(devices) != 1:
        raise ValueError('Connect and authorize exactly one Quest via USB.')
    adb = ['adb', '-s', devices[0]]
    model = query(*adb, 'shell', 'getprop', 'ro.product.model')
    if 'Quest' not in model:
        raise ValueError('The connected device is not a Quest.')
    return adb


def install(apk):
    info = query(aapt(), 'dump', 'badging', str(apk))
    package = re.search(r"^package: name='([^']+)'", info, re.MULTILINE)
    if not package or package[1] != PACKAGE:
        raise ValueError(f'Expected an APK for {PACKAGE}.')
    adb = headset()
    # Android enforces signing continuity and version checks. Never retry by
    # uninstalling or clearing data. PlayerPrefs and Import belong to this package.
    subprocess.run([*adb, 'install', '-r', str(apk)], check=True)
    if not query(*adb, 'shell', 'pm', 'path', PACKAGE).startswith('package:'):
        raise ValueError('Could not confirm the package on the headset.')


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('apk', type=Path, nargs='?', default=APK)
    args = parser.parse_args()
    if not args.apk.is_file():
        parser.error(f'No APK at {args.apk}')
    try:
        install(args.apk)
    except (OSError, ValueError, subprocess.CalledProcessError) as error:
        parser.error(f'{error}\nKeep the existing app installed and check the signing key and version code.')
