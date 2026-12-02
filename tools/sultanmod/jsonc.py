"""容忍注释的 JSON 解析。

游戏配置文件中实际存在 ``//`` 行注释（见社区 Mod 样例），标准 json 模块无法
直接解析；这里在词法层剔除字符串外的注释，并通过 object_pairs_hook 报告重复键。
"""
from __future__ import annotations

import json
from typing import Any, List, Tuple


def strip_comments(text: str) -> Tuple[str, bool]:
    out: List[str] = []
    i, n = 0, len(text)
    in_str = False
    found_comment = False
    while i < n:
        ch = text[i]
        nxt = text[i + 1] if i + 1 < n else ""
        if in_str:
            out.append(ch)
            if ch == "\\":  # 转义字符原样保留，避免引号被误判
                out.append(nxt)
                i += 2
                continue
            if ch == '"':
                in_str = False
            i += 1
            continue
        if ch == '"':
            in_str = True
            out.append(ch)
            i += 1
        elif ch == "/" and nxt == "/":
            found_comment = True
            while i < n and text[i] != "\n":
                i += 1
        elif ch == "/" and nxt == "*":
            found_comment = True
            i += 2
            while i + 1 < n and not (text[i] == "*" and text[i + 1] == "/"):
                i += 1
            i += 2
        else:
            out.append(ch)
            i += 1
    return "".join(out), found_comment


def parse(text: str) -> Tuple[Any, List[str]]:
    """返回 (数据, 警告列表)；语法错误时抛出 json.JSONDecodeError。"""
    cleaned, found_comment = strip_comments(text)
    warnings: List[str] = []
    if found_comment:
        warnings.append("文件含注释，游戏可解析；建议团队内统一是否保留注释")

    def hook(pairs: List[Tuple[str, Any]]) -> dict:
        keys = [k for k, _ in pairs]
        for k in {k for k in keys if keys.count(k) > 1}:
            warnings.append("重复键 %r，解析时后者覆盖前者" % k)
        return dict(pairs)

    return json.loads(cleaned, object_pairs_hook=hook), warnings
