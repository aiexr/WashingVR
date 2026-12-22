"""Exercise the desktop importer with original audio and temporary level packs."""
from pathlib import Path
import shutil
import subprocess
import tempfile
import unittest
import zipfile

ROOT = Path(__file__).resolve().parents[1]


@unittest.skipUnless(shutil.which("dotnet") and shutil.which("ffmpeg"), "Requires .NET and FFmpeg")
class AstroImport(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        subprocess.run(["dotnet", "build", "Tools/Import", "--nologo"], cwd=ROOT, check=True)

    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name)
        self.output = self.root / "Import"

    def convert(self, source, ok=True):
        result = subprocess.run(["dotnet", "run", "--no-build", "--project", "Tools/Import", "--",
                                 source, self.output], cwd=ROOT, capture_output=True, text=True)
        self.assertEqual(result.returncode, 0 if ok else 1, result.stdout + result.stderr)
        return result

    def test_library_and_archives(self):
        for ext, suffix in [("wav", ""), ("ogg", ".adx"), ("mp3", ".zip")]:
            with self.subTest(ext=ext):
                folder = self.root / ext / "Pack" / "Level"
                folder.mkdir(parents=True)
                subprocess.run(["ffmpeg", "-loglevel", "error", "-i",
                                ROOT / "Assets/WashingVR/Resources/WashingVR/Pulse.wav",
                                "-t", "5", folder / ("track." + ext)], check=True)
                (folder / "maidata.txt").write_text(
                    f"&title=Track {ext}\n&first=0.25\n&inote_2=(120){{4}}1,Ch[4:1],3-6[4:1],E\n"
                    "&inote_3=(120){4}1p5[4:1],E\n&inote_4=(120){4}B4,7b,E", encoding="utf-8")
                source = self.root / ext
                if suffix:
                    source = self.root / (ext + suffix)
                    with zipfile.ZipFile(source, "w", zipfile.ZIP_DEFLATED) as archive:
                        for f in folder.iterdir():
                            archive.write(f, "Pack/Level/" + f.name)
                result = self.convert(source)
                self.assertIn("2 added, 1 skipped", result.stdout)
                target = self.output / f"Track {ext} [2]"
                self.assertIn("&first=0.25", (target / "chart.txt").read_text())
                self.assertTrue((target / "audio.wav").is_file())
                self.assertFalse((self.output / f"Track {ext} [3]").exists())
                self.convert(source, False)

    def test_archive_paths_and_size(self):
        for path in ("../outside", "/absolute", "A/../../outside", "folder/maidata.txt"):
            with self.subTest(path=path):
                pack = self.root / "folder.adx"
                with zipfile.ZipFile(pack, "w", zipfile.ZIP_DEFLATED) as archive:
                    archive.writestr(path, "a" * 1048577)
                self.convert(pack, False)
                self.assertFalse(self.output.exists())
                self.assertFalse((self.root / "outside").exists())

    def test_osu_and_osz(self):
        audio = ROOT / "Assets/WashingVR/Resources/WashingVR/Pulse.wav"
        header = "osu file format v14\n[General]\nAudioFilename: Pulse.wav\n"
        mapfile = self.root / "demo.osu"
        standard = (header + "Mode: 0\n[Metadata]\nTitle: Demo\nVersion: Normal\n"
                    "[TimingPoints]\n0,500,4,0,0,90,1,0\n[HitObjects]\n200,190,1500,1,0\n"
                    "256,192,2000,2,0,B|320:48|448:192,2,245")
        mapfile.write_text(standard, encoding="utf-8")
        shutil.copy(audio, self.root)
        self.assertIn("(2 notes)", self.convert(mapfile).stdout)
        self.assertTrue((self.output / "Demo [Normal]/audio.wav").is_file())
        pack = self.root / "demo.osz"
        with zipfile.ZipFile(pack, "w") as archive:
            archive.writestr("set/keys.osu", header + "Mode: 3\n[Difficulty]\nCircleSize:4\n[Metadata]\n"
                             "Title: Demo\nTitleUnicode: 青い空\nVersion: Keys\n[HitObjects]\n80,192,1000,128,0,1800:0:0:0:0:")
            archive.writestr("set/bad.osu", standard.replace("Pulse.wav", "../Pulse.wav"))
            archive.write(audio, "set/Pulse.wav")
        self.assertIn("1 added, 1 skipped", self.convert(pack).stdout)
        self.assertTrue((self.output / "青い空 [Keys]/chart.txt").is_file())
