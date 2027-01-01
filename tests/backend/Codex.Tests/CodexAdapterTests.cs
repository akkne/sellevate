using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using Sellevate.Codex.Features.Completions;
using Sellevate.Codex.Infrastructure;

namespace Sellevate.Codex.Tests;

[TestFixture]
public sealed class CodexAdapterTests
{
    private const string Endpoint = "/internal/completions";
    private const string SecretHeader = "X-Internal-Service-Secret";
    private const string Secret = "codex-tests-only-local";

    private sealed class Adapter(string? secret, string? executable = null) : WebApplicationFactory<CodexCompletionService>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureAppConfiguration((_, configuration) =>
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["InternalAuth:ServiceSecret"] = secret,
                    ["Codex:Executable"] = executable ?? Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString()),
                    ["Codex:TimeoutSeconds"] = "5",
                }));
        }
    }

    private static CompletionRequest Request()
        => new("synthetic", [new("system", "instructions"), new("user", "message")], 40, null);

    [TestCase(null, null)]
    [TestCase("", "")]
    [TestCase("INJECTED_FROM_ENV", "INJECTED_FROM_ENV")]
    [TestCase("CHANGE_ME", "CHANGE_ME")]
    [TestCase("CHANGE_ME_AT_LEAST_32_CHARS_LONG_SECRET", "CHANGE_ME_AT_LEAST_32_CHARS_LONG_SECRET")]
    [TestCase("REPLACE_WITH_RANDOM", "REPLACE_WITH_RANDOM")]
    [TestCase(Secret, null)]
    [TestCase(Secret, "wrong")]
    [TestCase(Secret, Secret, true)]
    public async Task Denies_missing_ambiguous_or_placeholder_credentials_before_binding(
        string? configured, string? provided, bool duplicate = false)
    {
        await using var app = new Adapter(configured);
        using var client = app.CreateClient();
        client.DefaultRequestHeaders.Add("X-User-Role", "SuperAdmin");
        client.DefaultRequestHeaders.Add("X-User-Id", Guid.NewGuid().ToString());
        if (provided is not null)
        {
            client.DefaultRequestHeaders.Add(SecretHeader, provided);
            if (duplicate)
            {
                client.DefaultRequestHeaders.Add(SecretHeader, provided);
            }
        }

        using var response = await client.PostAsJsonAsync(Endpoint, new { });
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
    }

    [Test]
    public async Task Exposes_health_but_no_application_routes()
    {
        await using var app = new Adapter(Secret);
        using var client = app.CreateClient();
        foreach (var route in new[] { "/healthz", "/readyz" })
        {
            using var response = await client.GetAsync(route);
            Assert.That(response.IsSuccessStatusCode, Is.True, route);
        }

        foreach (var route in new[] { "/auth/login", "/ai/chat/stream", "/api/dialog", "/lessons" })
        {
            using var response = await client.PostAsJsonAsync(route, Request());
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), route);
        }
    }

    [Test]
    public async Task Rejects_invalid_input_for_authenticated_calls()
    {
        await using var app = new Adapter(Secret);
        using var client = app.CreateClient();
        client.DefaultRequestHeaders.Add(SecretHeader, Secret);
        foreach (var request in new[]
        {
            Request() with { Messages = [] },
            Request() with { Messages = [new("user", "message")] },
            Request() with { Messages = [new("system", "initial"), new("system", "override")] },
            Request() with { Model = " " },
            Request() with { MaxTokens = 0 },
        })
        {
            using var response = await client.PostAsJsonAsync(Endpoint, request);
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        }
    }

    [Test]
    [Platform(Exclude = "Win")]
    public async Task Authenticated_call_returns_final_answer_and_usage_without_exposing_worker_diagnostics()
    {
        using var worker = new StubWorker("""
            cat >/dev/null
            echo '{"type":"item.completed","item":{"type":"agent_message","id":"1","text":"partial"}}'
            echo '{"type":"item.completed","item":{"type":"agent_message","id":"2","text":"answer"}}'
            echo '{"type":"turn.completed","usage":{"input_tokens":9,"output_tokens":2}}'
            """);
        await using var app = new Adapter(Secret, worker.Executable);
        using var client = app.CreateClient();
        client.DefaultRequestHeaders.Add(SecretHeader, Secret);
        using var response = await client.PostAsJsonAsync(Endpoint, Request());
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var result = await response.Content.ReadFromJsonAsync<CompletionResponse>();
        Assert.That(result, Is.EqualTo(new CompletionResponse(new("assistant", "answer"), new(9, 2))));
    }

    [Test]
    [Platform(Exclude = "Win")]
    public async Task Worker_failure_does_not_expose_prompts_or_diagnostics()
    {
        using var worker = new StubWorker("cat >/dev/null\ncat instructions.txt >&2\necho 'private-detail' >&2\nexit 1");
        await using var app = new Adapter(Secret, worker.Executable);
        using var client = app.CreateClient();
        var logs = new WorkerLog();
        app.Services.GetRequiredService<ILoggerFactory>().AddProvider(logs);
        client.DefaultRequestHeaders.Add(SecretHeader, Secret);
        using var response = await client.PostAsJsonAsync(Endpoint, Request());
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadGateway));
        var body = await response.Content.ReadAsStringAsync();
        Assert.That(logs.Entries, Is.Not.Empty);
        Assert.That(body + string.Join('\n', logs.Entries),
            Does.Not.Contain("instructions").And.Not.Contain("private-detail").And.Not.Contain(Secret));
    }

    private sealed class WorkerLog : ILoggerProvider, ILogger
    {
        public ConcurrentQueue<string> Entries { get; } = new();
        public ILogger CreateLogger(string categoryName) => this;
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
            => Entries.Enqueue(formatter(state, exception) + exception);
        public void Dispose() { }
    }
}
