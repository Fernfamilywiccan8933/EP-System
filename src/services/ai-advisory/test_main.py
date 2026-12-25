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

from main import BidFinding, Findings, Suggestion, Suggestions, app


KEY = "a-long-test-key-for-the-advisory-service"
FIXTURE = Path(__file__).resolve().parents[3] / "output/pdf/Cedar-Technical-Bid.pdf"


class AdvisoryTests(unittest.TestCase):
    def setUp(self):
        self.client = self.enterContext(TestClient(app))
        self.enterContext(patch.dict(os.environ, {"Advisory__SigningKey": KEY, "ADVISORY_PROVIDER": "stub"}))

    def analyze(self, language, pdf, *, signed=True, expired=False):
        return self.post_signed("/analyze", {
            "envelope": "technical", "language": language, "requirements": "Classroom furniture",
            "document": base64.b64encode(pdf).decode("ascii"),
        }, signed=signed, expired=expired)

    def post_signed(self, route, body, *, signed=True, expired=False):
        payload = json.dumps(body).encode("utf-8")
        timestamp = str(int(time.time()) - (120 if expired else 0))
        signature = hmac.new(KEY.encode(), timestamp.encode() + b"." + payload, hashlib.sha256).hexdigest()
        return self.client.post(route, content=payload, headers={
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

    def test_checklist_filters_quotes_without_matching_page_evidence(self):
        body = {"language": "ar", "document": base64.b64encode(b"%PDF-test").decode()}
        extraction = {"pageCount": 3, "partial": True, "pages": [{"page": 2, "text": "Warranty: 24 months."}]}
        valid = Suggestion(requirement="Warranty minimum", page=2, quote="Warranty: 24 months.",
                           reason="The tender sets the warranty duration.")
        wrong_page = valid.model_copy(update={"page": 1})
        wrong_quote = valid.model_copy(update={"quote": "Warranty: 36 months."})
        with patch.dict(os.environ, {"ADVISORY_PROVIDER": "local"}), \
             patch("main.extract_document", return_value=json.dumps(extraction)) as parser, \
             patch("main.ollama_checklist", return_value=Suggestions(suggestions=[valid, wrong_page, wrong_quote])) as model:
            response = self.post_signed("/extract-requirements", body)
            rejected = self.post_signed("/extract-requirements", body, signed=False)
        self.assertEqual(rejected.status_code, 403)
        parser.assert_called_once()
        model.assert_awaited_once_with("ar", extraction["pages"])
        self.assertEqual(response.status_code, 200)
        result = response.json()
        self.assertEqual(result["suggestions"], [valid.model_dump() | {"requirement": valid.quote}])
        self.assertEqual(result["pagesRead"], 1)
        self.assertTrue(result["partial"])

    def test_checklist_reports_unreadable_document(self):
        response = self.post_signed("/extract-requirements",
                                    {"language": "en", "document": base64.b64encode(b"%PDF-loop").decode()})
        self.assertEqual(response.status_code, 422)

    def test_bid_comparison_preserves_order_and_requires_verified_sources(self):
        body = {
            "language": "en", "document": base64.b64encode(b"%PDF-test").decode(),
            "requirements": ["Warranty of at least 36 months", "Load capacity of 120 kg", "Safety certification",
                             "IP rating", "Support duration", "Assembly instructions"],
        }
        extracted = {"pageCount": 3, "partial": True,
                     "pages": [{"page": 2, "text": "Warranty: 24 months. Maximum load: 120 kg. Rating: IP20."}]}
        findings = [
            BidFinding(number=2, status="evidence_found", reason="The stated load meets 120 kg.", page=2,
                       quote="Maximum load: 120 kg."),
            BidFinding(number=1, status="possible_mismatch", reason="The bid offers 24 months; 36 months are required.",
                       page=2, quote="Warranty: 24 months."),
            BidFinding(number=3, status="evidence_found", reason="It claims certification.", page=2, quote="Certified."),
            BidFinding(number=4, status="evidence_found", reason="This is the wrong page.", page=1, quote="Rating: IP20."),
            BidFinding(number=5, status="not_found", reason="There was no evidence in the sample."),
        ]
        with patch.dict(os.environ, {"ADVISORY_PROVIDER": "local"}), \
             patch("main.extract_document", return_value=json.dumps(extracted)) as parser, \
             patch("main.ollama_compare", return_value=Findings(findings=findings)) as model:
            response = self.post_signed("/compare-technical", body)
            denied = self.post_signed("/compare-technical", body, signed=False)
        self.assertEqual(response.status_code, 200)
        self.assertEqual(denied.status_code, 403)
        parser.assert_called_once()
        model.assert_awaited_once()
        result = response.json()
        self.assertTrue(result["partial"])
        self.assertEqual(result["pagesRead"], 1)
        self.assertEqual(result["pageCount"], 3)
        self.assertEqual([entry["number"] for entry in result["findings"]], list(range(1, 7)))
        self.assertEqual(result["findings"][0], findings[1].model_dump())
        self.assertEqual(result["findings"][1], findings[0].model_dump())
        for index in (2, 3, 5):
            self.assertEqual(result["findings"][index]["status"], "needs_review")
            self.assertIsNone(result["findings"][index]["quote"])
        self.assertEqual(result["findings"][4]["status"], "not_found")
        self.assertIn("sampled bid text", result["findings"][4]["reason"])

    def test_comparison_of_unreadable_bid_returns_localized_manual_review(self):
        body = {"language": "ar", "document": base64.b64encode(b"%PDF-empty").decode(), "requirements": ["ضمان لمدة عامين"]}
        with patch.dict(os.environ, {"ADVISORY_PROVIDER": "local"}), patch("main.ollama_compare") as model:
            response = self.post_signed("/compare-technical", body)
        model.assert_not_called()
        self.assertEqual(response.status_code, 200)
        result = response.json()
        self.assertEqual(result["pagesRead"], 0)
        self.assertIsNone(result["pageCount"])
        self.assertEqual(result["findings"][0]["status"], "needs_review")
        self.assertIn("راجع ملف PDF", result["findings"][0]["reason"])
