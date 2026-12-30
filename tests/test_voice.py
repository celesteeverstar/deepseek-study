import json
import os
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest
from unittest.mock import patch

import voice


class VoiceLogTest(unittest.TestCase):
    def test_safe_log(self):
        with tempfile.TemporaryDirectory() as root, patch.dict(os.environ, LOCALAPPDATA=root):
            voice.log_failure({"action": "assess", "text": "sample answer", "audio": "secretbytes"},
                              RuntimeError(r"bad shape sample answer secretbytes C:\Users\person\model"))
            voice.log_failure({}, ValueError("词典未收录这些词，请换一个表达：privateword"))
            voice.log_failure({}, OSError("invalid token=abc123"))
            text = (Path(root) / "SproutStudy/logs/voice.log").read_text(encoding="utf-8")
            self.assertIn("assess RuntimeError: bad shape", text)
            for private in ["privateword", "sample answer", "secretbytes", "person", "abc123"]:
                self.assertNotIn(private, text)

    def test_missing_dependencies_still_return_json(self):
        with tempfile.TemporaryDirectory() as root:
            result = subprocess.run([sys.executable, "-I", "-S", voice.__file__], input=b"{}",
                                    env=dict(os.environ, LOCALAPPDATA=root), capture_output=True, check=True)
            self.assertIn("ModuleNotFoundError", json.loads(result.stdout)["error"])
            self.assertTrue((Path(root) / "SproutStudy/logs/voice.log").is_file())


    def test_display_stress(self):
        self.assertEqual(voice.display_ipa("kəmpjˈuːtə"), "/kəmˈpjuːtə/")
        self.assertEqual(voice.display_ipa("kəmpjˈuːɾɚ"), "/kəmˈpjuːɾɚ/")
        self.assertEqual(voice.display_ipa("ɹˈiːdɪŋ"), "/ˈriːdɪŋ/")
        self.assertEqual(voice.display_ipa("skˈuːl"), "/skuːl/")
