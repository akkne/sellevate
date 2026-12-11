# Контракт API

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
