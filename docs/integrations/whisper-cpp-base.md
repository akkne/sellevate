# whisper.cpp · base

Локальный стенд распознаёт русскую речь многоязычной моделью Whisper base. Проверена версия сервера whisper.cpp v1.9.6 и файл `ggml-base.bin` с опубликованной SHA-1 `465707469ff3a37a2b9b8d8f89f2f99de7299dac`. [Версия сервера](https://github.com/ggml-org/whisper.cpp/tree/v1.9.6/examples/server) · [Контрольные суммы моделей](https://github.com/ggml-org/whisper.cpp/blob/v1.9.6/models/README.md)

Запустите `whisper-server` с моделью, параметрами `--host 127.0.0.1 --port 15011 --inference-path /v1/audio/transcriptions --convert -l ru` и доступным в PATH исполняемым файлом ffmpeg. В окружении `api` задайте `WHISPER_SELF_HOSTED=true` и `WHISPER_MODEL=base`. Значение `WHISPER_API_URL` зависит от того, где запущен `Sellevate.Api`.

| Размещение | Адрес распознавания |
| --- | --- |
| API и Whisper на одном хосте без контейнеров | `http://127.0.0.1:15011/v1/audio/transcriptions` |
| API в Docker Desktop, Whisper на хосте | `http://host.docker.internal:15011/v1/audio/transcriptions` |
| Оба процесса в [профиле сайта](../../infra/README.md#профиль-работающего-сайта) | `http://whisper:15011/v1/audio/transcriptions` |

При другом размещении укажите закрытый адрес, доступный из `api`. В режиме `WHISPER_SELF_HOSTED=true` модуль AI отправляет запись без ключей `WHISPER_API_KEY` и `OPENAI_API_KEY`.

Приложение принимает записи до 25 МиБ. Оно отправляет файл, название модели, язык и формат `verbose_json`. Ответ содержит текст и, если сервер определил язык, поле `language`. Паузы, имена и суммы могут распознаваться неточно. Ученик просматривает результат перед отправкой. В оценку передаётся только окончательный текст. [Адаптер и контракт операции](../../backend/modules/Ai/Features/Transcription/Services/Implementation/WhisperTranscriptionService.api.md)

## История демонстрации

23 декабря 2026 года распознавание whisper.cpp убрано из [стенда для встреч](../decisions/0073-astra-showcase.md). Для него используются возможности браузера либо отдельная серверная транскрипция. Конфигурация рабочей платформы не менялась.
