"""打包与安装：产出 zip 包，或同步到游戏的模组目录。"""
from __future__ import annotations

import json
import shutil
import zipfile
from pathlib import Path


def _mod_name(mod_root: Path) -> str:
    info = json.loads((mod_root / "info.json").read_text(encoding="utf-8"))
    raw = "%s-%s" % (info["name"], info["version"])
    return "".join(ch if ch not in '\\/:*?"<>|' else "_" for ch in raw)


def pack(mod_root: Path, dist_dir: Path) -> Path:
    dist_dir.mkdir(parents=True, exist_ok=True)
    prefix = _mod_name(mod_root)
    zip_path = dist_dir / ("%s.zip" % prefix)
    with zipfile.ZipFile(zip_path, "w", zipfile.ZIP_DEFLATED) as zf:
        for path in sorted(mod_root.rglob("*")):
            if path.is_file() and ".DS_Store" not in path.name:
                zf.write(path, Path(prefix) / path.relative_to(mod_root))
    return zip_path


def install(mod_root: Path, target_dir: Path) -> Path:
    target_dir.mkdir(parents=True, exist_ok=True)
    dest = target_dir / mod_root.name
    if dest.exists():
        shutil.rmtree(dest)
    shutil.copytree(mod_root, dest, ignore=shutil.ignore_patterns("__pycache__", ".DS_Store"))
    return dest
