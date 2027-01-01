using System.Net;
using System.Text.Json.Serialization;
using Sellevate.Ai.Features.Voice.Services.Abstract;
using Sellevate.Demo;
using Sellevate.Demo.Infrastructure;

var root = Path.GetFullPath(".local-run");
var port = args is [var first] && int.TryParse(first, out var number) ? number : 4178;
var builder = WebApplication.CreateSlimBuilder();
builder.Logging.ClearProviders();
builder.Configuration.Sources.Clear();
builder.WebHost.ConfigureKestrel(server =>
{
    server.AddServerHeader = false;
    server.Listen(IPAddress.Loopback, port);
    server.Limits.MaxRequestBodySize = 960044;
    server.Limits.RequestHeadersTimeout = TimeSpan.FromSeconds(10);
});
builder.Services.ConfigureHttpJsonOptions(config =>
{
    config.SerializerOptions.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow;
    config.SerializerOptions.MaxDepth = 8;
    config.SerializerOptions.RespectRequiredConstructorParameters = true;
});
Providers.Register(builder.Services);
builder.Services.AddSingleton(new Library(Path.Combine(root, "reference.json")));
builder.Services.AddSingleton<Speech>();
builder.Services.AddScoped<Training>();

var app = builder.Build();
var preview = new Preview(Path.Combine(root, "demo"));
app.UseRouting();
app.Use(preview.Handle);
app.MapGet("/api/status", (ITtsRouter voice) => Results.Ok(new
{
    model = Providers.Model,
    voice = voice.IsConfigured,
    transcription = Speech.Managed ? "service" : "browser",
}));
app.MapPost("/api/dialog", (Conversation data, Training trainer, CancellationToken token) => trainer.Speak(data, token));
app.MapPost("/api/review", (Conversation data, Training trainer, CancellationToken token) => trainer.Assess(data, token))
    .WithMetadata(OutputContracts.Review);
app.MapPost("/api/lesson", (WrittenAnswer data, Training trainer, CancellationToken token) => trainer.Check(data, token))
    .WithMetadata(OutputContracts.Feedback);
app.MapPost("/api/knowledge", (KnowledgeQuestion data, Training trainer, CancellationToken token) => trainer.Search(data, token))
    .WithMetadata(OutputContracts.Sources);
app.MapPost("/api/speech", (Utterance data, Speech speech, ITtsRouter voice, Meter meter, Library library, CancellationToken token)
    => speech.Render(data, voice, meter, library, token));
app.MapPost("/api/transcribe/{industry}", Speech.Transcribe);
await app.StartAsync();
Console.WriteLine($"Демоверсия Sellevate · {app.Urls.Single()}");
await app.WaitForShutdownAsync();
