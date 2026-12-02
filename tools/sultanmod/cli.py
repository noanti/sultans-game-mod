"""命令行入口：lint / pack / install。

路径与 id 段均支持环境变量覆盖：
  SULTAN_REFERENCE_DIR  原版参考 config 目录（默认 <项目>/.reference/config）
  SULTAN_MOD_DIR        游戏内“模组目录”按钮打开的文件夹，install 时必填
  SULTAN_MOD_ID_MIN/MAX 自定义 id 段，默认 5900000-5999999
"""
from __future__ import annotations

import argparse
import os
import sys
from pathlib import Path
from typing import List, Optional, Tuple

from . import __version__
from .linter import ModLinter
from .packager import install as install_mod, pack as pack_mod


def _resolve_paths(mod_arg: Optional[str]) -> Tuple[Path, Path]:
    mod_root = Path(mod_arg).resolve() if mod_arg else Path.cwd() / "mod"
    if not mod_root.exists():
        sys.exit("模组目录不存在: %s" % mod_root)
    default_ref = mod_root.parent / ".reference" / "config"
    reference = Path(os.environ.get("SULTAN_REFERENCE_DIR", default_ref))
    return mod_root, reference


def _id_range() -> Tuple[int, int]:
    return (int(os.environ.get("SULTAN_MOD_ID_MIN", "5900000")),
            int(os.environ.get("SULTAN_MOD_ID_MAX", "5999999")))


def cmd_lint(args: argparse.Namespace) -> int:
    mod_root, reference = _resolve_paths(args.mod)
    issues = ModLinter(mod_root, reference if reference.exists() else None,
                       _id_range()).lint()
    for issue in issues:
        print(issue)
    errors = [i for i in issues if i.level == "ERROR"]
    print("\n%d 个问题（ERROR %d / WARN %d / INFO %d）"
          % (len(issues), len(errors),
             sum(i.level == "WARN" for i in issues),
             sum(i.level == "INFO" for i in issues)))
    return 1 if errors else 0


def cmd_pack(args: argparse.Namespace) -> int:
    mod_root, _ = _resolve_paths(args.mod)
    zip_path = pack_mod(mod_root, mod_root.parent / "dist")
    print("已打包: %s" % zip_path)
    return 0


def cmd_install(args: argparse.Namespace) -> int:
    mod_root, _ = _resolve_paths(args.mod)
    target = args.target or os.environ.get("SULTAN_MOD_DIR")
    if not target:
        sys.exit("请先在游戏主菜单点击“模组目录”获取路径，并通过 --target 或环境变量 "
                 "SULTAN_MOD_DIR 提供")
    dest = install_mod(mod_root, Path(target).expanduser())
    print("已安装到: %s" % dest)
    return 0


def build_parser() -> argparse.ArgumentParser:
    parser = argparse.ArgumentParser(prog="sultanmod",
                                     description="《苏丹的游戏》本地 Mod 工具链 v%s" % __version__)
    parser.add_argument("--mod", help="模组目录，默认当前目录下的 mod/")
    sub = parser.add_subparsers(dest="command", required=True)
    sub.add_parser("lint", help="校验模组结构与引用").set_defaults(func=cmd_lint)
    sub.add_parser("pack", help="打包为 dist 下的 zip").set_defaults(func=cmd_pack)
    p_install = sub.add_parser("install", help="拷贝到游戏模组目录")
    p_install.add_argument("--target", help="模组目录路径，或设置 SULTAN_MOD_DIR")
    p_install.set_defaults(func=cmd_install)
    return parser


def main(argv: Optional[List[str]] = None) -> int:
    args = build_parser().parse_args(argv)
    return args.func(args)


if __name__ == "__main__":
    raise SystemExit(main())
