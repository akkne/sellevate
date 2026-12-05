# Схема данных

Каждая реляционная модель принадлежит одному сервису. EF Core задаёт таблицы, первичные и внешние ключи, уникальные ограничения и индексы. По ссылкам приведены DDL, полученные из текущих DbContext. Миграции дополнительно содержат политики RLS, перенос данных и служебные операции.

| База | Таблиц в модели | Модель и миграции | Таблицы, поля, связи и индексы |
| --- | ---: | --- | --- |
| ai | 6 | [EF Core](../backend/ai-service/Ai/Infrastructure/Data) | [DDL](contracts/database/ai.sql) |
| company | 5 | [EF Core](../backend/company-service/Company/Infrastructure/Data) | [DDL](contracts/database/company.sql) |
| gamification | 14 | [EF Core](../backend/gamification-service/Gamification/Infrastructure/Data) | [DDL](contracts/database/gamification.sql) |
| identity | 11 | [EF Core](../backend/identity-service/Identity/Infrastructure/Data) | [DDL](contracts/database/identity.sql) |
| learning | 31 | [EF Core](../backend/learning-service/Learning/Infrastructure/Data) | [DDL](contracts/database/learning.sql) |
| organization | 3 | [EF Core](../backend/organization-service/Organization/Infrastructure/Data) | [DDL](contracts/database/organization.sql) |
| social | 8 | [EF Core](../backend/social-service/Social/Infrastructure/Data) | [DDL](contracts/database/social.sql) |

Codex выполняет каждый запрос во временном каталоге. Токены организации учитывает AI в своей существующей таблице использования.

## Связи в карточке компании

```mermaid
erDiagram
    Companies ||--o{ CompanyContacts : "контакты"
    Companies ||--o{ CompanyPersonas : "роли"
    Companies ||--o{ CallLogEntries : "звонки"
```

Между базами общими являются идентификаторы пользователя и организации. Их согласованность поддерживают контракты и события. Диалоговые сессии и сообщения используют MongoDB, кэш и часть агрегатов — Redis, файлы — объектное хранилище. Для разделения по организации нужны фильтры и ключи также в этих хранилищах.

## Изменение модели

```sh
dotnet tool restore
project=backend/company-service/Company/Sellevate.Company.csproj
dotnet ef migrations add AddContactField --project "$project"
dotnet ef migrations has-pending-model-changes --project "$project"
scripts/refresh-contracts.sh
```

Проверьте SQL и откат на отдельной базе. Применяйте миграции с учётной записью владельца до включения версии приложения, которой нужна новая схема. Порядок и предпосылки переноса между организациями приведены в [руководстве](../infra/tenancy/README.md).

Базовые техники курса телефонных продаж хранятся в `Techniques`. Для домашней работы Learning использует существующие записи выдачи в `AssignmentProgressRecords` и ссылки на материалы из `Assignments.Content`. При смене программы триггер сохраняет ранее выданные версии в `ProgramEnrollments.GuidebookProgramVersionIds`. При обновлении существующей базы в историю попадает последняя известная предыдущая версия. Полный текст урока остаётся в опубликованном снимке, а отметка о прочтении хранится в `UserTechniqueProgress`. В справочнике без выбранной организации владельцем отметки служит личная область с идентификатором пользователя. Миграция `ScopeTechniqueProgressIndexes` устанавливает уникальный индекс по `OrganizationId`, `UserId` и `TechniqueId` также на базах со старым индексом по двум полям. Подбор техники использует видимые карточки и возвращает результат на один запрос.

При переводе Identity помечает прежние членства как `Deactivated` и активирует строку выбранной команды в одной транзакции. Сохранённые строки позволяют восстановить прежнее членство. Личный кабинет использует идентификатор пользователя без строки членства. Состав команды берётся из действующих строк `Memberships` и имён в `Users` базы Identity. Личная переписка сотрудника с руководителем хранится в существующей коллекции Social `chat_conversations` с идентификатором организации и парой участников.

Метрики HTTP-запросов шлюза хранит Prometheus в томе `prometheus_data`.

AI хранит общий расход времени аудиозвонков в MongoDB в коллекции `voice_call_allowances`. Ключ документа — идентификатор аккаунта. Ревизия сериализует параллельные изменения. В документе сохраняются время завершённых интервалов и границы текущего соединения.

В MongoDB поле `partnerVoice` документа тренировочной сессии хранит выбранный голос собеседника. При чтении прежней сессии без этого поля используется голос режима.

В Identity поле `Users.Nickname` допускает NULL для аккаунтов без ника. Уникальный индекс защищает выбор одного ника двумя пользователями одновременно. Для заявок и диалогов самостоятельных учеников Social использует выделенную область. [Решение о личных чатах](decisions/0067-personal-friends.md).

Заявки по точному нику между командами и личными кабинетами используют ту же выделенную область Social. [Решение о заявках между командами](decisions/0069-cross-team-friends.md).

В Redis запись входящего уведомления может содержать `inboxSubject` с именем отправителя или названием домашнего задания. При новом сообщении сервис атомарно заменяет предыдущую запись той же переписки в списке получателя. Старые записи без идентификатора чата группируются по сохранённому имени отправителя при чтении. У напоминаний о задании `relatedEntityId` содержит идентификатор задания и время события через двоеточие. Для перехода к заданию используется его идентификатор.

Карточка выданного задания в Learning читает `Assignments` и строку `AssignmentProgressRecords` текущего пользователя в организации. После закрытия она показывает число попыток и лучший результат из той же строки.

В Learning глобальные уроки курса занимают уникальные позиции `Lessons.CoursePosition` от 1 до 20. Архивные темы, навыки и уроки сохраняют связи с историей. Ключ `CourseIntroductions` состоит из организации и пользователя. Запись означает, что ученик подтвердил введение.
