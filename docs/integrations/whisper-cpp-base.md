# whisper.cpp · base

Локальный стенд распознаёт русскую речь многоязычной моделью Whisper base. Проверена версия сервера whisper.cpp v1.9.6 и файл `ggml-base.bin` с опубликованной SHA-1 `465707469ff3a37a2b9b8d8f89f2f99de7299dac`. [Версия сервера](https://github.com/ggml-org/whisper.cpp/tree/v1.9.6/examples/server) · [Контрольные суммы моделей](https://github.com/ggml-org/whisper.cpp/blob/v1.9.6/models/README.md)

Запустите `whisper-server` с моделью, параметрами `--host 127.0.0.1 --port 15011 --inference-path /v1/audio/transcriptions --convert -l ru` и доступным в PATH исполняемым файлом ffmpeg. В Docker Desktop задайте AI-сервису `WHISPER_SELF_HOSTED=true`, `WHISPER_MODEL=base` и `WHISPER_API_URL=http://host.docker.internal:15011/v1/audio/transcriptions`. При другом размещении укажите закрытый адрес, доступный AI-сервису.

Приложение принимает записи до 25 МиБ. Оно отправляет файл, название модели, язык и формат `verbose_json`. Ответ содержит текст и, если сервер определил язык, поле `language`. Паузы, имена и суммы могут распознаваться неточно. Ученик просматривает результат перед отправкой. В оценку передаётся только окончательный текст. [Адаптер и контракт операции](../../backend/ai-service/Ai/Features/Transcription/Services/Implementation/WhisperTranscriptionService.api.md)

## Демонстрация на одном компьютере

В [режиме показа](../demo/README.md) отдельный [адаптер](../../backend/demo-preview/voice.mjs) передаёт PCM через стандартный ввод `whisper-cli` версии 1.9.6. Используются та же модель base, русский язык и до трёх потоков CPU. Процесс работает с одной записью за раз, выводит текст через стандартный вывод и завершается. Стенд не требует HTTP-сервера модели или ключа API. Воспроизведение заранее подготовленных синтетических реплик и оценивание по словам не используют Whisper.
