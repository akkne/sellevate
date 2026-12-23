# Fish Audio S2.1 Pro Free

Действующая модель `s2.1-pro-free` озвучивает реплики AI-собеседника. Для подключения задайте `TTS_PROVIDER=fish`, `FISH_AUDIO_API_KEY` и включите голос в нужном режиме диалога. Fish получает целую реплику одним запросом. Собеседник говорит одним голосом на протяжении звонка. Проверка пользовательского сценария определяет роль ИИ и сохраняет результат в сессии. Для звонка в компанию или по назначению учитывается описание собеседника. Значение `male` выбирает [русский мужской голос](https://fish.audio/ru/m/c0ef3e40b2594095b5712a8007367f76/), `female` — женский. Готовому сценарию «У нас уже есть таблица» соответствует Ирина, руководитель отдела продаж, и значение `female` в поле `VoiceId` режима. Если сценарий двусмыслен, используется голос режима. По умолчанию используется «Спокойный Женский Голос» (`9cc4883d4bbe4276bb67584db3cd117b`). Для другого диктора укажите в режиме Fish Audio reference ID из 32 шестнадцатеричных цифр.

[Адаптер](../../backend/ai-service/Ai/Features/Voice/Services/Implementation/FishAudioTtsService.cs) · [Контракт](../../backend/ai-service/Ai/Features/Voice/Services/Implementation/FishAudioTtsService.api.md) · [Документация Fish Audio](https://docs.fish.audio/api-reference/endpoint/openapi-v1/text-to-speech) · [Тарифы](https://docs.fish.audio/developer-guide/models-pricing/pricing-and-rate-limits). Проверено 27 ноября 2026 года.

## Стенд для встреч

[Демонстрация](../../backend/demo-preview/Infrastructure/Providers.api.md) использует этот же адаптер и `FISH_AUDIO_API_KEY`. Голос привязан к роли вымышленного собеседника. Сервер проверяет подпись текста, возвращённого Astra, и выдаёт WAV без кэширования. Проверено 23 декабря 2026 года на репликах из голосового звонка.
