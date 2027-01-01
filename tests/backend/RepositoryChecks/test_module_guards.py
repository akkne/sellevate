"""Regression cases for the checks run before the .NET tests."""
import importlib.util
import os
from pathlib import Path
import sys
import tempfile
import unittest

SCRIPTS = Path(__file__).resolve().parents[3] / "scripts"
sys.path.insert(0, str(SCRIPTS))


def load_script(name):
    spec = importlib.util.spec_from_file_location(name, SCRIPTS / f"{name}-lint.py")
    script = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(script)
    return script


architecture = load_script("architecture")
providers = load_script("ai-provider")
boundary = load_script("tenancy-boundary")
pool = load_script("tenancy-pool")


class ArchitectureTests(unittest.TestCase):
    def setUp(self):
        directory = tempfile.TemporaryDirectory()
        self.addCleanup(directory.cleanup)
        self.root = Path(directory.name).resolve()
        for project, references in architecture.PROJECTS.items():
            path = self.root / project
            path.parent.mkdir(parents=True, exist_ok=True)
            dependencies = "".join(
                f'<ProjectReference Include="{os.path.relpath(self.root / target, path.parent)}" />'
                for target in references
            )
            path.write_text("<Project><PropertyGroup><OutputType>Library</OutputType></PropertyGroup>"
                            f"<ItemGroup>{dependencies}</ItemGroup></Project>")

    def add_dependency(self, project, reference):
        path = self.root / project
        path.write_text(path.read_text().replace("</ItemGroup>", reference + "</ItemGroup>"))

    def test_complete_composition_root_and_isolated_preview(self):
        self.assertEqual(list(architecture.violations(self.root)), [])
        self.assertEqual(len(architecture.PROJECTS[architecture.HOST]), 10)
        self.assertEqual(architecture.PROJECTS[architecture.DEMO],
                         {architecture.ADAPTER, architecture.module("Ai")})

    def test_cross_module_dependencies_and_a_reference_from_the_api_to_codex_are_rejected(self):
        self.add_dependency(architecture.module("Identity"),
                            r'<ProjectReference Include="..\Ai\Sellevate.Ai.csproj" />')
        self.add_dependency(architecture.HOST, f'<ProjectReference Include="../../{architecture.ADAPTER}" />')
        self.assertEqual(len(list(architecture.violations(self.root))), 2)

    def test_missing_edge_and_backend_project_outside_the_graph_fail(self):
        (self.root / architecture.HOST).write_text("<Project />")
        (self.root / "Unknown.csproj").write_text("<Project />")
        self.assertEqual(len(list(architecture.violations(self.root))), 11)

    def test_legacy_transport_and_direct_module_dll_reference_are_rejected(self):
        self.add_dependency(architecture.SHARED, '<PackageReference Include="Confluent.Kafka" />')
        self.add_dependency(architecture.HOST, '<PackageReference Include="Yarp.ReverseProxy" />')
        self.add_dependency(architecture.module("Ai"), '<Reference Include="Sellevate.Company" />')
        self.assertEqual(len(list(architecture.violations(self.root))), 3)

    def test_contract_cannot_expose_an_orm_or_http_dependency(self):
        path = self.root / architecture.SHARED.parent / "Contracts" / "Example.cs"
        path.parent.mkdir()
        path.write_text("using Microsoft.EntityFrameworkCore;\nusing System.Net.Http;\n"
                        "interface IContract { IQueryable<int> Values(); }\n"
                        "/// This sentence mentions HttpClient.\n")
        self.assertEqual(len(list(architecture.violations(self.root))), 3)

    def test_outbox_stays_in_historical_migrations_only(self):
        directory = self.root / architecture.module("Ai").parent
        (directory / "Migrations").mkdir()
        (directory / "Migrations" / "Old.cs").write_text("class OutboxMessage { }")
        (directory / "Handler.cs").write_text("class OutboxMessage { }")
        self.assertEqual(len(list(architecture.violations(self.root))), 1)


class BoundaryTests(unittest.TestCase):
    def test_query_route_header_and_body_cannot_change_tenant(self):
        for source in ('[FromQuery(Name = "organizationId")] Guid value',
                       '[FromRoute] Guid organizationId', '[HttpPut("{organizationId:guid}")]',
                       'app.MapGet(\n    "/{organizationId}", Handle);',
                       'public Guid OrganizationId { get; set; }', 'Request.Headers[IdentityHeaders.OrganizationId]'):
            with self.subTest(source=source):
                self.assertTrue(list(boundary.check_source("backend/modules/Company/BadRequest.cs", source)))

    def test_quota_selector_is_get_only_and_not_a_permission_for_the_entire_controller(self):
        get = '[HttpGet("{organizationId:guid}")]'
        self.assertFalse(list(boundary.check_source(boundary.QUOTA_CONTROLLER, get)))
        self.assertTrue(list(boundary.check_source(boundary.QUOTA_CONTROLLER, get.replace("Get", "Put"))))
        self.assertFalse(list(boundary.check_source("Key.cs", 'var key = $"org:{organizationId}:item";')))

    def test_context_pooling_and_pooled_factory_are_both_rejected(self):
        with tempfile.TemporaryDirectory() as directory:
            path = Path(directory) / "Registration.cs"
            path.write_text("services.AddDbContextPool<Probe>();\n"
                            "services.AddPooledDbContextFactory<Probe>();\n"
                            "/// AddDbContextPool is forbidden.\n")
            self.assertEqual(len(pool.lint_file(path)), 2)


class ProviderTests(unittest.TestCase):
    def test_transport_named_client_and_provider_hosts_require_a_meter(self):
        for source in ('var client = factory.CreateClient("OpenAI");',
                       'var client = factory.CreateClient(\n    AiProviderHttpConstants.YandexTtsClientName);',
                       'var provider = PromptProviderClient.Create(factory, settings);',
                       'var client = factory.CreateClient("Codex");',
                       'var url = "https://api.fish.audio/v1/tts";'):
            with self.subTest(source=source):
                self.assertTrue(list(providers.check_source("backend/modules/Company/Unexpected.cs", source)))

    def test_reading_a_host_in_ai_configuration_does_not_authorize_an_http_call(self):
        path = "backend/modules/Ai/Infrastructure/Configuration/Example.cs"
        self.assertFalse(list(providers.check_source(path, 'string url = "https://api.openai.com";')))
        self.assertTrue(list(providers.check_source(path, 'factory.CreateClient("Whisper");')))

    def test_removed_meter_cannot_be_hidden_by_a_comment(self):
        path = next(name for name, kind in providers.METERED_PROVIDER_CALLERS.items() if kind == "Llm")
        self.assertTrue(list(providers.check_source(path, "/// IAiSpendMeter RecordLlmUsageAsync EnsureLlmAllowanceAsync")))


if __name__ == "__main__":
    unittest.main()
