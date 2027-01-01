"""Guards around the read-only post-migration tenancy audit."""
import unittest
from unittest.mock import Mock, patch

from infra.tenancy.verify import contract, verify
from scripts.monolith_migration.commands import MigrationError
from scripts.monolith_migration.postgres import MODULES


class TenancyAuditTests(unittest.TestCase):
    def setUp(self):
        self.project = Mock(database="sellevate_monolith_audit", container="db")
        self.project.postgres.return_value = "db"
        self.project.query.return_value = ""
        install = patch("infra.tenancy.verify.install")
        self.install = install.start()
        self.addCleanup(install.stop)

    def test_only_a_dedicated_target_is_accepted_before_connecting(self):
        for database in [*MODULES, "postgres", "template1", "sellevate_build_1", "sellevate_monolith;select"]:
            with self.subTest(database=database):
                self.project.database = database
                with self.assertRaises(MigrationError):
                    verify(self.project, True)
        self.install.assert_not_called()
        self.project.query.assert_not_called()

    def test_guarded_contract_covers_all_schemas_and_only_shared_content_accepts_null(self):
        expected = contract()
        tables = expected["tables"]
        self.assertEqual(len(tables), 52)
        self.assertEqual({row["ns"] for row in tables}, set(MODULES))
        self.assertEqual({row["tbl"] for row in tables if row["shared"]}, {
            "DialogBundles", "DialogModes", "Exercises", "LessonVersions", "Lessons",
            "ReferenceMaterials", "Skills", "Techniques", "Topics", "DiscussTags",
        })
        self.assertEqual(len({(row["ns"], row["idx"]) for row in expected["indexes"]}), 147)

    def test_access_and_history_are_verified_before_any_data_audit(self):
        self.install.side_effect = MigrationError("role mismatch")
        with self.assertRaisesRegex(MigrationError, "role mismatch"):
            verify(self.project, True)
        self.install.assert_called_once_with(self.project, "verify", False, None)
        self.project.query.assert_not_called()

    def test_replaced_container_fails_before_the_app_query(self):
        self.project.postgres.return_value = "other"
        with self.assertRaises(MigrationError):
            verify(self.project, False)
        self.project.query.assert_not_called()

    def test_all_queries_run_as_the_api_in_a_single_read_only_transaction(self):
        for check_data in (False, True):
            with self.subTest(check_data=check_data):
                self.project.reset_mock()
                verify(self.project, check_data)
                self.project.query.assert_called_once()
                role, commands = self.project.query.call_args.args
                self.assertEqual(role, "app")
                self.assertEqual(commands[0], "SET TRANSACTION ISOLATION LEVEL REPEATABLE READ, READ ONLY")
                sql = "\n".join(commands)
                self.assertIn("row_security_active", sql)
                self.assertIn("pg_policies", sql)
                self.assertIn("pg_index", sql)
                self.assertEqual("set_config('app.platform_mode'" in sql, check_data)

    def test_nonempty_issue_report_blocks_success(self):
        for issue in ("RLS|learning|Skills", "INDEX|social|IX_DiscussTags_Slug_Global", "FK|learning|bad"):
            with self.subTest(issue=issue):
                self.project.query.return_value = issue
                with self.assertRaises(MigrationError) as error:
                    verify(self.project, True)
                self.assertIn(issue, str(error.exception))
