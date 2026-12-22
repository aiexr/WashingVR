import subprocess
import unittest
from unittest.mock import patch

import install_quest


class QuestInstallTests(unittest.TestCase):
    def setUp(self):
        aapt = patch.object(install_quest, 'aapt', return_value='aapt')
        aapt.start()
        self.addCleanup(aapt.stop)
        query = patch.object(install_quest, 'query')
        self.query = query.start()
        self.addCleanup(query.stop)
        run = patch('subprocess.run')
        self.run = run.start()
        self.addCleanup(run.stop)
        self.package = "package: name='dev.washingvr.rhythm' versionCode='1'"
        self.query.side_effect = [self.package, 'usb1\tdevice', 'Quest 3', 'package:/data/app/base.apk']

    def test_update_in_place(self):
        install_quest.install('game.apk')
        self.run.assert_called_once_with(['adb', '-s', 'usb1', 'install', '-r', 'game.apk'], check=True)

    def test_rejected_update_stops_without_uninstall(self):
        self.run.side_effect = subprocess.CalledProcessError(1, 'adb')
        with self.assertRaises(subprocess.CalledProcessError):
            install_quest.install('game.apk')
        self.run.assert_called_once_with(['adb', '-s', 'usb1', 'install', '-r', 'game.apk'], check=True)
        self.assertEqual(self.query.call_count, 3)

    def test_wrong_package_or_device_stops_before_install(self):
        for responses in [["package: name='dev.washingvr.other'"], [self.package, 'usb1\tunauthorized'],
                          [self.package, 'usb1\tdevice\nusb2\tdevice'], [self.package, 'usb1\tdevice', 'Phone']]:
            with self.subTest(responses=responses), self.assertRaises(ValueError):
                self.query.side_effect = responses
                install_quest.install('game.apk')
        self.run.assert_not_called()
