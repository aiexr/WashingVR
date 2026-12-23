"""Exercise the release checks without an itch.io session or signing key."""
from contextlib import ExitStack, redirect_stdout
import io
import json
from pathlib import Path
from tempfile import TemporaryDirectory
from types import SimpleNamespace
import unittest
from unittest.mock import patch
from zipfile import ZipFile

import itch
import quest_package


class ReleaseTests(unittest.TestCase):
    def setUp(self):
        temp = TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name)
        self.builds = self.root / 'Builds'
        self.windows = self.builds / 'Windows'
        self.assets = self.windows / 'WashingVR_Data/StreamingAssets'
        self.assets.mkdir(parents=True)
        stack = ExitStack()
        self.addCleanup(stack.close)
        stack.enter_context(patch.object(itch, 'ROOT', self.root))
        stack.enter_context(patch.object(itch, 'BUILDS', self.builds))
        stack.enter_context(patch('shutil.which', return_value='mock-tool'))
        stack.enter_context(redirect_stdout(io.StringIO()))
        self.butler = stack.enter_context(patch('subprocess.call', return_value=17))
        self.signer = stack.enter_context(patch('subprocess.run'))
        for name in ('WashingVR.exe', 'UnityPlayer.dll', 'WashingVR_Data/globalgamemanagers'):
            (self.windows / name).write_bytes(b'fixture')
        for name in ('Assets/ThirdParty/SimaiSharp', 'Licenses', 'Packages', 'ProjectSettings', 'Library'):
            (self.root / name).mkdir(parents=True)
        (self.root / 'ProjectSettings/ProjectVersion.txt').write_text('m_EditorVersion: 1')
        packages = self.root / 'Packages'
        (packages / 'manifest.json').write_text(json.dumps({'dependencies': {'direct': '1'}}))
        (packages / 'packages-lock.json').write_text(json.dumps({
            'dependencies': {'direct': {'version': '1'}, 'child': {'version': '2'}}
        }))
        sources = ['LICENSE', 'Assets/ThirdParty/SimaiSharp/LICENSE.md',
                   'Licenses/LilitaOne-OFL.txt', 'Licenses/VarelaRound-OFL.txt', 'Licenses/NotoSansJP-OFL.txt',
                   'Licenses/unity-companion-license.txt',
                   'Licenses/unity-package-distribution-license.txt', 'Licenses/unity-packages.txt']
        for name in sources:
            (self.root / name).write_text(name)
        self.text = '\n'.join(sources + ['direct@1', 'child@2', 'package license', 'WashingVR release build'])
        (self.root / 'Library' / itch.NOTICES).write_text(self.text)
        (self.assets / itch.NOTICES).write_text(self.text)
        for platform in ('Windows-Mono', 'Android-IL2CPP'):
            name = f'Player-{platform}-1.pdf'
            (self.root / 'Licenses' / name).write_text(platform)
        (self.assets / 'Player-Windows-Mono-1.pdf').write_text('Windows-Mono')
        with ZipFile(self.builds / 'WashingVR.apk', 'w') as apk:
            for name in quest_package.RUNTIME:
                apk.writestr(name, 'n_onCreate:(Landroid/os/Bundle;)V:GetOnCreate_Landroid_os_Bundle_Handler'
                             if name == 'classes.dex' else 'fixture')
            for name in quest_package.ASSETS:
                source = self.root / 'Quest/build/assets' / name
                source.parent.mkdir(parents=True, exist_ok=True)
                source.write_text(name)
                apk.write(source, 'assets/' + name)
            lib = self.root / 'Quest/build/lib/arm64-v8a'
            lib.mkdir(parents=True)
            for name in ('libwashing.so', 'libopenxr_loader.so'):
                (lib / name).write_text('fixture')

    def test_missing_activity_registration_blocks_upload(self):
        with ZipFile(self.builds / 'WashingVR.apk', 'w') as apk:
            for name in quest_package.RUNTIME:
                apk.writestr(name, 'fixture')
        with self.assertRaisesRegex(ValueError, 'activity startup registration'):
            itch.run(SimpleNamespace(platform='quest', upload=True))
        self.butler.assert_not_called()

    def test_stale_native_notice_blocks_upload(self):
        (self.root / 'Quest/build/assets/licenses/Components.txt').write_text('changed')
        with self.assertRaisesRegex(ValueError, 'stale Quest asset'):
            itch.run(SimpleNamespace(platform='quest', upload=True))
        self.butler.assert_not_called()

    def test_preview_is_read_only_and_returns_butler_status(self):
        for platform, channel in [('quest', 'android-quest'), ('windows', 'windows-pcvr')]:
            self.assertEqual(17, itch.run(SimpleNamespace(platform=platform, upload=False)))
            command = self.butler.call_args.args[0]
            self.assertEqual(command[1], 'push-preview')
            self.assertEqual(command[-1], 'aiexr/washingvr:' + channel)
        self.signer.assert_not_called()

    def test_missing_or_modified_notices_block_push(self):
        for remove in ('SimaiSharp', 'LilitaOne', 'VarelaRound', 'NotoSansJP', 'child@2', 'package license', 'release build'):
            (self.assets / itch.NOTICES).write_text(self.text.replace(remove, ''))
            with self.assertRaises(ValueError):
                itch.run(SimpleNamespace(platform='windows', upload=True))
        (self.assets / itch.NOTICES).write_text(self.text)
        (self.assets / 'Player-Windows-Mono-1.pdf').write_text('Android-IL2CPP')
        with self.assertRaises(ValueError):
            itch.run(SimpleNamespace(platform='windows', upload=True))
        self.butler.assert_not_called()

    def test_private_files_block_both_targets(self):
        (self.windows / 'release.jks.bak').touch()
        with ZipFile(self.builds / 'WashingVR.apk', 'a') as apk:
            apk.writestr('assets/.env.local', 'fixture')
        for platform in ('quest', 'windows'):
            with self.assertRaisesRegex(ValueError, 'private files'):
                itch.run(SimpleNamespace(platform=platform, upload=True))
        self.butler.assert_not_called()

    def test_apk_signing(self):
        args = SimpleNamespace(platform='quest', upload=True)
        for status, name in [(1, 'Release'), (0, 'Android Debug'), (0, 'Release')]:
            self.signer.return_value = SimpleNamespace(
                returncode=status, stdout=f'CN={name}\nSigner #1 certificate SHA-256 digest: 00')
            if status or name == 'Android Debug':
                with self.assertRaises(ValueError):
                    itch.run(args)
                self.butler.assert_not_called()
            else:
                itch.run(args)
                self.assertEqual(self.butler.call_args.args[0][1:3], ['push', '--if-changed'])
