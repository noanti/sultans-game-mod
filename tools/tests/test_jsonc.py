import json
import unittest

from sultanmod.jsonc import parse, strip_comments


class TestJsonc(unittest.TestCase):
    def test_line_and_block_comments(self):
        text = '{\n  "a": 1, // 行注释\n  /* 块注释 */ "b": 2\n}'
        cleaned, found = strip_comments(text)
        self.assertTrue(found)
        self.assertEqual(json.loads(cleaned), {"a": 1, "b": 2})

    def test_comment_like_text_in_string_preserved(self):
        text = '{"url": "https://example.com/a//b", "x": 1}'
        cleaned, found = strip_comments(text)
        self.assertFalse(found)
        self.assertEqual(json.loads(cleaned)["url"], "https://example.com/a//b")

    def test_duplicate_key_warning(self):
        data, warnings = parse('{"k": 1, "k": 2}')
        self.assertEqual(data, {"k": 2})
        self.assertTrue(any("重复键" in w for w in warnings))

    def test_invalid_json_raises(self):
        with self.assertRaises(json.JSONDecodeError):
            parse('{"a": }')


if __name__ == "__main__":
    unittest.main()
