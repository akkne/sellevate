using System.Collections.Frozen;
using System.Net;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.Primitives;

namespace Sellevate.Demo.Infrastructure;

/// <summary>Serves an immutable snapshot of the Vite build and validates access to the demo endpoints.</summary>
internal sealed class Preview
{
    private const string Policy = "default-src 'none'; script-src 'self'; style-src 'self' 'unsafe-inline'; " +
        "img-src 'self' data:; font-src 'self'; media-src 'self' blob:; connect-src 'self'; " +
        "form-action 'none'; base-uri 'none'; frame-ancestors 'none'";
    private readonly FrozenDictionary<string, (byte[] Bytes, string Type)> _assets;
    private readonly SemaphoreSlim _slots = new(3);

    public Preview(string root)
    {
        var files = new Dictionary<string, (byte[], string)>(StringComparer.Ordinal)
        {
            ["/"] = (File.ReadAllBytes(Path.Combine(root, "index.html")), "text/html; charset=utf-8"),
            ["/logo.svg"] = (File.ReadAllBytes(Path.Combine(root, "logo.svg")), "image/svg+xml"),
        };
        var types = new FileExtensionContentTypeProvider();
        foreach (var dir in new[] { "assets", "skill-covers" })
        {
            foreach (var file in Directory.EnumerateFiles(Path.Combine(root, dir)))
            {
                if (Path.GetExtension(file) is ".js" or ".css" or ".svg" or ".png" or ".webp" or ".woff2" &&
                    types.TryGetContentType(file, out var type) && !File.GetAttributes(file).HasFlag(FileAttributes.ReparsePoint))
                {
                    files.Add("/" + dir + "/" + Path.GetFileName(file), (File.ReadAllBytes(file), type));
                }
            }
        }
        _assets = files.ToFrozenDictionary();
    }

    public async Task Handle(HttpContext context, RequestDelegate next)
    {
        var request = context.Request;
        var response = context.Response;
        var headers = response.Headers;
        headers.CacheControl = "no-store";
        headers.ContentSecurityPolicy = Policy;
        headers.XContentTypeOptions = "nosniff";
        headers["Permissions-Policy"] = "microphone=(self), camera=(), geolocation=()";
        headers["Cross-Origin-Resource-Policy"] = "same-origin";
        headers["Referrer-Policy"] = "no-referrer";
        headers["X-Sellevate-Demo"] = "astra";
        var host = $"127.0.0.1:{context.Connection.LocalPort}";
        var origin = $"http://{host}";
        var path = request.Path.Value ?? "";
        if (!IPAddress.Loopback.Equals(context.Connection.RemoteIpAddress) || request.Host.Value != host ||
            !StringValues.IsNullOrEmpty(request.Headers.Origin) && request.Headers.Origin != origin)
        {
            response.StatusCode = 403;
            return;
        }

        if (request.Method is "GET" or "HEAD" && _assets.TryGetValue(path, out var asset))
        {
            response.ContentType = asset.Type;
            response.ContentLength = asset.Bytes.Length;
            if (request.Method == "GET")
            {
                await response.Body.WriteAsync(asset.Bytes, context.RequestAborted);
            }
            return;
        }
        if (path == "/api/status" && request.Method == "GET")
        {
            await next(context);
            return;
        }
        if (request.Method != "POST" || context.GetEndpoint() is null)
        {
            response.StatusCode = 404;
            return;
        }
        if (request.Headers.Origin != origin || request.Headers["X-Sellevate-Demo"] != "1")
        {
            response.StatusCode = 403;
            return;
        }
        var wave = path.StartsWith("/api/transcribe/", StringComparison.Ordinal);
        if (request.ContentType != (wave ? "audio/wav" : "application/json"))
        {
            response.StatusCode = 415;
            return;
        }
        if (request.ContentLength is not > 0 || request.ContentLength > (wave ? 960044 : 240000))
        {
            response.StatusCode = 413;
            return;
        }
        if (!_slots.Wait(0))
        {
            response.StatusCode = 429;
            return;
        }
        try
        {
            await next(context);
        }
        catch (Exception error) when (!response.HasStarted && !context.RequestAborted.IsCancellationRequested)
        {
            response.StatusCode = error switch
            {
                InvalidExercise or BadHttpRequestException => 400,
                LimitReached => 429,
                _ => 503,
            };
            if (response.StatusCode == 503)
            {
                Console.Error.WriteLine($"Сервис временно недоступен ({error.GetType().Name}).");
            }
        }
        finally
        {
            _slots.Release();
        }
    }
}
