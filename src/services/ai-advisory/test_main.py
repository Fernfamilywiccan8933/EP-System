import base64
import hashlib
import hmac
import json
import os
from pathlib import Path
import time
import unittest
from unittest.mock import patch

from fastapi.testclient import TestClient

from main import app


KEY = "a-long-test-key-for-the-advisory-service"
FIXTURE = Path(__file__).resolve().parents[3] / "output/pdf/Cedar-Technical-Bid.pdf"


class AdvisoryTests(unittest.TestCase):
    def setUp(self):
        self.client = self.enterContext(TestClient(app))
        self.enterContext(patch.dict(os.environ, {"Advisory__SigningKey": KEY, "ADVISORY_PROVIDER": "stub"}))

    def analyze(self, language, pdf, *, signed=True, expired=False):
        payload = json.dumps({
            "envelope": "technical", "language": language, "requirements": "Classroom furniture",
            "document": base64.b64encode(pdf).decode("ascii"),
        }).encode("utf-8")
        timestamp = str(int(time.time()) - (120 if expired else 0))
        signature = hmac.new(KEY.encode(), timestamp.encode() + b"." + payload, hashlib.sha256).hexdigest()
        return self.client.post("/analyze", content=payload, headers={
            "X-Advisory-Timestamp": timestamp, "X-Advisory-Signature": signature if signed else "0" * 64,
        })

    def test_extracts_real_pdf_and_returns_localized_demo_notes(self):
        pdf = FIXTURE.read_bytes()
        english = self.analyze("en", pdf)
        arabic = self.analyze("ar", pdf)
        self.assertEqual(english.status_code, 200)
        self.assertEqual(arabic.status_code, 200)
        self.assertEqual(english.json()["model"], "stub")
        self.assertIn("released envelope", english.json()["summary"])
        self.assertIn("المغلف المفتوح", arabic.json()["summary"])

    def test_unsigned_and_expired_requests_never_reach_the_parser(self):
        with patch("main.extract_document") as extract:
            self.assertEqual(self.analyze("en", b"unused", signed=False).status_code, 403)
            self.assertEqual(self.analyze("en", b"unused", expired=True).status_code, 403)
            extract.assert_not_called()

    def test_unreadable_pdf_returns_422_without_notes(self):
        response = self.analyze("en", b"%PDF-1.7 truncated")
        self.assertEqual(response.status_code, 422)
        self.assertNotIn("summary", response.json())
