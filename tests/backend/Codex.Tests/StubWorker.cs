namespace Sellevate.Codex.Tests;

/// <summary>Writes synthetic Codex JSONL to exercise the SDK without the CLI or provider.</summary>
internal sealed class StubWorker : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("codex-test-");

    public string Executable => Path.Combine(_directory.FullName, "synthetic");

    public StubWorker(string script)
    {
        File.WriteAllText(Executable, "#!/bin/sh\nset -eu\n" + script);
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(Executable, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        }
    }

    public void Dispose() => _directory.Delete(recursive: true);
}
