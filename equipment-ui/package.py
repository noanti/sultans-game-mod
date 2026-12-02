"""Create Windows AllInOne and PluginOnly ZIPs that extract into the game root."""
import argparse
import hashlib
import os
import shutil
import ssl
import struct
import tempfile
import urllib.request
import zipfile
from pathlib import Path, PurePosixPath

ROOT = Path(__file__).resolve().parent
LOADER_VERSION = "6.0.0-be.792+3448ef7"
LOADER_URL = ("https://builds.bepinex.dev/projects/bepinex_be/792/"
              "BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.792%2B3448ef7.zip")
LOADER_SHA256 = "43ab6889490da347a0f35d4b740ec6c085b4aa0e7a6cec623dc484dd428b4aba"
PLUGIN_PATH = "BepInEx/plugins/SultanEquipment/"
LICENSE_PATH = "BepInEx/licenses/SultanEquipment-loader/"
REQUIRED_LOADER_FILES = {
    "winhttp.dll", "doorstop_config.ini", ".doorstop_version",
    "BepInEx/core/BepInEx.Core.dll", "BepInEx/core/BepInEx.Unity.IL2CPP.dll",
}


def require_windows_plugin(binary):
    data = binary.read_bytes()
    if len(data) < 64 or data[:2] != b"MZ":
        raise ValueError("Plugin must be a Windows x64 managed DLL.")
    offset = struct.unpack_from("<I", data, 0x3c)[0]
    if offset + 264 > len(data) or data[offset:offset + 4] != b"PE\0\0" or \
            struct.unpack_from("<H", data, offset + 4)[0] != 0x8664 or \
            struct.unpack_from("<H", data, offset + 24)[0] != 0x20b or \
            struct.unpack_from("<I", data, offset + 24 + 112 + 14 * 8)[0] == 0:
        raise ValueError("Build with WindowsBuild=true; do not package the Mac DLL.")
    return data


def loader_files(archive):
    if hashlib.sha256(archive.read_bytes()).hexdigest() != LOADER_SHA256:
        raise ValueError("Loader checksum differs from the pinned official Windows build.")
    with zipfile.ZipFile(archive) as source:
        if source.testzip() is not None:
            raise ValueError("Loader archive has a CRC error.")
        files = {}
        for entry in source.infolist():
            if entry.is_dir():
                continue
            path = PurePosixPath(entry.filename)
            if path.is_absolute() or ".." in path.parts or "\\" in entry.filename or \
                    ":" in entry.filename or not path.parts or \
                    entry.filename.lower() in {name.lower() for name in files}:
                raise ValueError("Invalid loader archive path.")
            if path.suffix.lower() in {".sh", ".bat", ".cmd", ".ps1"} or \
                    (path.suffix.lower() == ".exe" and path.parts[0] != "dotnet"):
                raise ValueError("Player packages must not contain launchers or install scripts.")
            if path.parts[:2] in {("BepInEx", "interop"), ("BepInEx", "plugins")}:
                raise ValueError("Loader archive must not contain game interop or other plugins.")
            files[entry.filename] = source.read(entry)
    if not REQUIRED_LOADER_FILES <= files.keys() or not any(
            name.startswith("dotnet/") and name.endswith("coreclr.dll") for name in files):
        raise ValueError("Loader archive is missing the injector, preloader or .NET runtime.")
    return files


def download_loader(cache):
    cache.mkdir(parents=True, exist_ok=True)
    archive = cache / ("BepInEx-Unity.IL2CPP-win-x64-" + LOADER_VERSION + ".zip")
    if not archive.exists():
        temporary = archive.with_suffix(".part")
        context = ssl.create_default_context()
        if Path("/etc/ssl/cert.pem").exists():
            context.load_verify_locations("/etc/ssl/cert.pem")
        request = urllib.request.Request(LOADER_URL, headers={"User-Agent": "curl/8.7.1"})
        with urllib.request.urlopen(request, context=context, timeout=60) as source, \
                temporary.open("wb") as target:
            shutil.copyfileobj(source, target)
        temporary.replace(archive)
    return archive


def write_zip(path, files):
    with zipfile.ZipFile(path, "w", zipfile.ZIP_DEFLATED) as bundle:
        for name, content in sorted(files.items()):
            entry = zipfile.ZipInfo(name, (1980, 1, 1, 0, 0, 0))
            entry.compress_type = zipfile.ZIP_DEFLATED
            entry.external_attr = 0o100644 << 16
            bundle.writestr(entry, content)


def package(binary, loader, output):
    plugin = {PLUGIN_PATH + "SultanEquipment.dll": require_windows_plugin(binary)}
    for name in ("README.md", "THIRD-PARTY.md"):
        plugin[PLUGIN_PATH + name] = (ROOT / name).read_bytes()
    runtime = loader_files(loader)
    runtime.update({LICENSE_PATH + path.name: path.read_bytes()
                    for path in sorted((ROOT / "licenses").glob("*.txt"))})
    output.mkdir(parents=True, exist_ok=True)
    paths = []
    for edition, files in (("PluginOnly", plugin), ("AllInOne", {**runtime, **plugin})):
        path = output / ("SultanEquipment-Windows-x64-" + edition + ".zip")
        write_zip(path, files)
        paths.append(path)
    return paths


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--binary", type=Path, default=ROOT / "dist/windows/SultanEquipment.dll")
    parser.add_argument("--loader", type=Path, help="Pinned official Windows loader ZIP")
    parser.add_argument("--output", type=Path, default=ROOT / "dist")
    args = parser.parse_args()
    require_windows_plugin(args.binary)
    cache = Path(os.environ.get("SULTAN_PACKAGE_CACHE",
                                str(Path(tempfile.gettempdir()) / "sultan-equipment-packaging")))
    for path in package(args.binary, args.loader or download_loader(cache), args.output):
        print(path)


if __name__ == "__main__":
    main()
