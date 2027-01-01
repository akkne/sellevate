# HTTP Sellevate.Identity

| Метод | Маршрут | Доступ и политики |
| --- | --- | --- |
| GET | `/admin/platform/impersonation` | RequireSuperAdmin |
| POST | `/admin/platform/impersonation` | RequireSuperAdmin |
| POST | `/admin/platform/organizations/bootstrap-admin` | RequireSuperAdmin |
| GET | `/admin/platform/team-memberships` | RequireSuperAdmin |
| DELETE | `/admin/platform/users/{userId}/team` | RequireSuperAdmin |
| PUT | `/admin/platform/users/{userId}/team` | RequireSuperAdmin |
| GET | `/admin/users` | RequirePlatformAdmin |
| GET | `/admin/users/{id}` | RequirePlatformAdmin |
| PUT | `/admin/users/{id}` | RequirePlatformAdmin, RequireSuperAdmin |
| DELETE | `/admin/users/{id}/avatar` | RequirePlatformAdmin, RequireSuperAdmin |
| PUT | `/admin/users/{id}/role` | RequirePlatformAdmin, RequireSuperAdmin |
| POST | `/auth/google` | Публичный |
| POST | `/auth/invites/{token}/accept` | Публичный |
| GET | `/auth/invites/{token}/status` | Публичный |
| POST | `/auth/login` | Публичный |
| POST | `/auth/login/start` | Публичный |
| POST | `/auth/logout` | Публичный |
| GET | `/auth/me` | JWT |
| POST | `/auth/refresh` | Публичный |
| POST | `/auth/register` | Публичный |
| POST | `/auth/resend-code` | Публичный |
| POST | `/auth/verify-email` | Публичный |
| DELETE | `/avatars` | JWT |
| POST | `/avatars` | JWT |
| GET | `/avatars/{userId}` | Публичный |
| POST | `/demo/token` | Публичный |
| GET | `/invites` | RequireOrgAdmin, Контекст организации |
| POST | `/invites` | RequireOrgAdmin, RequireSuperAdmin, Контекст организации |
| DELETE | `/invites/{inviteId}` | RequireOrgAdmin, RequireSuperAdmin, Контекст организации |
| GET | `/memberships` | RequireOrgAdmin, Контекст организации |
| GET | `/memberships/team` | JWT, Контекст организации |
| DELETE | `/memberships/{userId}` | RequireOrgAdmin, RequireSuperAdmin, Контекст организации |
| POST | `/onboarding` | JWT |
| GET | `/profile` | JWT |
| PUT | `/profile` | JWT |
| PUT | `/profile/nickname` | JWT |
| PUT | `/profile/persona` | JWT |
