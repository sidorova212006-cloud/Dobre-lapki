# Добрые лапки — приют для животных

[![CI](https://github.com/sidorova212006-cloud/Dobre-lapki/actions/workflows/unit.yml/badge.svg)](https://github.com/sidorova212006-cloud/Dobre-lapki/actions/workflows/unit.yml)

Full-stack проект сайта приюта «Добрые лапки»:

- **Frontend** — SPA на **Angular 20** (standalone-компоненты, сигналы, Reactive Forms).
- **Backend** — **ASP.NET Core Web API (.NET 8)** с трёхслойной архитектурой, JWT-аутентификацией
  в httpOnly-cookie, ролевым доступом (`user` / `moderator` / `admin`), Swagger и xUnit-тестами.

Данные хранятся в **PostgreSQL**: схема создаётся SQL-скриптами (без миграций EF), животные
и заявки работают через чистый SQL (Npgsql), пользователи и избранное — через EF Core.
In-memory-реализации сохранены для интеграционных тестов и запуска без базы данных;
режим переключается настройкой `Persistence:Provider` (`Postgres` | `InMemory`). Frontend
работает с API по HTTP, mock-слоя больше нет.

---

## Запуск

Требования: **Node.js 20+**, **.NET 8 SDK**, а для режима `Postgres` — **PostgreSQL 14+**
(проверено на сервере, порт 5432) и pgAdmin или клиент `psql`.

### 0. База данных (режим Postgres)

Выполните скрипты по порядку (все они идемпотентны, `02` можно запускать повторно):

```bash
psql -h localhost -U postgres -d postgres -f backend/database/00_create_database.sql
psql -h localhost -U postgres -d dobre_lapki -f backend/database/01_create_tables.sql
psql -h localhost -U postgres -d dobre_lapki -f backend/database/02_seed_data.sql
psql -h localhost -U postgres -d dobre_lapki -f backend/database/03_add_roles_and_blocking.sql
```

Скрипт `03_add_roles_and_blocking.sql` — идемпотентный апгрейд уже существующей базы: добавляет
роль, блокировку, `created_at` и связь заявки с пользователем. На свежей установке те же колонки
уже есть в `01_create_tables.sql`, поэтому повторный запуск `03` ничего не меняет.

Альтернатива в pgAdmin: создайте базу `dobre_lapki` вручную (правый клик по Databases →
Create → Database, Owner `postgres`, Encoding UTF8), затем в Query Tool выбранной базы
выполните содержимое `01_create_tables.sql`, `02_seed_data.sql` и `03_add_roles_and_blocking.sql`.

Пароль БД хранится вне git: скопируйте `appsettings.Secrets.example.json` в
`appsettings.Secrets.json` и укажите реальный пароль в `ConnectionStrings:Default`, либо
выполните из каталога `DobreLapki.Presentation`:

```bash
dotnet user-secrets set "ConnectionStrings:Default" "Host=localhost;Port=5432;Database=dobre_lapki;Username=postgres;Password=…"
```

Переключатель хранилища — `Persistence:Provider`: `Postgres` (по умолчанию) или `InMemory`
(тесты и запуск без БД, демо-данные из `SeedData`).

### 1. Backend

```bash
dotnet run --project backend/DobreLapki.Presentation
```

API: `http://localhost:5254`, Swagger (в Development): `http://localhost:5254/swagger`.

### 2. Frontend

```bash
npm install
npm start          # ng serve → http://localhost:4200
```

Dev-сервер проксирует `/api` на `http://localhost:5254` (`proxy.conf.json`), поэтому запускать
нужно **оба** процесса. В production SPA и API должны быть на одном origin (или настроен
обратный прокси).

### Сборка и тесты

```bash
npm run build       # production-сборка SPA
npm run test:ci     # unit-тесты как в CI: без watch, ChromeHeadlessNoSandbox
npm test            # unit-тесты в watch-режиме (Karma/Jasmine)
dotnet test backend/DobreLapki.sln # unit + integration тесты
```

### Демо-аккаунты

| Роль        | Email                 | Пароль      |
| ----------- | --------------------- | ----------- |
| `user`      | `user@example.com`    | `User1234!` |
| `moderator` | `moderator@example.com` | `Mod1234!` |
| `admin`     | `admin@example.com`   | `Admin1234!` |

Демо-аккаунты существуют **только в режиме `InMemory`**. В режиме `Postgres` пользователи
регистрируются через UI/API (`POST /api/v1/users/register`) и получают роль `user`; роли
повышаются вручную SQL-ом (см. раздел «Роли и авторизация»).

> В режиме `InMemory` хранилище очищается при перезапуске API: 15 животных, 2 заявки и
> три демо-пользователя создаются заново из `SeedData`. В режиме `Postgres` данные сохраняются,
> а каталог и две заявки загружает скрипт `02_seed_data.sql`.

---

## Роли и авторизация

Роли хранятся строкой в `users.role`: `user` (по умолчанию при регистрации), `moderator`, `admin`.
Неавторизованный посетитель — гость. Скрытие пунктов меню на фронтенде — только UX; все
ограничения дополнительно проверяются на бэкенде атрибутами `[Authorize]`.

### Матрица прав

| Действие | Гость | `user` | `moderator` | `admin` |
| --- | :---: | :---: | :---: | :---: |
| Каталог, карточка животного, «О нас», «Контакты» | ✓ | ✓ | ✓ | ✓ |
| Регистрация, вход | ✓ | — | — | — |
| Свой профиль (`GET`/`PUT` `/users/{id}`) | — | ✓ | ✓ | ✓ |
| Избранное (глобальный список) | ✓ | ✓ | ✓ | ✓ |
| Создание заявки и просмотр своих заявок | — | ✓ | ✓ | ✓ |
| Все заявки и смена статусов | — | — | ✓ | ✓ |
| CRUD животных через API | — | — | ✓ | ✓ |
| Список пользователей, блокировка/разблокировка | — | — | — | ✓ |
| Удаление пользователей (кроме себя и админов) | — | — | — | ✓ |

### Сессия, cookie и блокировка

- `POST /api/v1/users/login` возвращает `UserDto` и ставит **JWT (HS256)** в httpOnly-cookie
  `access_token` (`SameSite=Strict`, `Secure` вне Development). Профиль больше не хранится в
  `localStorage`/`sessionStorage`: SPA восстанавливает сессию через `GET /api/v1/users/me`.
- Флаг `remember` при входе управляет сроком cookie: «запомнить меня» — `RememberDays` (30 дней),
  иначе — session-cookie.
- Роль — claim `ClaimTypes.Role` подписанного токена; `user_id` берётся из claim
  `ClaimTypes.NameIdentifier`, а не из тела запроса.
- `OnTokenValidated` на каждом запросе загружает пользователя из БД: удалённый или заблокированный
  аккаунт получает `401`, даже если cookie ещё жива. При входе заблокированный получает
  `403 account_blocked`.
- Чужой профиль: `moderator`/`admin` может прочитать, править — только сам пользователь или `admin`
  (иначе `403`). Чужая заявка для обычного пользователя отдаёт `404` (защита от IDOR).

### Повышение ролей (Postgres)

API выдачи ролей нет — первый администратор и модератор назначаются вручную:

```sql
UPDATE users SET role = 'admin'     WHERE lower(email) = 'admin@example.com';
UPDATE users SET role = 'moderator' WHERE lower(email) = 'moderator@example.com';
```

Роль нельзя передать через регистрацию или правку профиля: поле `role` в запросах игнорируется.

---

## Архитектура backend

```
backend/
├── DobreLapki.sln
├── DobreLapki.Domain/          # сущности, правила, сервисы, интерфейсы репозиториев — без зависимостей
├── DobreLapki.Infrastructure/  # PostgreSQL (SQL + EF Core), in-memory репозитории, PBKDF2, seed
├── DobreLapki.Presentation/    # контроллеры, DTO, middleware, Program.cs, конфигурация
└── DobreLapki.Tests/           # xUnit: домен, репозитории, интеграционные тесты API

backend/database/               # SQL-скрипты схемы, сида и апгрейда ролей (00 → 01 → 02 → 03)
```

- **Domain** не ссылается на Infrastructure/Presentation. Здесь живут `Animal`, `Application`,
  `User`, доменные правила (`AnimalRules`, `ApplicationRules`, `UserRules`), `TextSanitizer`
  (защита от XSS), `PaginationGuard`, `IFileStorage`, `IPasswordHasher`, роли (`UserRole`,
  `UserRoles`), контракт `ITokenService` и доменные сервисы.
- **Infrastructure** содержит PostgreSQL-реализации репозиториев: чистый SQL (Npgsql) для
  животных и заявок, EF Core — для пользователей и избранного. Здесь же `JwtTokenService` и
  `AuthOptions`. In-memory реализации остались для тестов и запуска без БД; PBKDF2-хеширование
  паролей — общее для обоих режимов.
- **Presentation** — тонкие контроллеры: валидация DTO, маппинг в доменные черновики, вызов
  сервисов. Ошибки обрабатываются глобально.
- Настройки — через `IOptions<T>` с `ValidateDataAnnotations()` и `ValidateOnStart()`.
  Секреты в git не попадают: шаблон `appsettings.Secrets.example.json` копируется в
  `appsettings.Secrets.json` (файл в `.gitignore`).

### API

Базовый путь: `/api/v1`. Все списки постраничные: `{ items, page, pageSize, totalCount }`.
В колонке «Доступ» указаны роли; `[Authorize]` — любой авторизованный пользователь.

| Метод | Путь | Доступ | Назначение |
| ----- | ---- | ------ | ---------- |
| `GET` | `/health` | все | Проверка доступности |
| `GET` | `/animals` | все | Каталог: `page`, `pageSize`, `types`, `genders`, `ages`, `search`, `sort` |
| `GET` | `/animals/popular?count=5` | все | Популярные животные |
| `GET` | `/animals/{id}` | все | Карточка животного |
| `POST` | `/animals` | `moderator`, `admin` | Создать животное (`201` + `Location`) |
| `PUT` | `/animals/{id}` | `moderator`, `admin` | Обновить животное |
| `DELETE` | `/animals/{id}` | `moderator`, `admin` | Удалить животное (`204`) |
| `GET` | `/applications?status=` | `moderator`, `admin` | Все заявки, фильтр по статусу |
| `GET` | `/applications/my` | `[Authorize]` | Свои заявки, сначала новые |
| `GET` | `/applications/{id}` | владелец или staff | Заявка по id; чужая → `404` |
| `POST` | `/applications` | `[Authorize]` | Создать заявку (`201` + `Location`), автор из токена |
| `PUT` | `/applications/{id}` | `moderator`, `admin` | Изменить статус заявки |
| `DELETE` | `/applications/{id}` | `admin` | Удалить заявку (`204`) |
| `GET` | `/users/me` | `[Authorize]` | Текущий пользователь по cookie |
| `GET` | `/users/{id}` | сам/staff | Пользователь по id |
| `POST` | `/users/register` | все | Регистрация (`201` + cookie, роль `user`) |
| `POST` | `/users/login` | все | Вход (`200` + cookie), `remember` |
| `POST` | `/users/logout` | `[Authorize]` | Выход (`204`, cookie удаляется) |
| `PUT` | `/users/{id}` | сам или `admin` | Обновить профиль |
| `DELETE` | `/users/{id}` | `admin` | Удалить пользователя (`204`; себя/админов нельзя) |
| `GET` | `/admin/users?page&pageSize&search` | `admin` | Пользователи с поиском |
| `PUT` | `/admin/users/{id}/block` | `admin` | Заблокировать пользователя |
| `PUT` | `/admin/users/{id}/unblock` | `admin` | Разблокировать пользователя |
| `GET` | `/favorites` | все | Постраничный список id избранного |
| `POST` | `/favorites/{animalId}` | все | Добавить в избранное (`201`) |
| `DELETE` | `/favorites/{animalId}` | все | Удалить из избранного (`204`) |

Фильтры-мультивыборы передаются через запятую: `types=cat,dog`, `genders=male`,
`ages=under1,from1to3,over3`. Сортировка: `newest`, `oldest`, `name`. `pageSize` ограничен
доменом (максимум 100).

Коды ответов: `200`, `201` + `Location`, `204`, `400`, `401`, `403`, `404`, `409`, `500`.
Любая ошибка, включая `OnChallenge`/`OnForbidden` ASP.NET, имеет единый формат:

```json
{
  "code": "validation_error",
  "message": "Кличка обязательна.",
  "traceId": "0HNPQL727K74P:00000006"
}
```

| HTTP | `code` | Когда |
| ---: | --- | --- |
| `400` | `validation_error` | Неверные данные запроса |
| `401` | `unauthorized` | Нет/битая/заблокированная сессия; неверный email или пароль |
| `403` | `forbidden` | Роль не подходит («Доступ запрещён») |
| `403` | `account_blocked` | Вход в заблокированный аккаунт |
| `404` | `not_found` | Ресурс не найден, включая чужие заявки (IDOR) |
| `409` | `conflict` | Email занят; блокировка/удаление себя или администратора |

Валидация выполняется на трёх уровнях: атрибуты DTO, доменные правила и проверки сервисов.
Строки проходят санитизацию (`TextSanitizer`), все асинхронные методы принимают
`CancellationToken`, `.Result`/`.Wait()` не используются.

---

## Frontend: работа с API

- `core/services/api.service.ts` — тонкая обёртка над `HttpClient`: базовый URL `/api/v1`,
  `get/post/put/delete`, все запросы с `withCredentials: true` (httpOnly-cookie), `catchError` с
  логированием деталей в консоль и преобразованием в `ApiError` (`code`, `message`, `traceId`).
- `core/interceptors/auth.interceptor.ts` — `401` на защищённых запросах сбрасывает сессию и
  ведёт на `/login?redirect=...`, `403` показывает сообщение сервера через `ToastService`.
- `core/services/session.service.ts` — сессия только в памяти (сигнал `user`), восстановление
  через `GET /users/me`, методы `login/register/logout/updateProfile`, флаги `isStaff`/`isAdmin`.
- `core/services/animals.service.ts`, `applications.service.ts`, `users.service.ts`,
  `admin.service.ts` — фичевые сервисы; `session.service.ts` и `favorites.service.ts` используют их.
- `core/interceptors/loading.interceptor.ts` + `LoaderService` — глобальный тонкий индикатор
  загрузки вверху страницы. Локальные спиннеры — у кнопок отправки форм (`ButtonComponent`
  с `[loading]`).
- Модели соответствуют DTO backend: `PagedResult<T>`, `Animal`, `Application` (включая
  `fullName`, `email`, `phone`, `about`), `User`, `LoginDto`, `RegisterDto`, `UpdateUserDto`.
- Все ошибки списков показываются через `ErrorStateComponent` с кнопкой «Повторить», ошибки
  форм — toast + сообщение под полем/формой.

---

## Структура

```
src/
├── index.html                     # Manrope (Google Fonts), lang="ru"
├── styles.scss                    # точка входа глобальных стилей
├── styles/
│   ├── _tokens.scss               # дизайн-токены (CSS-переменные)
│   ├── _controls.scss             # кнопки, поля, бейджи, сетки, скелетоны
│   └── _auth.scss                 # общие стили форм входа/регистрации
└── app/
    ├── app.config.ts              # роутер + provideHttpClient + interceptor
    ├── app.routes.ts              # ленивые маршруты (loadComponent)
    ├── app.ts / app.html / app.scss
    ├── core/
    │   ├── models/                # Animal, Application, User/AdminUser, PagedResult, ApiError
    │   ├── interceptors/          # loading.interceptor.ts, auth.interceptor.ts (401/403)
    │   ├── services/              # ApiService, AnimalsService, ApplicationsService, UsersService,
    │   │                          # AdminService, SessionService, FavoritesService, LoaderService
    │   ├── guards/                # authGuard, guestGuard, staffGuard, adminGuard
    │   └── utils/                 # async-state, form-errors
    ├── layout/
    │   ├── header/                # sticky-шапка, бургер, поиск, избранное, аватар
    │   ├── footer/                # подвал
    │   └── auth-layout/           # двухпанельный экран без шапки
    ├── shared/ui/                 # мини-библиотека UI-компонентов
    │   ├── button, badge, animal-card, input, textarea, checkbox, select,
    │   ├── empty-state, skeleton, heart-button, error-state, icon, toast
    └── pages/                     # экраны (lazy)
        ├── home, animal-detail, about, contacts
        ├── catalog, favorites, profile, apply
        ├── applications/          # модерация заявок (staff)
        ├── admin/users/           # админ-список пользователей (admin)
        ├── login, register
        └── not-found
```

### Маршруты

| Путь               | Экран                                             |
| ------------------ | ------------------------------------------------- |
| `/`                | Главная: hero-карусель (3 слайда) + популярные    |
| `/animals`         | Каталог с фильтрами и сортировкой                 |
| `/animals/:id`     | Карточка животного с галереей                     |
| `/login`           | Вход (без шапки, только для гостя)                 |
| `/register`        | Регистрация (без шапки, только для гостя)          |
| `/apply/:animalId` | Заявка на усыновление (только для авторизованных) |
| `/profile`         | Профиль и «Мои заявки» (только для авторизованных)|
| `/applications`    | Модерация заявок (`moderator`/`admin`)             |
| `/admin/users`     | Пользователи: поиск, блокировка (только `admin`)   |
| `/favorites`       | Избранное                                         |
| `/about`           | О нас                                             |
| `/contacts`        | Контакты                                          |
| `**`               | 404 «Страница не найдена»                         |

---

## Тесты

- **Backend:** 108 тестов (104 обычных + 4 регрессионных на PostgreSQL) — доменные правила и
  `PaginationGuard`, in-memory репозитории, маппинг enum'ов БД (`DbEnums`), интеграционные тесты
  через `WebApplicationFactory` (статусы, `Location`, единый формат ошибок, пагинация, избранное,
  вход/регистрация). Отдельные наборы проверяют роли и блокировку: `UsersApiTests`,
  `AdminUsersApiTests`, `ApplicationsAuthTests`, `AnimalsAuthTests` (401/403/404/409, живая cookie
  заблокированного, запрет блокировки себя/админов, IDOR). Интеграционные тесты идут на `InMemory`
  через `Persistence__Provider`.
- **Регрессия на PostgreSQL:** `PostgresRepositoriesTests` проверяет SQL- и EF-репозитории на
  реальной базе (постраничная выдача заявок и фильтр по статусу, заявки пользователя, поиск
  пользователей, роли/блокировка, enum'ы в колонках). Без переменной окружения
  `DOBRE_LAPKI_TEST_CONNECTION` эти 4 теста честно скипаются, поэтому локальный
  `dotnet test` остаётся зелёным.
- **Frontend:** 22 теста — Karma/Jasmine + `HttpTestingController`: `ApiService` (включая
  преобразование ошибок), `AnimalsService`, `SessionService` (восстановление через `/users/me`,
  вход/выход, проброс 403), guards (`guest`, `staff`, `admin`), страницы `/admin/users` и
  `/applications`, шапка (пункты меню по роли), `FavoritesService`, smoke-тест `App`.

---

## CI

Непрерывная интеграция настроена на **GitHub Actions** (`.github/workflows/`), без CD и деплоя.

- **`unit.yml`** — на каждый пуш в любую ветку:
  - `client-unit` — Karma/Jasmine в headless-Chrome с лаунчером `ChromeHeadlessNoSandbox`
    (в CI-контейнере sandbox Chrome недоступен);
  - `api-unit` — все xUnit-тесты на in-memory-хранилище; регрессионный тест на PostgreSQL без
    `DOBRE_LAPKI_TEST_CONNECTION` скипается.
- **`pr-checks.yml`** — полный гейт на Pull Request:
  - `unit` — переиспользует `unit.yml` через `workflow_call`, поэтому прогоны на пушах и в PR
    идентичны;
  - `client-build` — production-сборка SPA: strict-шаблоны и бюджеты бандла из `angular.json`;
  - `api-postgres` — те же тесты API, но на реальной PostgreSQL: service-контейнер `postgres:16`,
    схема применяется идемпотентными скриптами `backend/database/01–03`, строка подключения
    передаётся только через переменную окружения.

Все параметры подключения к тестовой БД хранятся в **секретах репозитория**
`POSTGRES_USER`, `POSTGRES_PASSWORD` и `POSTGRES_DB`
(Settings → Secrets and variables → Actions); в workflow и коде их нет. Их получают
service-контейнер, `psql` (пароль — через `PGPASSWORD`) и тесты (через
`DOBRE_LAPKI_TEST_CONNECTION`). Для PR из форка секреты недоступны — такой PR должен
запускаться из ветки этого же репозитория.

Новый прогон в той же ветке/PR отменяет предыдущий (`concurrency`). Имена джоб
`client-unit`, `api-unit`, `client-build`, `api-postgres` можно включить в required status checks
branch protection, чтобы PR нельзя было слить до зелёного CI. Статус `unit.yml` показывает бейдж
в начале README.

---

## Изображения

Фото животных приходят из API и в seed-данных заданы ссылками на `picsum.photos`. Если внешний
хост недоступен (офлайн, прокси, блокировка), все `<img>` используют директиву `appImgFallback`
(`shared/ui/img-fallback/img-fallback.directive.ts`): при ошибке загрузки подставляется локальная
SVG-заглушка (data URI, без сети).

---

## Дизайн-токены

Определены как CSS-переменные в `src/styles/_tokens.scss`.

| Переменная | Значение | Назначение |
| ---------- | -------- | ---------- |
| `--color-bg` | `#F6F4EF` | кремовый фон страниц |
| `--color-surface` | `#FFFFFF` | карточки, шапка |
| `--color-primary` | `#2F5D50` | кнопки, активные элементы |
| `--color-primary-hover` | `#265044` | hover основного цвета |
| `--color-primary-soft` | `#E4EDE9` | светлые подложки, бейджи |
| `--color-text` | `#1E2823` | основной текст |
| `--color-text-muted` | `#7C857F` | вторичный текст, метаданные |
| `--color-border` | `#E8E4DB` | бордеры карточек и инпутов |
| `--color-badge-pending-bg/text` | `#F7EDDD` / `#96762E` | бейдж «На рассмотрении» |
| `--color-badge-approved-bg/text` | `#E3EFE7` / `#2F5D50` | бейдж «Одобрено» |
| `--color-badge-rejected-bg/text` | `#F7E3DE` / `#A6503C` | бейдж «Отказано» |

Дополнительно:

- Радиусы: `--radius-sm: 10px` (кнопки/инпуты), `--radius-md: 16px` (карточки),
  `--radius-lg: 24px` (hero/баннеры), `--radius-pill: 999px` (бейджи, аватары).
- Тени: `--shadow-card-hover` — единственная, только на hover карточек.
- Сетка: `--container: 1200px`, центрирование через `.container`.
- Отступы: `--space-1…--space-16` кратны 4px.
- Типографика: Manrope + системный fallback. H1 32–40px/800, H2 22–24px/700, body 14–16px,
  метаданные 13–14px приглушённым цветом.

---

## Принятые решения

- **Иконки.** Официальные иконки `lucide-angular` с локальным резолвом вместо DI-токена
  `LUCIDE_ICONS`: набор `APP_ICONS` импортирует нужные иконки, а `IconComponent` выбирает иконку
  по kebab-имени и рендерит через `<lucide-icon [img]>`.
- **JWT в httpOnly-cookie.** Серверная аутентификация: JWT (HS256) с ролью в claim'ах хранится
  в httpOnly-cookie `access_token`, SPA не имеет доступа к токену и восстанавливает профиль через
  `/users/me`. Административные и модераторские операции закрыты `[Authorize(Roles = ...)]`;
  блокировка проверяется по БД на каждом запросе (`OnTokenValidated`).
- **Избранное** — отдельные add/remove endpoint'ы (`POST`/`DELETE /favorites/{animalId}`),
  список отдаётся постранично как id, чтобы не дублировать данные животных.
- **Пароли** хешируются PBKDF2 (`PasswordHasher`), в открытом виде не хранятся и не логируются.
- **Хранилище** — PostgreSQL: схема описана SQL-скриптами без миграций EF; животные и заявки
  читаются/пишутся чистым SQL через Npgsql (join'ы, динамические фильтры, пакетная загрузка фото),
  пользователи и избранное — через EF Core. In-memory-реализации остаются для тестов и запуска
  без базы данных.
- **Секреты** — `appsettings.Secrets.example.json` как шаблон; реальный
  `appsettings.Secrets.json` исключён из git.
- **Ошибки** — единый `ErrorResponse` для middleware, `InvalidModelStateResponseFactory` и
  доменных исключений (400/404/409), поэтому клиент всегда получает `{code,message,traceId}`.
- **Поиск в шапке** ведёт в каталог с `?q=`; каталог передаёт это как `search` в API.
- **«Забыли пароль?»** — toast-заглушка: восстановления пароля в учебном API нет.
- **Фото** — seed-ссылки `picsum.photos`; директиву `appImgFallback` решено оставить как защиту
  от битых внешних ссылок.
- **Сортировка каталога** вынесена в отдельный `FormControl`, потому что она находится вне
  блока фильтров и не должна сбрасываться вместе с ними.

---

## Проверка качества

- `npm run build` проходит без ошибок (production); `strict` + `strictTemplates`, без `any`.
- `dotnet build` — без предупреждений и ошибок; `dotnet test` — 108 тестов (104 проходят,
  4 регрессионных на PostgreSQL скипаются без `DOBRE_LAPKI_TEST_CONNECTION`).
- `npm run test:ci` — 22/22 в headless Chrome (`ChromeHeadlessNoSandbox`, как в CI).
- Все списки: skeleton → ошибка с кнопкой «Повторить» → пустое состояние.
- Формы: валидация, блокировка кнопки при невалидности/отправке, локальный спиннер, ошибки под
  полями, серверные ошибки — toast + консоль.
- Адаптив: сетка каталога 3 → 2 → 1, мобильная панель фильтров, бургер-меню в шапке.
- Доступность: семантические теги, `label`, `aria-label`/`aria-pressed`/`aria-expanded` на
  иконочных кнопках, `role="progressbar"` у глобального индикатора, видимые `:focus-visible`.
