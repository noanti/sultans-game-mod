import hashlib
import struct
import sys
import tempfile
import unittest
import zipfile
from pathlib import Path
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import package


def managed_pe(machine=0x8664):
    data = bytearray(512)
    data[:2] = b"MZ"
    struct.pack_into("<I", data, 0x3c, 64)
    data[64:68] = b"PE\0\0"
    struct.pack_into("<H", data, 68, machine)
    struct.pack_into("<H", data, 88, 0x20b)
    struct.pack_into("<I", data, 88 + 112 + 14 * 8, 4096)
    return bytes(data)


class PackagingTests(unittest.TestCase):
    def setUp(self):
        self.temporary = tempfile.TemporaryDirectory()
        self.addCleanup(self.temporary.cleanup)
        self.root = Path(self.temporary.name)
        self.binary = self.root / "SultanEquipment.dll"
        self.binary.write_bytes(managed_pe())
        self.loader = self.root / "loader.zip"
        self.runtime = {name: b"official fixture" for name in package.REQUIRED_LOADER_FILES}
        self.runtime["dotnet/coreclr.dll"] = b"runtime fixture"
        self.make_loader(self.runtime)

    def make_loader(self, files):
        package.write_zip(self.loader, files)
        self.checksum = hashlib.sha256(self.loader.read_bytes()).hexdigest()

    def build(self, output="dist"):
        with patch.object(package, "LOADER_SHA256", self.checksum):
            return package.package(self.binary, self.loader, self.root / output)

    def test_both_packages_extract_into_game_root(self):
        paths = self.build()
        expected = {package.PLUGIN_PATH + name for name in
                    ("SultanEquipment.dll", "README.md", "THIRD-PARTY.md")}
        for path in paths:
            with zipfile.ZipFile(path) as bundle:
                self.assertIsNone(bundle.testzip())
                if "PluginOnly" in path.name:
                    self.assertEqual(set(bundle.namelist()), expected)
                else:
                    notices = {package.LICENSE_PATH + path.name
                               for path in (package.ROOT / "licenses").glob("*.txt")}
                    self.assertTrue(notices)
                    self.assertEqual(set(bundle.namelist()),
                                     expected | self.runtime.keys() | notices)
                game = self.root / path.stem
                game.mkdir()
                original = game / "Sultan's Game.exe"
                original.write_bytes(b"game must stay unchanged")
                config = game / "BepInEx/config/BepInEx.cfg"
                config.parent.mkdir(parents=True)
                config.write_bytes(b"existing user configuration")
                bundle.extractall(game)
                self.assertEqual((game / package.PLUGIN_PATH / "SultanEquipment.dll").read_bytes(),
                                 self.binary.read_bytes())
                self.assertEqual(original.read_bytes(), b"game must stay unchanged")
                self.assertEqual(config.read_bytes(), b"existing user configuration")

    def test_reproducible_packages(self):
        first = self.build("first")
        second = self.build("second")
        self.assertEqual([path.read_bytes() for path in first],
                         [path.read_bytes() for path in second])

    def test_reject_mac_or_wrong_architecture_dll(self):
        for data in (b"not a PE", managed_pe(0xaa64), managed_pe(0x14c)):
            with self.subTest(signature=data[:8]):
                self.binary.write_bytes(data)
                with self.assertRaises(ValueError):
                    self.build()
        self.assertFalse((self.root / "dist").exists())

    def test_reject_unmanaged_dll(self):
        data = bytearray(managed_pe())
        struct.pack_into("<I", data, 88 + 112 + 14 * 8, 0)
        self.binary.write_bytes(data)
        with self.assertRaises(ValueError):
            self.build()

    def test_reject_unverified_loader_before_writing_packages(self):
        with patch.object(package, "LOADER_SHA256", "0" * 64):
            with self.assertRaisesRegex(ValueError, "checksum"):
                package.package(self.binary, self.loader, self.root / "dist")
        self.assertFalse((self.root / "dist").exists())

    def test_reject_incomplete_runtime(self):
        for missing in package.REQUIRED_LOADER_FILES | {"dotnet/coreclr.dll"}:
            with self.subTest(missing=missing):
                self.make_loader({key: value for key, value in self.runtime.items() if key != missing})
                with self.assertRaisesRegex(ValueError, "missing"):
                    self.build()

    def test_reject_launchers_and_game_generated_files(self):
        for name in ("start.exe", "install.bat", "launch.sh", "setup.ps1",
                     "BepInEx/interop/Assembly-CSharp.dll", "BepInEx/plugins/Other.dll"):
            with self.subTest(name=name):
                self.make_loader({**self.runtime, name: b"forbidden"})
                with self.assertRaises(ValueError):
                    self.build()

    def test_reject_unsafe_archive_paths(self):
        for name in ("../outside", "/outside", "C:/outside", "BepInEx\\outside",
                     "WINHTTP.DLL"):
            with self.subTest(name=name):
                self.make_loader({**self.runtime, name: b"forbidden"})
                with self.assertRaisesRegex(ValueError, "path"):
                    self.build()

    def test_reject_corrupt_zip_even_with_matching_hash(self):
        with zipfile.ZipFile(self.loader, "w", zipfile.ZIP_STORED) as bundle:
            for name, content in self.runtime.items():
                bundle.writestr(name, content)
        with zipfile.ZipFile(self.loader) as bundle:
            entry = bundle.infolist()[0]
        data = bytearray(self.loader.read_bytes())
        content = entry.header_offset + 30 + len(entry.filename.encode()) + len(entry.extra)
        data[content] ^= 1
        self.loader.write_bytes(data)
        self.checksum = hashlib.sha256(data).hexdigest()
        with self.assertRaises((ValueError, zipfile.BadZipFile)):
            self.build()


if __name__ == "__main__":
    unittest.main()
