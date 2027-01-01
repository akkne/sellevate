# Карта экранов

Интерфейс приложения и панели платформы использует русский язык при любых языковых настройках браузера. Выбор языка в прежних версиях панели не влияет на отображение.

Командный раздел доступен назначенным сотрудникам и руководителям. В панели платформы суперадминистратор создаёт команды в `/admin/organizations` и меняет состав в `/admin/users`.

Маршруты построены по `frontend/app/**/page.tsx`. Квадратные скобки означают параметр пути. Область указывает владельца интерфейса. В [локальном профиле](../infra/README.md#локальная-разработка) клиент по умолчанию открывается на `http://localhost:3000` и вызывает [единый API](api-schema.md) на `http://localhost:5001`. Сервер проверяет доступ к операциям и данным организации.

В разделе команды руководитель выбирает уроки по названию. Для нового задания используется опубликованное содержимое на момент выбора. В редакторе урока сохранение применяет изменения для команды. На экране программы доступны её состав и зачисления.

В справочнике заголовок и поиск прокручиваются вместе с единой сеткой техник. Из поиска по цели можно открыть рекомендованную статью.

В «Практике» ссылка «Психотипы и сценарии» ведёт на `/dialog/library`. На вкладке «Психотипы» можно искать по характеру и обоим примерам речи, отбирать по мотиву и переключать реплики. Каждая карточка ведёт к двум подходящим ситуациям. Вкладка «Сценарии» (`/dialog/library?view=scenarios`) показывает 100 задач из 20 отраслей, цель менеджера и предложенный психотип. На большом экране слева расположен список, справа — выбранная карточка. В списке можно перемещаться стрелками клавиатуры. Кнопка «Сетка карточек» открывает сравнение по 12 карточек на странице. На узком экране сразу показана сетка. При смене вида видна страница выбранной карточки. Поиск, фильтры и выбор каждой вкладки сохраняются при переключении в пределах страницы.

Из карточки психотипа можно открыть подходящую ситуацию, а из карточки сценария — «Настроить разговор». На телефоне поиск других ситуаций открывается кнопкой «Сменить сценарий». Иллюстрации психотипов и отраслей созданы для библиотеки. Портрет обозначает тип поведения и не идентифицирует клиента в конкретном задании.

Кнопка «Выбрать сценарий» в «Практике» открывает те же настройки сразу. Вариант «По сценарию» меняет собеседника вместе с ситуацией. Выбранный вручную психотип сохраняется при смене задачи. В настройках можно раскрыть примеры реплик, выбрать уровень и начать чат или доступный звонок. Цель и название психотипа остаются в разговоре.

Разбор показывает фрагменты разговора, рекомендации, пример для следующей попытки и критерий самопроверки. После завершения сессии список тренировок обновляется. Ссылка «Ваш план тренировок» открывает последний доступный план по времени завершения тренировки. При возврате в историю используется сохранённый разбор. Ссылка «Отработать с другим клиентом» открывает библиотеку с предложенной ситуацией через `/dialog?scenario=…`. Менеджер может изменить выбор, изучить бриф или закрыть его без начала тренировки. Если сценарий уже недоступен, библиотека предлагает выбрать другой.

В разделе «Практика» под описанием модуля находится кнопка «Открыть модуль». Она ведёт к списку сценариев. Для каждого сценария доступен чат. Если включена голосовая практика, рядом доступен звонок.

Раздел «Друзья» и добавление друзей скрыты. Старые адреса `/friends` ведут на учебный путь. Из колокольчика пользователь открывает переписку, полученную заявку или карточку человека на отдельном экране входящих.

| Маршрут | Область | Реализация |
| --- | --- | --- |
| `/admin/[...legacyAdminPath]` | Платформа | [Страница](../frontend/app/%28admin%29/admin/%5B...legacyAdminPath%5D/page.tsx) |
| `/admin/bulk-lessons` | Платформа | [Страница](../frontend/app/%28admin%29/admin/bulk-lessons/page.tsx) |
| `/admin/demo-requests` | Платформа | [Страница](../frontend/app/%28admin%29/admin/demo-requests/page.tsx) |
| `/admin/dialog/[bundleId]` | Платформа | [Страница](../frontend/app/%28admin%29/admin/dialog/%5BbundleId%5D/page.tsx) |
| `/admin/dialog` | Платформа | [Страница](../frontend/app/%28admin%29/admin/dialog/page.tsx) |
| `/admin/discuss` | Платформа | [Страница](../frontend/app/%28admin%29/admin/discuss/page.tsx) |
| `/admin/gamification` | Платформа | [Страница](../frontend/app/%28admin%29/admin/gamification/page.tsx) |
| `/admin/import` | Платформа | [Страница](../frontend/app/%28admin%29/admin/import/page.tsx) |
| `/admin/leagues/[id]` | Платформа | [Страница](../frontend/app/%28admin%29/admin/leagues/%5Bid%5D/page.tsx) |
| `/admin/leagues` | Платформа | [Страница](../frontend/app/%28admin%29/admin/leagues/page.tsx) |
| `/admin/leagues/tiers` | Платформа | [Страница](../frontend/app/%28admin%29/admin/leagues/tiers/page.tsx) |
| `/admin/lessons/[lessonId]/exercises` | Платформа | [Страница](../frontend/app/%28admin%29/admin/lessons/%5BlessonId%5D/exercises/page.tsx) |
| `/admin/lessons` | Платформа | [Страница](../frontend/app/%28admin%29/admin/lessons/page.tsx) |
| `/admin/organizations/[organizationId]/quota` | Платформа | [Страница](../frontend/app/%28admin%29/admin/organizations/%5BorganizationId%5D/quota/page.tsx) |
| `/admin/organizations` | Платформа | [Страница](../frontend/app/%28admin%29/admin/organizations/page.tsx) |
| `/admin` | Платформа | [Страница](../frontend/app/%28admin%29/admin/page.tsx) |
| `/admin/prompts` | Платформа | [Страница](../frontend/app/%28admin%29/admin/prompts/page.tsx) |
| `/admin/quotes` | Платформа | [Страница](../frontend/app/%28admin%29/admin/quotes/page.tsx) |
| `/admin/reference` | Платформа | [Страница](../frontend/app/%28admin%29/admin/reference/page.tsx) |
| `/admin/skill-stages` | Платформа | [Страница](../frontend/app/%28admin%29/admin/skill-stages/page.tsx) |
| `/admin/skills/[id]` | Платформа | [Страница](../frontend/app/%28admin%29/admin/skills/%5Bid%5D/page.tsx) |
| `/admin/skills/[id]/reference` | Платформа | [Страница](../frontend/app/%28admin%29/admin/skills/%5Bid%5D/reference/page.tsx) |
| `/admin/skills/[id]/topics/[topicId]/lessons/[lessonId]/exercises` | Платформа | [Страница](../frontend/app/%28admin%29/admin/skills/%5Bid%5D/topics/%5BtopicId%5D/lessons/%5BlessonId%5D/exercises/page.tsx) |
| `/admin/skills/[id]/topics/[topicId]` | Платформа | [Страница](../frontend/app/%28admin%29/admin/skills/%5Bid%5D/topics/%5BtopicId%5D/page.tsx) |
| `/admin/skills` | Платформа | [Страница](../frontend/app/%28admin%29/admin/skills/page.tsx) |
| `/admin/techniques` | Платформа | [Страница](../frontend/app/%28admin%29/admin/techniques/page.tsx) |
| `/admin/topics` | Платформа | [Страница](../frontend/app/%28admin%29/admin/topics/page.tsx) |
| `/admin/users` | Платформа | [Страница](../frontend/app/%28admin%29/admin/users/page.tsx) |
| `/admin/voice/usage` | Платформа | [Страница](../frontend/app/%28admin%29/admin/voice/usage/page.tsx) |
| `/invite/[token]` | Публичный вход | [Страница](../frontend/app/%28auth%29/invite/%5Btoken%5D/page.tsx) |
| `/login` | Публичный вход | [Страница](../frontend/app/%28auth%29/login/page.tsx) |
| `/onboarding` | Приложение | [Страница](../frontend/app/%28auth%29/onboarding/page.tsx) |
| `/register` | Публичный вход | [Страница](../frontend/app/%28auth%29/register/page.tsx) |
| `/verify-email` | Публичный вход | [Страница](../frontend/app/%28auth%29/verify-email/page.tsx) |
| `/companies/[id]` | Приложение | [Страница](../frontend/app/%28main%29/companies/%5Bid%5D/page.tsx) |
| `/companies` | Приложение | [Страница](../frontend/app/%28main%29/companies/page.tsx) |
| `/dialog/[bundleId]` | Приложение | [Страница](../frontend/app/%28main%29/dialog/%5BbundleId%5D/page.tsx) |
| `/dialog` | Приложение | [Страница](../frontend/app/%28main%29/dialog/page.tsx) |
| `/dialog-reviews` | Приложение | [Страница](../frontend/app/%28main%29/dialog-reviews/page.tsx) |
| `/discuss/[threadId]` | Приложение | [Страница](../frontend/app/%28main%29/discuss/%5BthreadId%5D/page.tsx) |
| `/discuss` | Приложение | [Страница](../frontend/app/%28main%29/discuss/page.tsx) |
| `/friends/[userId]` | Приложение | [Страница](../frontend/app/%28main%29/friends/%5BuserId%5D/page.tsx) |
| `/friends/chat/[conversationId]` | Приложение | [Страница](../frontend/app/%28main%29/friends/chat/%5BconversationId%5D/page.tsx) |
| `/friends` | Приложение | [Страница](../frontend/app/%28main%29/friends/page.tsx) |
| `/guidebook` | Приложение | [Страница](../frontend/app/%28main%29/guidebook/page.tsx) |
| `/inbox/messages` | Приложение | [Переписка из уведомления](../frontend/app/%28main%29/inbox/messages/page.tsx) |
| `/inbox/requests` | Приложение | [Заявка или контакт из уведомления](../frontend/app/%28main%29/inbox/requests/page.tsx) |
| `/profile` | Приложение | [Страница](../frontend/app/%28main%29/profile/page.tsx) |
| `/reference/[id]` | Приложение | [Страница](../frontend/app/%28main%29/reference/%5Bid%5D/page.tsx) |
| `/settings` | Приложение | [Страница](../frontend/app/%28main%29/settings/page.tsx) |
| `/skill/[id]/map` | Приложение | [Страница](../frontend/app/%28main%29/skill/%5Bid%5D/map/page.tsx) |
| `/skill/[id]` | Приложение | [Страница](../frontend/app/%28main%29/skill/%5Bid%5D/page.tsx) |
| `/team/homework` | Приложение | [Страница](../frontend/app/%28main%29/team/homework/page.tsx) |
| `/team/manage/assignments/[assignmentId]` | Приложение | [Страница](../frontend/app/%28main%29/team/manage/assignments/%5BassignmentId%5D/page.tsx) |
| `/team/manage/assignments/new` | Приложение | [Страница](../frontend/app/%28main%29/team/manage/assignments/new/page.tsx) |
| `/team/manage/assignments` | Приложение | [Страница](../frontend/app/%28main%29/team/manage/assignments/page.tsx) |
| `/team/manage/content/adaptations/[jobId]` | Приложение | [Страница](../frontend/app/%28main%29/team/manage/content/adaptations/%5BjobId%5D/page.tsx) |
| `/team/manage/content/adaptations` | Приложение | [Страница](../frontend/app/%28main%29/team/manage/content/adaptations/page.tsx) |
| `/team/manage/content/generation/[jobId]` | Приложение | [Страница](../frontend/app/%28main%29/team/manage/content/generation/%5BjobId%5D/page.tsx) |
| `/team/manage/content/generation` | Приложение | [Страница](../frontend/app/%28main%29/team/manage/content/generation/page.tsx) |
| `/team/manage/content/lessons/[lessonId]` | Приложение | [Страница](../frontend/app/%28main%29/team/manage/content/lessons/%5BlessonId%5D/page.tsx) |
| `/team/manage/content/overrides/[kind]/[overrideId]` | Приложение | [Страница](../frontend/app/%28main%29/team/manage/content/overrides/%5Bkind%5D/%5BoverrideId%5D/page.tsx) |
| `/team/manage/content/overrides` | Приложение | [Страница](../frontend/app/%28main%29/team/manage/content/overrides/page.tsx) |
| `/team/manage/content` | Приложение | [Страница](../frontend/app/%28main%29/team/manage/content/page.tsx) |
| `/team/manage/dialogs/[sessionId]` | Приложение | [Страница](../frontend/app/%28main%29/team/manage/dialogs/%5BsessionId%5D/page.tsx) |
| `/team/manage/dialogs` | Приложение | [Страница](../frontend/app/%28main%29/team/manage/dialogs/page.tsx) |
| `/team/manage` | Приложение | [Результаты команды за выбранный период](../frontend/app/%28main%29/team/manage/page.tsx). Кнопка «Назад к моей команде» открывает обзор. Из списка «Все задания», открытого здесь, можно вернуться к выбранному периоду результатов. |
| `/team/manage/people` | Приложение | [Страница](../frontend/app/%28main%29/team/manage/people/page.tsx) |
| `/team/manage/profile` | Приложение | [Страница](../frontend/app/%28main%29/team/manage/profile/page.tsx) |
| `/team/manage/program` | Приложение | [Страница](../frontend/app/%28main%29/team/manage/program/page.tsx) |
| `/team/manage/reviews` | Приложение | [Страница](../frontend/app/%28main%29/team/manage/reviews/page.tsx) |
| `/team/manage/usage` | Приложение | [Страница](../frontend/app/%28main%29/team/manage/usage/page.tsx) |
| `/team` | Приложение | [Страница](../frontend/app/%28main%29/team/page.tsx) |
| `/tree` | Приложение | [Страница](../frontend/app/%28main%29/tree/page.tsx) |
| `/org/assignments/[assignmentId]` | Организация | [Страница](../frontend/app/%28org%29/org/assignments/%5BassignmentId%5D/page.tsx) |
| `/org/assignments/new` | Организация | [Страница](../frontend/app/%28org%29/org/assignments/new/page.tsx) |
| `/org/assignments` | Организация | [Страница](../frontend/app/%28org%29/org/assignments/page.tsx) |
| `/org/content/adaptations/[jobId]` | Организация | [Страница](../frontend/app/%28org%29/org/content/adaptations/%5BjobId%5D/page.tsx) |
| `/org/content/adaptations` | Организация | [Страница](../frontend/app/%28org%29/org/content/adaptations/page.tsx) |
| `/org/content/generation/[jobId]` | Организация | [Страница](../frontend/app/%28org%29/org/content/generation/%5BjobId%5D/page.tsx) |
| `/org/content/generation` | Организация | [Страница](../frontend/app/%28org%29/org/content/generation/page.tsx) |
| `/org/content/lessons/[lessonId]` | Организация | [Страница](../frontend/app/%28org%29/org/content/lessons/%5BlessonId%5D/page.tsx) |
| `/org/content/overrides/[kind]/[overrideId]` | Организация | [Страница](../frontend/app/%28org%29/org/content/overrides/%5Bkind%5D/%5BoverrideId%5D/page.tsx) |
| `/org/content/overrides` | Организация | [Страница](../frontend/app/%28org%29/org/content/overrides/page.tsx) |
| `/org/content` | Организация | [Страница](../frontend/app/%28org%29/org/content/page.tsx) |
| `/org/dialogs/[sessionId]` | Организация | [Страница](../frontend/app/%28org%29/org/dialogs/%5BsessionId%5D/page.tsx) |
| `/org/dialogs` | Организация | [Страница](../frontend/app/%28org%29/org/dialogs/page.tsx) |
| `/org` | Организация | [Страница](../frontend/app/%28org%29/org/page.tsx) |
| `/org/people` | Организация | [Страница](../frontend/app/%28org%29/org/people/page.tsx) |
| `/org/profile` | Организация | [Страница](../frontend/app/%28org%29/org/profile/page.tsx) |
| `/org/program` | Организация | [Страница](../frontend/app/%28org%29/org/program/page.tsx) |
| `/org/reviews` | Организация | [Страница](../frontend/app/%28org%29/org/reviews/page.tsx) |
| `/org/usage` | Организация | [Страница](../frontend/app/%28org%29/org/usage/page.tsx) |
| `/companies/[id]/call/chat` | Приложение | [Страница](../frontend/app/companies/%5Bid%5D/call/chat/page.tsx) |
| `/companies/[id]/call/voice` | Приложение | [Страница](../frontend/app/companies/%5Bid%5D/call/voice/page.tsx) |
| `/demo` | Публичный вход | [Страница](../frontend/app/demo/page.tsx) |
| `/dialog/[bundleId]/[modeId]` | Приложение | [Страница](../frontend/app/dialog/%5BbundleId%5D/%5BmodeId%5D/page.tsx) |
| `/dialog/[bundleId]/[modeId]/voice` | Приложение | [Страница](../frontend/app/dialog/%5BbundleId%5D/%5BmodeId%5D/voice/page.tsx) |
| `/landing` | Публичный вход | [Страница](../frontend/app/landing/page.tsx) |
| `/` | Публичный вход | [Страница](../frontend/app/page.tsx) |
| `/session/[lessonId]` | Приложение | [Страница](../frontend/app/session/%5BlessonId%5D/page.tsx) |

Старые адреса списков и карт навыков ведут на единый путь `/tree`. Перед первым запуском «Обучение by Sellevate» ученик знакомится с форматом урока и результатами четырёх блоков. Экран урока показывает обложку блока, этапы разговора и текущий шаг. В финальной практике ученик записывает или набирает реплику клиенту и получает разбор. [Упражнения курса](product/exercises.md).

Основные действия, ограничения ролей и ожидаемые состояния описаны в [сценариях](features-description.md) и [приёмке](testing/README.md).

## Экран локальной демонстрации

[Отдельная сборка](demo/README.md) открывается по `http://127.0.0.1:4178/`. Переключатели компании и роли находятся в шапке. Руководитель начинает с аналитики, специалист по обучению — с программы курса, сотрудник — с личного прогресса. В одной вкладке можно перейти от выдачи задания через практику к повторному разбору. Локальный стенд и форма заявки `/demo` основного приложения запускаются независимо.
