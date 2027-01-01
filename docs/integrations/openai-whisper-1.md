# OpenAI · whisper-1

Транскрипция аудио. Конфигурация проверена по исходному коду 25 ноября 2026 года. Поддерживается в конфигурации по умолчанию при наличии ключа. Авторизация — Bearer.

[Реализация](../../backend/ai-service/Ai/Features/Transcription/Services/Implementation/WhisperTranscriptionService.cs) · [Контракт операции](../../backend/ai-service/Ai/Features/Transcription/Services/Implementation/WhisperTranscriptionService.api.md) · [Документация провайдера](https://developers.openai.com/api/docs/guides/speech-to-text).

## Стенд для встреч

При наличии `DEMO_TRANSCRIPTION_KEY` [стенд](../../backend/demo-preview/Infrastructure/Providers.api.md) принимает короткую запись WAV и вызывает серверный адаптер. Без отдельного ключа распознаванием управляет браузер. 23 декабря 2026 года проверены выбор конфигурации, ошибка при отсутствии ключа и голосовой ввод в Chrome. Внешний запрос к whisper-1 в этой проверке не выполнялся.
