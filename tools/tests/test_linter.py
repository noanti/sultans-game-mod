import json
import tempfile
import unittest
from pathlib import Path

from sultanmod.linter import ModLinter

INFO = {"name": "测试 Mod", "description": "校验用夹具", "tags": ["Utilities"], "version": "0.0.1"}


def rite(entity_id=5900001, event_ref=5900101):
    return {
        "id": entity_id, "name": "测试仪式", "text": "t", "tips": "",
        "mapping_id": 8001532, "once_new": 0, "round_number": 0,
        "waiting_round": 1, "waiting_round_end_action": [],
        "method_settlement": "", "auto_begin": 0, "auto_result": 0,
        "location": "自宅:[2,12]", "icon": "rite_7", "tag_tips": [],
        "tag_tips_up": {}, "tips_text": [], "open_conditions": [],
        "random_text": {}, "random_text_up": {}, "settlement_prior": [],
        "settlement": [], "settlement_extre": [
            {"condition": {}, "result_title": "", "result_text": "",
             "result": {}, "action": {"event_on": event_ref}}],
        "cards_slot": {}, "is_replay": 0,
    }


def event(entity_id=5900101):
    return {
        "id": entity_id, "text": "测试事件", "is_replay": 0,
        "auto_start": False, "start_trigger": True, "on": {},
        "condition": {}, "settlement": [{
            "tips_resource": "", "tips_text": "",
            "action": {
                "option": {"id": "%s_option_1" % entity_id, "text": "选择",
                           "icon": "cards/2000001",
                           "items": [{"text": "甲", "tag": "op1"},
                                     {"text": "乙", "tag": "op2"}]},
                "case:op1": {"prompt": {"id": "%s_p1" % entity_id,
                                        "text": "甲", "icon": "cards/2000001"},
                             "event_off": entity_id},
                "case:op2": {"prompt": {"id": "%s_p2" % entity_id,
                                        "text": "乙", "icon": "cards/2000001"},
                             "event_off": entity_id},
            }}],
    }


def make_mod(root: Path, info=None, rite_data=None, event_data=None,
             rite_name="5900001.json", event_name="5900101.json"):
    (root / "config/rite").mkdir(parents=True, exist_ok=True)
    (root / "config/event").mkdir(parents=True, exist_ok=True)
    (root / "info.json").write_text(json.dumps(info or INFO), encoding="utf-8")
    (root / "preview.png").write_bytes(b"\x89PNG")
    (root / "config/rite" / rite_name).write_text(
        json.dumps(rite_data or rite(), ensure_ascii=False), encoding="utf-8")
    (root / "config/event" / event_name).write_text(
        json.dumps(event_data or event(), ensure_ascii=False), encoding="utf-8")


def messages(issues):
    return [i.message for i in issues]


def levels(issues):
    return {i.level for i in issues}


class TestLinter(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.root = Path(self.tmp.name) / "mod"
        make_mod(self.root)

    def tearDown(self):
        self.tmp.cleanup()

    def test_clean_mod_no_errors(self):
        issues = ModLinter(self.root).lint()
        self.assertNotIn("ERROR", levels(issues))

    def test_missing_info_field(self):
        (self.root / "info.json").write_text(json.dumps({"name": "x"}), encoding="utf-8")
        issues = ModLinter(self.root).lint()
        self.assertTrue(any(i.level == "ERROR" and "description" in i.message for i in issues))

    def test_filename_id_mismatch(self):
        make_mod(self.root, rite_name="5900002.json")
        issues = ModLinter(self.root).lint()
        self.assertTrue(any("不一致" in m for m in messages(issues)))

    def test_missing_required_key(self):
        bad = rite()
        del bad["cards_slot"]
        make_mod(self.root, rite_data=bad)
        issues = ModLinter(self.root).lint()
        self.assertTrue(any("cards_slot" in m for m in messages(issues)))

    def test_option_case_mismatch(self):
        bad_event = event()
        del bad_event["settlement"][0]["action"]["case:op2"]
        make_mod(self.root, event_data=bad_event)
        issues = ModLinter(self.root).lint()
        self.assertTrue(any("case 分支" in m or "op2" in m for m in messages(issues)))

    def test_dangling_ref_warn_without_reference(self):
        make_mod(self.root, rite_data=rite(event_ref=5999999))
        issues = ModLinter(self.root).lint()
        self.assertTrue(any(i.level == "WARN" and "5999999" in i.message for i in issues))

    def test_reference_resolves_and_dangling_errors(self):
        ref = Path(self.tmp.name) / "ref" / "config"
        (ref / "rite").mkdir(parents=True)
        (ref / "rite" / "5000009.json").write_text(json.dumps({"id": 5000009}), encoding="utf-8")
        ok = ModLinter(self.root, reference_dir=ref).lint()
        self.assertFalse(any("5900101" in m for m in messages(ok)))
        make_mod(self.root, rite_data=rite(event_ref=5999999))
        bad = ModLinter(self.root, reference_dir=ref).lint()
        self.assertTrue(any(i.level == "ERROR" and "5999999" in i.message for i in bad))

    def test_id_out_of_range_and_override(self):
        make_mod(self.root, rite_data=rite(entity_id=5800001), rite_name="5800001.json")
        issues = ModLinter(self.root).lint()
        self.assertTrue(any("自定义段" in m for m in messages(issues)))
        ref = Path(self.tmp.name) / "ref" / "config"
        (ref / "rite").mkdir(parents=True)
        (ref / "rite" / "5800001.json").write_text(json.dumps({"id": 5800001}), encoding="utf-8")
        overridden = ModLinter(self.root, reference_dir=ref).lint()
        self.assertTrue(any(i.level == "INFO" and "覆盖原版" in i.message for i in overridden))


if __name__ == "__main__":
    unittest.main()
