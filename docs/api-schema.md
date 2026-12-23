# Контракт API

`GET /admin/lessons` возвращает для каждого урока `assignmentReference` — ссылку на материал для нового задания. Значение `null` означает, что урок ещё не опубликован.

Клиент работает через шлюз. В локальном профиле базовый адрес — `http://localhost:5001`. В production внешний адрес задают `DOMAIN` и настройка клиента. Маршруты сохраняют исходные имена. Клиент передаёт короткоживущий access token через `Authorization: Bearer`; identity обновляет сессию по refresh cookie. Браузер отправляет cookie на разрешённый origin.

## Реализованные маршруты

Таблицы получены из атрибутов контроллеров сервисов. OpenAPI содержит параметры, объявленные модели запросов и ответов. Для методов с нетипизированным `IActionResult` уточняйте вариант ответа по реализации и тесту. Пометка «По конфигурации сервиса» означает, что атрибут метода не задаёт явную политику. Внутренние маршруты вызываются между сервисами. Публичную доступность определяет [таблица шлюза](../backend/gateway/Gateway/appsettings.json).

| Владелец | Маршруты и доступ | Тела и параметры |
| --- | --- | --- |
| Диалоги, оценка, квоты и голос | [ai](contracts/http/ai.md) | [OpenAPI](contracts/http/ai.json) |
| Исполнение текстовых промптов | [codex](contracts/http/codex.md) | [OpenAPI](contracts/http/codex.json) |
| События и метрики | [analytics](contracts/http/analytics.md) | [OpenAPI](contracts/http/analytics.json) |
| Компании и контакты | [company](contracts/http/company.md) | [OpenAPI](contracts/http/company.json) |
| Достижения и баллы | [gamification](contracts/http/gamification.md) | [OpenAPI](contracts/http/gamification.json) |
| Вход, профиль, роли и приглашения | [identity](contracts/http/identity.md) | [OpenAPI](contracts/http/identity.json) |
| Уроки, программы и назначения | [learning](contracts/http/learning.md) | [OpenAPI](contracts/http/learning.json) |
| Уведомления | [notification](contracts/http/notification.md) | [OpenAPI](contracts/http/notification.json) |
| Организации и заявки на демо | [organization](contracts/http/organization.md) | [OpenAPI](contracts/http/organization.json) |
| Сообщения, друзья и обсуждения | [social](contracts/http/social.md) | [OpenAPI](contracts/http/social.json) |

## Управление командами

`POST /organizations` создаёт команду с правами `SuperAdmin`. В Identity для этой же роли `GET /admin/platform/team-memberships` возвращает активный состав, а `GET /admin/users` предоставляет реестр пользователей. `PUT /admin/platform/users/{userId}/team` принимает `organizationId` и `role`. Для сотрудника передают `Manager`, для руководителя — `TenancyAdmin`. Перевод и повторное назначение сохраняют историю. `DELETE /admin/platform/users/{userId}/team` снимает назначение. Успешная запись возвращает 204, неизвестный аккаунт или команда — 404, приостановленная команда — 403, неподдерживаемая роль — 400.

## Примеры и ошибки

`POST /auth/login` принимает JSON с полями `email` и `password`. Успешный ответ содержит `accessToken`, идентификатор пользователя и сведения о членстве. Ошибка авторизации на самом входе остаётся ошибкой формы. Для защищённого запроса с истёкшим токеном клиент один раз обновляет сессию.

`GET /skills/{slug}/lessons` возвращает 404 для неизвестного навыка и пустой массив для существующего без уроков. Попытка упражнения принимается на сервере, правильный ответ передаётся после отправки. Пропуск записывает попытку с нулём без обращения к модели.

Ошибки валидации, авторизации и отказ внешнего провайдера имеют разные HTTP-коды. Параметры страниц и фильтров зависят от операции. Повторяемость фоновых назначений обеспечивают ключи данных и состояние сценария. Список операций, несовместимых с повторной оплатой, и правила повторов описаны в [материалах](product/generation.md).

После изменения DTO или маршрута запустите [обновление схем](../scripts/refresh-contracts.sh). CI сверяет результат побайтно.

В Learning список `GET /techniques`, метаданные `/techniques/meta`, чтение `/techniques/{slug}` и отметка `/techniques/{slug}/seen` учитывают выдачу материалов текущему сотруднику и его организацию. Поле карточки `teamSource` содержит название урока или назначения для командной техники. Для библиотечных карточек значение равно `null`.

`POST /techniques/recommend` принимает `goal` (1–500 символов), `language` (`ru` или `en`) и необязательные `tags` и `teamOnly`. Learning возвращает `{ "technique": <карточка>, "reason": <объяснение> }`. Если подходящей техники нет, оба поля равны `null`. При исчерпании квоты сервис возвращает 429, при временной недоступности ИИ или некорректном ответе модели — 503. Внутренний `POST /ai/chat/text` принимает `systemPrompt` и `userPrompt`, передаёт их настроенному текстовому провайдеру и возвращает `content`. Расход относится к текущей учебной области.

`GET /memberships/team` возвращает действующему участнику имена, идентификаторы и признак руководителя в его организации. `POST /chat/team-conversations` с полем `colleagueId` открывает личный чат сотрудника с руководителем. Social проверяет обоих участников через Identity. [Решение о доступе](decisions/0063-team-chat.md).

После успешного `POST /exercises/{exerciseId}/submit` путь обучения и `GET /assignments/active` возвращают сохранённый результат. В `GET /skills/progress-summary` поле `completedLessonCount` учитывает все пройденные пользователем уроки в текущей организации. Поля `completedSkillCount` и `totalSkillCount` относятся к выбранным навыкам.

`POST /exercises/{exerciseId}/submit` принимает набранный или распознанный текст в `answer.text`. У упражнений `free_text` с `practice_mode=voice_or_text` пропуск либо пустой текст возвращает `400`. Ответ учебного маршрута `GET /lessons/{lessonId}/exercises` для `free_text` включает критерии и скрывает внутреннюю инструкцию `ai_prompt`. [Практика в уроке](product/exercises.md)

Prometheus считывает метрики шлюза через отдельный HTTP-слушатель. В сети Compose адрес метрик — `http://gateway:9091/metrics`.

Для самостоятельного ученика Identity выдаёт личный контекст в `orgId` и пустую роль компании. AI открывает соединение через `POST /dialog/sessions/{sessionId}/voice/calls/{connection}`, продлевает его через PUT и закрывает через DELETE. Ответ открытия и продления содержит остаток аккаунта и срок соединения в миллисекундах. Голосовая реплика передаёт UUID соединения в `connection`. При исчерпании общего лимита AI отвечает HTTP 429 с `period=account`. Остаток в секундах доступен в `GET /dialog/voice/usage` как `accountRemainingSeconds`.

Голосовой диалог урока использует тот же остаток через `/dialog/voice/exercises/{exerciseId}/calls/{connection}`. Learning проверяет доступность упражнения и действующее соединение аккаунта до генерации ответа.

`PUT /profile/nickname` принимает `nickname`, приводит ник к нижнему регистру и возвращает 204. Занятый ник даёт 409, неверный формат — 400. В нике допустимы от 2 до 32 русских и латинских букв, цифр и знаков подчёркивания. `GET /profile` возвращает свой ник. `GET /friends/search?query=@ник` ищет по началу ника, точное совпадение идёт первым. Без `@` доступен также поиск по имени или почте. Social проверяет доступность получателя через внутренний справочник Identity при поиске, отправке и принятии заявки.

Для поиска за пределами команды или личного каталога передайте полный `@ник` в `GET /friends/search`. Для такой заявки `POST /friends/requests` принимает `addresseeId` и `nickname` с точным `@ником`. После принятия оба участника открывают диалог через `POST /chat/conversations`.

В `GET /notifications` и `GET /notifications/unread-count` сообщения одной переписки учитываются по последнему уведомлению. У `ChatMessageReceived` поле `body` содержит имя отправителя, у `AssignmentIssued` — название задания. Интерфейс использует `notificationType`, `relatedEntityId` и сохранённый `actionUrl`, чтобы открыть объект. Уведомление о выдаче задания с идентификатором ведёт на `/team/homework?assignment={id}`.

`GET /assignments/{assignmentId}/summary` возвращает получателю название, цель, дату открытия, состояние задания и его личный результат, в том числе после закрытия. Для черновика, неизвестного задания или задания другого сотрудника или организации ответ — 404.

Если AI вернул неполную или некорректную оценку, `POST /exercises/{exerciseId}/submit` отвечает HTTP 503. Ученик может повторить отправку с тем же ответом. При отказе запись попытки и прогресса пропускается.

`GET /lessons/{lessonId}/introduction` возвращает `true`, если текущему ученику нужно показать введение в курс. `PUT` на тот же адрес сохраняет подтверждение и возвращает 204, в том числе при повторе. Для урока вне доступного курса запись возвращает 404. Показы и подтверждения введения не создают учебных попыток.

В `POST /admin/dialog-reviews` поле `sessionId` обязательно. Для комментария ко всему разговору поля `quotedText`, `quotedFromMessageIndex` и `quotedToMessageIndex` можно опустить или передать как `null`. При передаче индекса требуется текст цитаты (до 8000 символов).

Для новых оценённых разговоров `GET /admin/dialog-sessions` возвращает руководительский итог в `feedbackSummary`, а `GET /admin/dialog-sessions/{sessionId}` — в `teamSummary`. При отсутствии отдельного итога поле равно `null`. В ответе участнику `feedback.summary` содержит его личный итог.

В `POST /admin/dialog-reviews` можно передать массив `messageComments`. Каждый элемент содержит `messageIndex`, `quotedText` (до 8000 символов) и `comment` (до 4000 символов). Индексы в разборе уникальны. Нужен непустой общий `comment` или хотя бы один заполненный комментарий к реплике. Все комментарии сохраняются одной заметкой и возвращаются в списках разборов участника и руководителя.

`DELETE /notifications/{notificationId}` удаляет одно уведомление из входящих текущего пользователя. Возвращает 204, в том числе при повторном удалении. Список и счётчик исключают скрытые типы до применения лимита. Профили сайта и локальной установки по умолчанию исключают `ChatMessageReceived`.

Для запуска прогона или откладывания предложения через `POST /admin/team/skill-gaps/{stageKey}/content` и `POST /admin/team/skill-gaps/{stageKey}/dismiss` клиент передаёт период отчёта в параметре запроса `days`. Без параметра сервис использует стандартный период в 90 дней.

## Стенд для встреч

[Отдельный процесс](../backend/demo-preview/Program.cs) слушает только `127.0.0.1:4178` по умолчанию. Операции отсутствуют в YARP, рабочих OpenAPI и Next.js. [Граница](../backend/demo-preview/Infrastructure/Preview.cs) проверяет loopback, точный `Host` и совпадение `Origin` с адресом стенда. Для POST обязательны `Origin`, `X-Sellevate-Demo: 1` и `Content-Length`. У ответов `X-Sellevate-Demo: astra` и `Cache-Control: no-store`.

Все POST, кроме передачи звука, используют `application/json`. Тело ограничено 240 000 байтами. Неизвестные свойства и отсутствие обязательных полей отклоняются. `industry` принимает `freight`, `homes` или `software`. Целый `index` отсчитывается от нуля. Длины строк указаны в единицах UTF-16.

| Операция | Вход | Результат |
| --- | --- | --- |
| `GET /`, `HEAD /` и файлы сборки | Точный путь из снимка сборки | HTML, стили, шрифты, скрипты и изображения |
| `GET /api/status` | Без параметров | `model`, `voice` (настроен ли синтез), `transcription` (`browser` или `service`) |
| `POST /api/dialog` | `industry`, `index` 0–3, `channel` (`chat` или `voice`), `turns` из 0–40 пар `{client, reply}`. Пустой массив начинает разговор | `text` с ответом Astra, `ended` и `signature`. После 40 пар или прощания доступен разбор |
| `POST /api/review` | Та же форма, минимум одна пара и необязательная `lastLine` | `summary`, `next` и шесть объектов `{met, turn, reason}` в `criteria`. Номер реплики от 1, 0 означает отсутствие примера |
| `POST /api/lesson` | `industry`, `index` 0–19, `text` длиной 1–1500 | `passed`, `advice`, `alternative` |
| `POST /api/knowledge` | `industry`, `text` длиной 1–600 | `answer` и `sources` из 0–3 ключей материалов текущей компании |
| `POST /api/speech` | `industry`, `index`, `text` и `signature` из ответа на диалог | `audio/wav` с одним каналом, 44 100 Гц, 16 бит. Проверяется подпись текста для этой компании и упражнения |
| `POST /api/transcribe/{industry}` | `audio/wav` с заголовком 44 байта, PCM 16 кГц, один канал, 16 бит, 0,4–30 секунд, 12 844–960 044 байта | `{"text":"…"}` при настроенной серверной транскрипции |

В диалоге `client` и `lastLine` ограничены 900, `reply` — 1500 символами. Пустая строка или пробелы недопустимы. Неверный ввод даёт 400, нарушение границы — 403, неизвестный путь или метод — 404, ошибка длины — 413, тип — 415, занятость трёх слотов или исчерпание квоты — 429, сбой провайдера — 503. Внутренние ответы провайдеров и секреты в ошибку не попадают.

[Проверки HTTP](../tests/backend/demo-preview.test.mjs) · [Параметры адаптеров](../backend/demo-preview/Infrastructure/Providers.api.md) · [Порядок показа](demo/README.md)
