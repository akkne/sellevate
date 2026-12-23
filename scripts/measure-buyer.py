"""Compare the checked-out buyer with the frozen baseline. Never contacts a hosted AI."""
import argparse
import json
import os
import shutil
import subprocess
from pathlib import Path
from tempfile import TemporaryDirectory

ROOT = Path(__file__).resolve().parents[1]
BASELINE = "ca88c6a4e3635c6108a93f7337fafead8340f219"
TESTS = Path("tests/backend/Ai.Tests")
RESEARCH = TESTS / "Research"


def baseline(folder):
    archive = folder / "base.tar"
    subprocess.run(["git", "archive", "-o", archive, BASELINE, "backend/ai-service", "backend/building-blocks", TESTS, ".editorconfig"],
                   cwd=ROOT, check=True)
    subprocess.run(["tar", "-xf", archive], cwd=folder, check=True)
    directory = folder / RESEARCH
    for file in ("BuyerTransfer.cs", "BuyerVoiceExchange.cs", "BuyerMongoLoad.cs"):
        shutil.copyfile(ROOT / RESEARCH / file, directory / file)
    # Keep both versions on the same pair of equal-length SSE payloads. No service code is patched.
    fixture = directory / "BuyerProbe.cs"
    source = fixture.read_text()
    candidate = (ROOT / RESEARCH / fixture.name).read_text()
    extra = candidate[candidate.index("    internal bool AlternateSpeech"):candidate.index("    internal string SystemPrompt")]
    marker = "    internal string SystemPrompt"
    source = source.replace(marker, extra + marker)
    source = source.replace("var stream = string.Concat(RawReply.Chunk",
                            "var spoken = AlternateSpeech && Calls % 2 == 0 ? AlternateReply : Answer;\n"
                            "        var stream = string.Concat(spoken.Chunk")
    # The optional live voice test needs the same loopback stream and local speech router on both builds.
    start = '            if (payload["stream"]?.GetValue<bool>() == true)'
    stop = "            var response = await CompleteLocallyAsync(payload, cancellationToken);"
    source = source.replace(stop, candidate[candidate.index(start):candidate.index(stop)] + stop)
    source = source.replace("bool withOrganization = false)", "bool withOrganization = false, ITtsRouter? speech = null)")
    source = source.replace("_sessions, chat, tts, NullLogger", "_sessions, chat, speech ?? tts, NullLogger")
    require_markers = ("var spoken = AlternateSpeech", "using var forward", "speech ?? tts", "ITtsRouter? speech")
    if any(marker not in source for marker in require_markers):
        raise ValueError("Check baseline fixture compatibility.")
    fixture.write_text(source)
    fixture = directory / "BuyerBenchmark.cs"
    marker = "await minute.StartAsync();"
    fixture.write_text(fixture.read_text().replace(marker, marker + "\n        minute.Transport.AlternateSpeech = true;"))


def build(root):
    subprocess.run(["dotnet", "build", TESTS, "-c", "Release"], cwd=root, check=True)
    return root / TESTS / "bin/Release/net9.0/Sellevate.Ai.Tests.dll"


def measure(assembly, output, test):
    environment = {**os.environ, "BUYER_RESULTS": str(output)}
    subprocess.run(["dotnet", "vstest", assembly,
                    f"--TestCaseFilter:FullyQualifiedName=Sellevate.Ai.Tests.Research.{test}"],
                   cwd=ROOT, env=environment, check=True)


def save(path, data):
    path.write_text(json.dumps(data, ensure_ascii=False, indent=2) + "\n")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("output", type=Path, help="A new, empty results directory")
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--simulate", action="store_true", help="Also call a local model on 127.0.0.1:49387")
    mode.add_argument("--speech-only", action="store_true", help="Only run local streaming and macOS Milena speech synthesis")
    mode.add_argument("--mongo-only", type=int, help="Run parallel practice on an isolated local MongoDB port")
    mode.add_argument("--catalog-only", action="store_const", dest="study", const="BuyerCatalogStudy.Run",
                      help="Run the two-turn study of all 100 scenarios on the local model")
    mode.add_argument("--levels-only", action="store_const", dest="study", const="BuyerLevelStudy.Run",
                      help="Run the same extended script on all five levels locally")
    mode.add_argument("--personas-only", action="store_const", dest="study", const="BuyerPersonaStudy.Run",
                      help="Compare 50 characters in one shared local conversation")
    mode.add_argument("--workshop-only", action="store_const", dest="study", const="BuyerPersonaStudy.RunWorkshop",
                      help="Check all characters in the shared workshop dialogue on the local model")
    mode.add_argument("--laundry-only", action="store_const", dest="study", const="BuyerPersonaStudy.RunLaundry",
                      help="Check all character questions in a new offer to a chain of salons")
    args = parser.parse_args()
    if args.mongo_only is not None and not 1024 <= args.mongo_only <= 65535:
        parser.error("Invalid local port")
    output = args.output.resolve()
    output.mkdir(parents=True, exist_ok=False)
    if args.study:
        measure(build(ROOT), output / "after", args.study)
        return
    with TemporaryDirectory() as work:
        old = Path(work).resolve()
        baseline(old)
        assemblies = {"before": build(old), "after": build(ROOT)}
        if args.mongo_only is not None:
            os.environ["BUYER_MONGO_PORT"] = str(args.mongo_only)
            runs = []
            for iteration in range(3):
                for version in (list(assemblies) if iteration % 2 == 0 else list(reversed(assemblies))):
                    folder = output / version
                    measure(assemblies[version], folder, "BuyerMongoLoad.Run")
                    result = json.loads((folder / "mongo.json").read_text())
                    runs.append(dict(iteration=iteration + 1, version=version, **result))
                    save(output / "mongo.json", runs)
            return
        if args.speech_only:
            for version, assembly in assemblies.items():
                measure(assembly, output / version, "BuyerVoiceExchange.Run")
            return
        runs = []
        for iteration in range(5):
            for version in (list(assemblies) if iteration % 2 == 0 else list(reversed(assemblies))):
                folder = output / version
                measure(assemblies[version], folder, "BuyerBenchmark.MeasureServer")
                result = json.loads((folder / "server.json").read_text())
                runs.append(dict(iteration=iteration + 1, version=version, voice=result["voice"]))
                save(output / "timing.json", runs)
        measure(assemblies["after"], output / "after", "BuyerShowcase.MeasureStorage")
        if args.simulate:
            for test in ("BuyerBenchmark.Simulate", "BuyerTransfer.Run"):
                for version, assembly in assemblies.items():
                    measure(assembly, output / version, test)
            measure(assemblies["after"], output / "after", "BuyerShowcase.Record")


if __name__ == "__main__":
    main()
