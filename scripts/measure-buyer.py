"""Compare the checked-out buyer with the frozen baseline using only deterministic, in-memory AI responses."""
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
    tree = subprocess.check_output(["git", "ls-tree", "-r", "--name-only", BASELINE, "backend"], cwd=ROOT, text=True)
    project, = [Path(path) for path in tree.splitlines() if Path(path).name == "Sellevate.Ai.csproj"]
    subprocess.run(["git", "archive", "-o", archive, BASELINE, project.parent, "backend/building-blocks", TESTS, ".editorconfig"],
                   cwd=ROOT, check=True)
    subprocess.run(["tar", "-xf", archive], cwd=folder, check=True)
    directory = folder / RESEARCH
    for file in ("BuyerBenchmark.cs", "BuyerMongoLoad.cs"):
        shutil.copyfile(ROOT / RESEARCH / file, directory / file)
    # Keep the original service graph and session interface. Share the in-memory transport on both versions.
    fixture = directory / "BuyerProbe.cs"
    old = fixture.read_text()
    current = (ROOT / RESEARCH / fixture.name).read_text()
    constructor = "    internal BuyerProbe("
    services = "        var chat = "
    transport = "internal sealed record VoiceSample"
    fixture.write_text(old[:old.index(constructor)] + current[current.index(constructor):current.index(services)]
                       + old[old.index(services):old.index(transport)] + current[current.index(transport):])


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
    parser.add_argument("--mongo-only", type=int, help="Run parallel practice on an isolated local MongoDB port")
    args = parser.parse_args()
    if args.mongo_only is not None and not 1024 <= args.mongo_only <= 65535:
        parser.error("Invalid local port")
    output = args.output.resolve()
    output.mkdir(parents=True, exist_ok=False)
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
        runs = []
        for iteration in range(5):
            for version in (list(assemblies) if iteration % 2 == 0 else list(reversed(assemblies))):
                folder = output / version
                measure(assemblies[version], folder, "BuyerBenchmark.MeasureServer")
                result = json.loads((folder / "server.json").read_text())
                runs.append(dict(iteration=iteration + 1, version=version, voice=result["voice"]))
                save(output / "timing.json", runs)
        measure(assemblies["after"], output / "after", "BuyerShowcase.MeasureStorage")


if __name__ == "__main__":
    main()
