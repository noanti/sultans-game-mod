"""Mod 结构校验器。

只校验“可静态证明”的问题：JSON 语法、必填字段、文件名与 id 一致性、
事件选项分支闭合、仪式/事件/卡牌引用可达性、自定义 id 段等。
引擎运行时语义（条件是否成立、location 坐标是否合法）不在校验范围内。
"""
from __future__ import annotations

import json
from pathlib import Path
from typing import Any, Dict, List, Optional, Set, Tuple

from . import jsonc
from .diagnostics import Issue, ERROR, WARN, INFO

RITE_REQUIRED = [
    "id", "name", "text", "tips", "mapping_id", "once_new", "round_number",
    "waiting_round", "waiting_round_end_action", "method_settlement",
    "auto_begin", "auto_result", "location", "icon", "tag_tips",
    "tag_tips_up", "tips_text", "open_conditions", "random_text",
    "random_text_up", "settlement_prior", "settlement",
    "settlement_extre", "cards_slot",
]
RITE_KNOWN = set(RITE_REQUIRED) | {"is_replay"}
EVENT_REQUIRED = ["id", "text", "is_replay", "auto_start",
                  "start_trigger", "on", "condition", "settlement"]
INFO_TYPES = {"name": str, "description": str, "version": str, "tags": list}
ROOT_CONFIGS = (
    "cards.json", "tag.json", "quest.json", "over.json",
    "upgrade.json", "sfx_config.json", "over_music_config.json",
)
REF_KEYS = ("rite", "event_on", "event_off", "clean.rite")


class ModLinter:
    def __init__(self, mod_root: Path, reference_dir: Optional[Path] = None,
                 id_range: Tuple[int, int] = (5900000, 5999999)):
        self.mod_root = mod_root
        self.reference_dir = reference_dir
        self.id_min, self.id_max = id_range
        self.issues: List[Issue] = []
        self.mod_ids: Dict[int, str] = {}
        self.ref_ids: Set[int] = set()
        self.mod_cards: Set[str] = set()
        self.ref_cards: Set[str] = set()
        self.pending_refs: List[Tuple[str, str, int]] = []
        self.pending_cards: List[Tuple[str, str, str]] = []

    def lint(self) -> List[Issue]:
        self._load_reference()
        self._lint_info()
        self._lint_preview()
        self._walk_mod()
        self._check_references()
        return sorted(self.issues, key=lambda x: (
            {"ERROR": 0, "WARN": 1, "INFO": 2}[x.level], x.path, x.message))

    # ---------- 参考数据（原版全量配置，best-effort） ----------
    def _load_reference(self) -> None:
        if not self.reference_dir or not self.reference_dir.exists():
            return
        for sub in ("rite", "event"):
            for p in (self.reference_dir / sub).rglob("*.json"):
                try:
                    data, _ = jsonc.parse(p.read_text(encoding="utf-8"))
                    if isinstance(data, dict) and isinstance(data.get("id"), int):
                        self.ref_ids.add(data["id"])
                except (json.JSONDecodeError, OSError):
                    continue
        cards = self.reference_dir / "cards.json"
        if cards.exists():
            try:
                data, _ = jsonc.parse(cards.read_text(encoding="utf-8"))
                self.ref_cards = {str(k) for k in data} if isinstance(data, dict) else set()
            except json.JSONDecodeError:
                pass

    # ---------- 模组根文件 ----------
    def _lint_info(self) -> None:
        info_path = self.mod_root / "info.json"
        if not info_path.exists():
            self.issues.append(Issue(ERROR, "info.json", "文件缺失，模组将无法被游戏识别"))
            return
        try:
            info, warns = jsonc.parse(info_path.read_text(encoding="utf-8"))
        except json.JSONDecodeError as e:
            self.issues.append(Issue(ERROR, "info.json", "JSON 语法错误: %s" % e))
            return
        for w in warns:
            self.issues.append(Issue(WARN, "info.json", w))
        if not isinstance(info, dict):
            self.issues.append(Issue(ERROR, "info.json", "根节点必须是对象"))
            return
        for key, typ in INFO_TYPES.items():
            if key not in info:
                self.issues.append(Issue(ERROR, "info.json", "缺少必填字段 %r" % key))
            elif not isinstance(info[key], typ):
                self.issues.append(Issue(ERROR, "info.json", "字段 %r 类型应为 %s" % (key, typ.__name__)))
        if isinstance(info.get("tags"), list) and not all(isinstance(t, str) for t in info["tags"]):
            self.issues.append(Issue(ERROR, "info.json", "tags 必须全部为字符串"))

    def _lint_preview(self) -> None:
        if not any((self.mod_root / ("preview.%s" % ext)).exists()
                   for ext in ("png", "jpg", "jpeg")):
            self.issues.append(Issue(WARN, "preview", "缺少 preview.png/jpg 预览图"))

    # ---------- 模组配置遍历 ----------
    def _walk_mod(self) -> None:
        config = self.mod_root / "config"
        if not config.exists():
            self.issues.append(Issue(ERROR, "config", "缺少 config 目录"))
            return
        for p in sorted(config.rglob("*.json")):
            rel = p.relative_to(self.mod_root).as_posix()
            try:
                data, warns = jsonc.parse(p.read_text(encoding="utf-8"))
            except json.JSONDecodeError as e:
                self.issues.append(Issue(ERROR, rel, "JSON 语法错误: %s" % e))
                continue
            for w in warns:
                self.issues.append(Issue(INFO, rel, w))
            parts = p.relative_to(config).parts
            if parts[0] in ("rite", "event") and len(parts) > 1:
                self._lint_entity(rel, data, parts[0])
            elif p.name in ROOT_CONFIGS:
                if p.name == "cards.json" and isinstance(data, dict):
                    self.mod_cards = {str(k) for k in data}
            else:
                self.issues.append(Issue(INFO, rel, "非约定路径，确认是否为游戏支持的配置"))

    def _lint_entity(self, rel: str, data: Any, kind: str) -> None:
        if not isinstance(data, dict):
            self.issues.append(Issue(ERROR, rel, "根节点必须是对象"))
            return
        entity_id = data.get("id")
        if not isinstance(entity_id, int):
            self.issues.append(Issue(ERROR, rel, "缺少整型 id 字段"))
            return
        if Path(rel).stem != str(entity_id):
            self.issues.append(Issue(ERROR, rel, "文件名 %s 与内部 id %s 不一致"
                                     % (Path(rel).stem, entity_id)))
        if entity_id in self.mod_ids:
            self.issues.append(Issue(ERROR, rel, "id %s 与 %s 冲突"
                                     % (entity_id, self.mod_ids[entity_id])))
        self.mod_ids[entity_id] = rel
        required = RITE_REQUIRED if kind == "rite" else EVENT_REQUIRED
        known = RITE_KNOWN if kind == "rite" else set(EVENT_REQUIRED)
        for key in required:
            if key not in data:
                self.issues.append(Issue(ERROR, rel, "缺少必填字段 %r" % key))
        for key in data:
            if key not in known:
                self.issues.append(Issue(WARN, rel, "未知字段 %r（新版本字段或拼写错误）" % key))
        if entity_id in self.ref_ids:
            self.issues.append(Issue(INFO, rel, "id %s 覆盖原版内容" % entity_id))
        elif not self.id_min <= entity_id <= self.id_max:
            self.issues.append(Issue(WARN, rel, "id %s 超出自定义段 %s-%s"
                                     % (entity_id, self.id_min, self.id_max)))
        if kind == "event":
            self._lint_options(rel, data)
        self._collect_refs(rel, data)

    def _lint_options(self, rel: str, data: dict) -> None:
        for block in data.get("settlement", []):
            action = block.get("action", {}) if isinstance(block, dict) else {}
            option = action.get("option")
            if not option:
                continue
            tags = {item.get("tag") for item in option.get("items", [])}
            cases = {k[5:] for k in action if k.startswith("case:")}
            for tag in tags - cases:
                self.issues.append(Issue(ERROR, rel, "选项 tag %r 缺少对应 case 分支" % tag))
            for tag in cases - tags:
                self.issues.append(Issue(WARN, rel, "case 分支 %r 没有对应选项" % tag))

    def _collect_refs(self, rel: str, node: Any) -> None:
        if isinstance(node, dict):
            for key, value in node.items():
                if key in REF_KEYS and isinstance(value, int):
                    self.pending_refs.append((rel, key, value))
                elif key == "g.card" and isinstance(value, list) and value:
                    self.pending_cards.append((rel, key, str(value[0])))
                else:
                    self._collect_refs(rel, value)
        elif isinstance(node, list):
            for item in node:
                self._collect_refs(rel, item)

    def _check_references(self) -> None:
        have_reference = bool(self.ref_ids or self.ref_cards)
        level = ERROR if have_reference else WARN
        suffix = "" if have_reference else "（未配置原版参考数据，无法确认是否为原版 id）"
        for rel, key, target in self.pending_refs:
            if target not in self.mod_ids and target not in self.ref_ids:
                self.issues.append(Issue(level, rel, "引用 %s=%s 在模组与原版中均不存在%s"
                                         % (key, target, suffix)))
        for rel, key, target in self.pending_cards:
            if target not in self.mod_cards and target not in self.ref_cards:
                self.issues.append(Issue(level, rel, "卡牌引用 %s=%s 无法解析%s"
                                         % (key, target, suffix)))
