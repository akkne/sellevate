# Технологии

| Область | Реализация | Источник версий и настроек |
| --- | --- | --- |
| Клиент | Next.js 16, React 19, TypeScript, Tailwind CSS 4, TanStack Query, Zustand | [Зависимости](../frontend/package.json), [точные версии](../frontend/package-lock.json) |
| Изолированное демо | React, Vite 8, локальный процесс ASP.NET Core, Chrome через Playwright Core | [Сервер демо](../backend/demo-preview/Program.cs), [запуск](demo/README.md) |
| Сервер | C# и ASP.NET Core 9, один хост MVC, девять модулей, встроенное внедрение зависимостей | [Решение](../backend/Sellevate.sln), [проект хоста](../backend/host/Sellevate.Api/Sellevate.Api.csproj) |
| Обмен между модулями | Типизированные вызовы и локальные обработчики в процессе API | [Контракты](../backend/building-blocks/BuildingBlocks/Contracts), [события](../backend/building-blocks/BuildingBlocks/Messaging) |
| Текстовая генерация | Codex CLI через CodexNet в закрытом адаптере или OpenAI-совместимый HTTP API по настройке | [Пакет](../backend/adapters/Codex/Sellevate.Codex.csproj), [версия CLI](../backend/adapters/Codex/Dockerfile), [интеграции](integrations/README.md) |
| Реляционные данные | PostgreSQL 17, EF Core 9, Npgsql, отдельные миграции семи схем в одной базе | [Схема](database-schema.md), [контексты модулей](../backend/host/Sellevate.Api/SqlModule.cs), [лимиты пулов и сессия для выдачи демо](migrations/monolith/access.md) |
| Другие хранилища | MongoDB 8, два экземпляра Redis 7, MinIO с API S3 | [Compose](../compose.yaml) |
| Фоновые задачи | Службы ASP.NET Core и Hangfire с хранилищем PostgreSQL | [Реестр задач](operations/jobs.md) |
| Наблюдаемость | Serilog, Prometheus, Grafana, Loki | [Инфраструктура](../infra/README.md#наблюдаемость) |
| Проверки | Node.js 22, ESLint, TypeScript, Vitest, NUnit, FluentAssertions, Testcontainers, dotnet format, Python 3.9+ | [Тестирование](testing/README.md), [Verify](../.github/workflows/verify.yml) |
| Доставка | Docker, Compose v2, Traefik, GitHub Actions, Helm по необходимости | [Выкладка](../infra/README.md), [Helm](../infra/helm/README.md) |
