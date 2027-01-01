# OpenAI · whisper-1

Транскрипция аудио. Конфигурация проверена по исходному коду 25 ноября 2026 года. На платформе задайте `WHISPER_SELF_HOSTED=false`, `WHISPER_MODEL=whisper-1` и `WHISPER_API_URL=https://api.openai.com/v1/audio/transcriptions`. Укажите ключ OpenAI для распознавания в [серверной переменной](../../.env.example) `WHISPER_API_KEY`. Модуль AI использует его для авторизации Bearer.

Если отдельный ключ не задан, при `OPENAI_PROVIDER=OpenAi` или `OPENAI_PROVIDER=OPENAI_CODEX` модуль использует `OPENAI_API_KEY`. Вход в Codex CLI сам по себе не даёт ключа для распознавания. При `OPENAI_PROVIDER=F5Ai` для облачной транскрипции обязателен отдельный `WHISPER_API_KEY`. Без него операция завершается до отправки файла, ключ F5 AI остаётся у текстового провайдера.

Для [собственного сервера Whisper](whisper-cpp-base.md) включите `WHISPER_SELF_HOSTED=true`. В этом режиме ключи провайдеров не передаются.

[Реализация](../../backend/modules/Ai/Features/Transcription/Services/Implementation/WhisperTranscriptionService.cs) · [Контракт операции](../../backend/modules/Ai/Features/Transcription/Services/Implementation/WhisperTranscriptionService.api.md) · [Документация провайдера](https://developers.openai.com/api/docs/guides/speech-to-text).

## Стенд для встреч

При наличии `DEMO_TRANSCRIPTION_KEY` [стенд](../../backend/demo-preview/Infrastructure/Providers.api.md) принимает короткую запись WAV и вызывает серверный адаптер. Без отдельного ключа распознаванием управляет браузер. 23 декабря 2026 года проверены выбор конфигурации, ошибка при отсутствии ключа и голосовой ввод в Chrome. Внешний запрос к whisper-1 в этой проверке не выполнялся.
