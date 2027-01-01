#!/usr/bin/env python3
"""Check metering at the AI module's provider boundary, including the private Codex adapter."""
from __future__ import annotations

import re
import sys
from pathlib import Path

from lib_csharp_source import enumerate_source_files, is_skipped, iterate_code_lines

REPOSITORY_ROOT = Path(__file__).resolve().parents[1]
AI = "backend/modules/Ai"
PROVIDER_CLIENT_PATTERN = re.compile(
    r'\b(?:CreateClient|AddHttpClient)\s*\(\s*(?:"(?:OpenAI|YandexTts|FishAudio|Deepgram|Whisper|Codex)"'
    r'|(?:\w+\.)*(?:OpenAi|YandexTts|FishAudio|Deepgram|Whisper|Codex)ClientName\b)'
    r'|\bPromptProviderClient\s*\.\s*Create\s*\(',
    re.IGNORECASE,
)
PROVIDER_HOST_PATTERN = re.compile(
    r"\b(?:api\.openai\.com|tts\.api\.cloud\.yandex\.net|api\.fish\.audio|api\.deepgram\.com|api\.f5ai\.ru)\b",
    re.IGNORECASE,
)
METERED_PROVIDER_CALLERS = {
    f"{AI}/Features/Dialog/Services/Implementation/OpenAiChatService.cs": "Llm",
    f"{AI}/Features/Evaluation/Services/Implementation/AiEvaluationStrategyBase.cs": "Llm",
    f"{AI}/Features/Transcription/Services/Implementation/WhisperTranscriptionService.cs": "Speech",
    f"{AI}/Features/Voice/Services/Implementation/YandexTtsService.cs": "Speech",
    f"{AI}/Features/Voice/Services/Implementation/FishAudioTtsService.cs": "Speech",
}
# Only the adapter chooses a named text client. Sending requests belongs to the metered callers.
TRANSPORT = f"{AI}/Infrastructure/Http/PromptProviderClient.cs"
REGISTRATION = f"{AI}/Infrastructure/Http/UpstreamHttpClientServiceCollectionExtensions.cs"
WARMUP = f"{AI}/Infrastructure/Http/UpstreamConnectionWarmup.cs"
DEMO_REGISTRATION = "backend/demo-preview/Infrastructure/Providers.cs"


def check_source(relative: str, text: str):
    code = "\n".join(line for _, line in iterate_code_lines(text))
    if kind := METERED_PROVIDER_CALLERS.get(relative):
        required = ["IAiSpendMeter", f"Record{kind}UsageAsync"]
        if kind == "Llm":
            required.append("EnsureLlmAllowanceAsync")
        for identifier in required:
            if not re.search(rf"\b{identifier}\b", code):
                yield f"{relative}: пропущена проверка или запись расхода {identifier}"
        return

    if relative in {TRANSPORT, REGISTRATION}:
        if re.search(r"\.(?:Send|Get|Post|Put|Patch|Delete)(?:AsJson)?Async\s*\(", code):
            yield f"{relative}: транспорт не должен сам выполнять платные запросы"
        return
    if relative == WARMUP:
        if "HttpMethod.Head" not in code or re.search(r"HttpMethod\.(?!Head\b)|\.\w*Post\w*Async\s*\(", code):
            yield f"{relative}: прогрев допускает только HEAD"
        return

    # Inspect literals for provider names and domains. A newline cannot hide a split call.
    source = "\n".join("" if line.lstrip().startswith("//") else line for line in text.splitlines())
    if relative == DEMO_REGISTRATION:
        # The isolated preview registers a local handler. A direct provider call is still forbidden.
        if "AddScoped<IAiSpendMeter>" not in code or "new InProcessCodex(" not in code:
            yield f"{relative}: демонстрация должна регистрировать учёт расхода и локальный адаптер"
        source = source.replace('AddHttpClient("Codex",', '', 1)
    patterns = [PROVIDER_CLIENT_PATTERN]
    if not relative.startswith(f"{AI}/Infrastructure/Configuration/"):
        patterns.append(PROVIDER_HOST_PATTERN)
    for pattern in patterns:
        for match in pattern.finditer(source):
            line = source.count("\n", 0, match.start()) + 1
            yield f"{relative}:{line}: обращение к провайдеру в обход модуля AI и IAiSpendMeter"


def scan(paths: list[Path]) -> list[str]:
    violations: list[str] = []
    for root in paths:
        for path in enumerate_source_files(root):
            if is_skipped(path) or any(part.endswith(".Tests") for part in path.parts):
                continue
            relative = (path.relative_to(REPOSITORY_ROOT) if path.is_relative_to(REPOSITORY_ROOT) else path).as_posix()
            violations.extend(check_source(relative, path.read_text(encoding="utf-8-sig")))

    for allowed in sorted(set(METERED_PROVIDER_CALLERS) | {TRANSPORT, REGISTRATION, WARMUP, DEMO_REGISTRATION}):
        if not (REPOSITORY_ROOT / allowed).is_file():
            violations.append(f"{allowed}: путь в списке обработчиков AI устарел")
    return violations


def main() -> int:
    roots = [Path(argument).resolve() for argument in sys.argv[1:]] or [REPOSITORY_ROOT / "backend"]
    violations = scan(roots)
    for violation in violations:
        print(violation)
    print(f"ai-provider-lint: {len(violations)} violation(s)." if violations else "ai-provider-lint: clean.")
    return int(bool(violations))


if __name__ == "__main__":
    raise SystemExit(main())
