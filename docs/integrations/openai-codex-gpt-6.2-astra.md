# OpenAI Codex · gpt-6.2-astra

Активный провайдер текстовых промптов. Модель по умолчанию — `gpt-6.2-astra`, уровень рассуждения — `high`. Идентификатор и уровень сверены с каталогом локального CLI 0.172.0 25 ноября 2026 года. Доступ определяет аккаунт Codex.

[Контракт и параметры запуска](../../backend/codex-service/Codex/Infrastructure/CodexCompletionService.api.md) · [Реализация](../../backend/codex-service/Codex/Infrastructure/CodexCompletionService.cs)

### Локальный профиль голосовой практики

В тренировочных звонках и голосовых диалогах упражнений отвечает `gpt-6.2-sol`. Текстовый чат и оценка используют `gpt-6.2-astra`. Рабочий процесс Codex в этом профиле получает общий уровень рассуждения `low`. Озвучка требует ключа `FISH_AUDIO_API_KEY` в локальном окружении. Для распознавания нужен [сервер Whisper на порту 15011](whisper-cpp-base.md).

```sh
docker compose -f compose.yaml -f docker-compose.local.yml -f docker-compose.practice-local.yml up -d --build
```

По умолчанию профиль использует сервис Codex из Compose. Для работающего на Mac процесса задайте `PRACTICE_CODEX_URL=http://host.docker.internal:15010/` в локальном `.env`. Хостовый процесс запускается с `Codex__ReasoningEffort=low` и тем же межсервисным ключом, что и AI-сервис.
