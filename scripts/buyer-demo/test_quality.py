"""Exercise the failure paths of the offline quality checks against disposable copies."""
import json
from pathlib import Path
import runpy
import tempfile
import unittest

CHECK = runpy.run_path(str(Path(__file__).resolve().parents[1] / "check-buyer.py"))
ARCHIVE = CHECK["OUT"]


class QualityTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        library, _, cls.expected = CHECK["catalog"]()
        cls.titles = {entry["id"]: entry["title"] for entry in library}

    def fresh(self, name, records):
        with tempfile.TemporaryDirectory() as work:
            folder = Path(work)
            (folder / "after").mkdir()
            (folder / "after" / name).write_text(json.dumps(records))
            return CHECK["fresh_results"](folder, self.expected, self.titles)

    def test_bad_evidence_and_unrelated_exercises_fail_validation(self):
        for section, key, wrong in [
            ("evidence", "quote", "Этих слов в тренировке нет"),
            ("evidence", "messageIndex", 1),
            ("evidence", "finding", " "),
            ("trainingPlan", "example", ""),
            ("trainingPlan", "check", ""),
            ("trainingPlan", "skill", "unknown"),
            ("trainingPlan", "afterDays", 7),
        ]:
            with self.subTest(section=section, key=key):
                demo = CHECK["read"](ARCHIVE / "after/showcase.json")
                demo["paths"][0][section][0][key] = wrong
                with self.assertRaises(ValueError):
                    CHECK["verify_demo"](demo, self.titles)

    def test_plan_cannot_include_private_fields_of_the_recommended_buyer(self):
        demo = CHECK["read"](ARCHIVE / "after/showcase.json")
        demo["paths"][0]["trainingPlan"][1]["practiceScenario"]["budgetRubles"] = 1
        with self.assertRaisesRegex(ValueError, "practice suggestion"):
            CHECK["verify_demo"](demo, self.titles)

    def test_real_pre_fix_price_and_control_field_failure_is_detected(self):
        with self.assertRaisesRegex(ValueError, "Spoken price or control field"):
            self.fresh("levels.json", CHECK["read"](ARCHIVE / "after/levels.json"))
        good = self.fresh("levels.json", CHECK["read"](ARCHIVE / "after/checked-levels.json"))
        self.assertEqual(good["levels"]["correctLimits"], 2)

    def test_catalog_rejects_early_private_facts_and_embedded_control_fields(self):
        for key in ["needInPrompt", "historyInPrompt", "alternativeInPrompt", "buyer"]:
            with self.subTest(key=key):
                rows = CHECK["read"](ARCHIVE / "after/catalog.json")
                rows[0]["turns"][0][key] = "Любопытно. buyerState=5" if key == "buyer" else True
                with self.assertRaises(ValueError):
                    self.fresh("catalog.json", rows)

    def test_fresh_generations_cannot_inherit_blind_ratings(self):
        samples = CHECK["read"](ARCHIVE / "after/personas.json")
        samples[0]["buyer"] = "Какие ещё есть варианты?"
        report = self.fresh("personas.json", samples)["personas"]
        self.assertNotIn("bothCorrect", report)
        self.assertNotIn("A", report)
        self.assertNotIn("B", report)

    def test_a_blind_packet_can_be_scored_without_exposing_any_keys(self):
        groups = CHECK["character_pairs"](ARCHIVE)
        for reader in ("A", "B"):
            packet, key = CHECK["blind_packet"](groups, reader)
            self.assertEqual(sorted(index for index, _ in key), list(range(25)))
            for row, (index, answer) in zip(packet, key):
                self.assertEqual(set(row), {"pair", "portraits", "replies"})
                for portrait, sample in groups[index]:
                    offset = row["portraits"].index(" ".join(portrait))
                    self.assertEqual(row["replies"][int(answer[offset]) - 1], sample["buyer"])

    def test_minimum_material_improvement_cannot_hide_a_regression(self):
        control = dict(bothCorrect=18, bothRoleChange=3, valid=49, ended=0)
        for changes, decision in [
            ({}, False),
            (dict(bothCorrect=19), False),
            (dict(bothCorrect=20), True),
            (dict(bothRoleChange=1), True),
            (dict(bothCorrect=22, bothRoleChange=4), False),
            (dict(bothCorrect=17, bothRoleChange=0), False),
            (dict(ended=1, bothCorrect=25), False),
            (dict(valid=48, bothRoleChange=0), False),
        ]:
            with self.subTest(changes=changes):
                self.assertEqual(CHECK["selects_revision"](control, {**control, **changes}), decision)

    def test_initiative_requires_a_gain_without_another_regression(self):
        control = dict(bothCorrect=17, bothRoleChange=1, bothOffTopic=2, valid=48, ended=0)
        candidate = dict(control, bothCorrect=20, distinct=40, exactCopies=25, singleCallReplies=50)
        self.assertTrue(CHECK["selects_initiative"](control, candidate))
        for key, value in [("bothCorrect", 19), ("bothRoleChange", 2), ("bothOffTopic", 3), ("valid", 47),
                           ("ended", 1), ("distinct", 39), ("exactCopies", 26), ("singleCallReplies", 49)]:
            with self.subTest(key=key):
                self.assertFalse(CHECK["selects_initiative"](control, {**candidate, key: value}))

    def test_reviewers_only_receive_original_portraits_and_generated_replies(self):
        folder = ARCHIVE / "initiative/candidate"
        portraits = {" ".join(persona[3:]) for persona in CHECK["persona_rows"]()}
        for reader in ("A", "B"):
            packet, _ = CHECK["blind_packet"](CHECK["character_pairs"](folder), reader)
            self.assertEqual({text for pair in packet for text in pair["portraits"]}, portraits)
            self.assertTrue(all(set(pair) == {"pair", "portraits", "replies"} for pair in packet))

    def test_exact_copies_ignore_outer_spaces_only(self):
        rows = CHECK["read"](ARCHIVE / "initiative/candidate/after/personas.json")
        for index, row in enumerate(rows):
            row["buyer"] = ("  " + row["example"] + " ") if index == 0 else row["example"] + " Ещё?"
        report = self.fresh("personas.json", rows)["personas"]
        self.assertEqual(report["exactCopies"], 1)
        self.assertEqual(report["singleCallReplies"], 50)
        self.assertNotIn("bothCorrect", report)
        rows[1]["example"] = rows[0]["example"]
        with self.assertRaisesRegex(ValueError, "distinct questions"):
            self.fresh("personas.json", rows)
