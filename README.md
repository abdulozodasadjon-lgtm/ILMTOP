# ILMTOP

Локальный MVP каталога детских кружков с PostgreSQL, заявками и авторизацией.

## Локальный запуск

1. Запусти Docker Desktop.
2. В корне проекта запусти только базу:

   ```powershell
   docker compose up -d --wait db
   ```

3. Установи Node.js 22 или новее (нужен для сборки фронтенда на React). При первом `dotnet run` фронтенд соберётся сам.
4. В этом же окне запусти API и сайт:

   ```powershell
   dotnet run --project .\WebAPI\WebAPI.csproj --urls http://localhost:5267
   ```

5. Открой сайт: http://localhost:5267
6. Проверка API и базы данных: http://localhost:5267/api/health
7. Swagger/OpenAPI в Development: http://localhost:5267/openapi/v1.json

PostgreSQL запускается в Docker-контейнере на порту хоста `5433`, чтобы не конфликтовать с уже установленным PostgreSQL. Данные сохраняются в Docker volume `ilmtop-postgres-data`. API использует локальный .NET SDK, автоматически применяет миграции и добавляет начальные категории/центры при старте.

Полный вариант с API внутри контейнера также доступен через `docker compose --profile containerized up --build`, если Docker может скачать .NET SDK image и NuGet-пакеты.

Локальная учётная запись администратора по умолчанию:

- Телефон: `+992900000001`
- Пароль: `ChangeMe-Admin-2026`

Это только локальные значения для разработки. Для своих значений скопируй `.env.example` в `.env` и измени там пароль, JWT-ключ и пароль PostgreSQL. Не используй значения по умолчанию в production.

## Фронтенд (React)

Сайт написан на React (Vite, React Router) и лежит в папке `frontend`. Сборка (`npm run build`) кладёт готовые файлы в `WebAPI/wwwroot`, откуда их отдаёт .NET; сама папка `wwwroot` в git не хранится.

- Разработка с мгновенным обновлением страницы: запусти API (шаг 4 выше), затем в другом окне

  ```powershell
  cd frontend
  npm install
  npm run dev
  ```

  и открой http://localhost:5173 — запросы `/api` и `/uploads` уходят на API на порту 5267.
- После изменений фронтенда для запуска через `dotnet run` пересобери его: `npm run build` в папке `frontend`.
- Все адреса без `/api` (например `/catalog`, `/center/smart-kids`) открывает React-приложение. Старые адреса вида `/catalog.html` и `/center.html?id=…` перенаправляются на новые.

## Страницы сайта

Главная страница дополнена отдельными страницами каталога (`/catalog`), категорий (`/categories`), карты (`/map`), акций (`/offers`), избранного (`/favorites`), профиля (`/profile`), личного кабинета (`/dashboard`), панели контроля администратора (`/control`) и карточки центра (`/center/smart-kids`). Страницы каталога, карты, акций и центра загружают данные через API; избранное хранится в браузере на этом устройстве. Если внешняя фотография центра недоступна, вместо сломанного изображения показывается аккуратная заглушка. Карта использует Leaflet и подложку OpenStreetMap с обязательной атрибуцией; её можно масштабировать колесом мыши и перемещать перетаскиванием. Геолокация запрашивается только по нажатию; GPS-координаты используются локально и не отправляются в API или для загрузки тайлов. В production для геолокации потребуется HTTPS.

Настройки профиля находятся на `/profile`: фотография, отображаемое имя, восемь цветовых тем, русский/таджикский интерфейс, светлый/тёмный/системный режим, увеличенный текст, компактные карточки, уменьшение анимации и сортировка каталога сохраняются в браузере. Профиль аккаунта и номер телефона остаются серверными данными и здесь не редактируются.

Гости могут смотреть каталог, карту и карточки центров; для записи на курс нужна учётная запись родителя или ученика, связанного с родителем. При регистрации можно выбрать `Parent`, `Student`, `Teacher` или `Partner` (в интерфейсе — «Учебный центр»); обычная роль не нужна. Ученик регистрируется сам или через родителя, отправляет запрос на привязку по телефону родителя и получает доступ к записи только после подтверждения родителем. Публичная регистрация не выдаёт роль Admin: пользователь подаёт отдельную заявку, которую может одобрить только `SuperAdmin`.

Родитель отдельно подтверждает запрос центра на подключение каждого существующего ребёнка и может отозвать разрешение. Родитель или аккаунт «Учебный центр» может заявить существующий центр либо предложить новый; `Admin`/`SuperAdmin` проверяет заявку. После одобрения заявитель становится владельцем центра (`Partner`).

Владелец управляет только своим центром: создаёт аккаунты учителей, рассматривает запросы учителей и запрашивает у родителей разрешение на подключение учеников. Учитель может зарегистрироваться самостоятельно и отправить запрос выбранному центру. До одобрения центра он не видит учеников. После согласия родителя подключённый центр и его одобренные учителя видят имя и телефон ученика и могут вести результаты только этого центра. `Student` видит свои результаты, `Parent` — результаты только своих детей. `Admin` управляет родителями/учениками и проверяет заявки центров; `SuperAdmin` управляет всеми ролями и аккаунтами, а также рассматривает заявки на роль Admin. Проверки доступа выполняются API. Для выхода из кабинета используется кнопка «Выйти».

При запуске в `Development` учётная запись из `SeedAdmin` получает роль `SuperAdmin`. Для production задайте `SeedAdmin__Role=SuperAdmin`, `SeedAdmin__FullName`, `SeedAdmin__Phone` и `SeedAdmin__Password` через защищённые переменные окружения/user-secrets. Не используйте development-учётные данные в production. Миграция базы применяется при старте API.

## Возможности для центров и родителей

- **Профиль центра** (кабинет владельца): телефон, цена, описание, фото (JPEG/PNG/WebP до 3 МБ, хранится в папке `Uploads:Path`, в Docker — volume `ilmtop-uploads`). Телефон показывается на странице центра и используется для кнопок «Позвонить» и WhatsApp.
- **Отзывы и рейтинг**: отзыв оставляет родитель (или связанный ученик), у которого есть заявка в этот центр или подключённый к нему ребёнок. Один отзыв на центр, рейтинг и число отзывов пересчитываются автоматически.
- **Статусы заявок**: владелец центра меняет статус (Подтверждена, Посетил, Не ответили, Отклонена) в кабинете; родителю уходит SMS.
- **Уведомления**: о новой заявке центру приходит сообщение в Telegram (укажите `Notifications__TelegramBotToken` и в профиле центра — Telegram chat id). SMS сейчас пишутся в лог (`LoggingSmsSender`); чтобы отправлять настоящие, реализуйте `ISmsSender` для своего SMS-провайдера.
- **Пагинация** в админских списках: параметры `?page=1&pageSize=50`, общее число — в заголовке `X-Total-Count`; в списке пользователей есть поиск `?search=`.
- **Логи**: Serilog, в консоль и (вне Development) в `logs/ilmtop-.log` с ротацией по дням.

## Администраторы

Публичная регистрация не выдаёт `Admin`/`SuperAdmin`. Первого SuperAdmin создаёт `SeedAdmin` (см. выше). Дальше SuperAdmin в кабинете создаёт пользователей с любой ролью или меняет роль в списке пользователей; обычный пользователь может подать заявку на роль Admin, её одобряет SuperAdmin.

## Тесты

```powershell
docker compose up -d --wait db
dotnet test
```

Интеграционные тесты поднимают API на временной базе в PostgreSQL (адрес сервера — `ILMTOP_TEST_POSTGRES`, по умолчанию `localhost:5433` из docker compose) и удаляют её после прогона.

## API

- `GET /api/health` — статус API и соединения с базой.
- `GET /api/categories` — категории из PostgreSQL.
- `GET /api/centers?category=Футбол&district=Сино&age=8` — фильтрация центра.
- `POST /api/leads` — создать заявку и сохранить промокод (вход обязателен; Parent или Student с подтверждённым родителем).
- `POST /api/auth/register` — создать аккаунт Parent, Student, Teacher или Partner; Admin/SuperAdmin выбрать нельзя.
- `POST /api/auth/login` — вход; JWT устанавливается в HttpOnly cookie.
- `POST /api/auth/logout` — удалить cookie входа.
- `GET /api/auth/me` — текущий авторизованный пользователь.
- `GET /api/parent/leads` — история заявок родителя (требуется роль Parent).
- `GET /api/partner/leads` — заявки партнёра (требуется роль Partner).
- `POST /api/center-applications` — подать заявку на новый или существующий центр (Parent/Partner).
- `GET /api/admin/center-applications` и `PATCH /api/admin/center-applications/{id}` — проверить заявку (Admin/SuperAdmin).
- `GET /api/center/{centerId}/students` — список одобренных учеников центра (Partner/Teacher).
- `POST /api/center/{centerId}/student-requests` — запросить у родителя подключение ученика (Partner).
- `GET /api/parent/center-enrollment-requests` и `PATCH /api/parent/center-enrollment-requests/{centerId}/{studentId}` — решение родителя.
- `POST /api/teacher/center-requests` — запрос учителя на доступ к центру.
- `POST /api/student/parent-link-requests` — запрос ученика на привязку к родителю.
- `GET /api/student/parent-link-status` — статус привязки ученика к родителю.
- `GET /api/parent/student-link-requests` и `PATCH /api/parent/student-link-requests/{studentId}` — подтверждение или отклонение связи родителем.
- `GET /api/account/admin-application` и `POST /api/account/admin-application` — статус и заявка пользователя на роль Admin.
- `GET /api/superadmin/admin-applications` и `PATCH /api/superadmin/admin-applications/{id}` — рассмотрение заявок на Admin (только SuperAdmin).
- `GET /api/admin/leads` — все заявки (SuperAdmin, пагинация).
- `GET /api/centers/{id}` — карточка центра; `GET /api/centers/{id}/reviews`, `PUT|DELETE /api/centers/{id}/reviews/mine` — отзывы.
- `PUT /api/center/{id}/profile`, `POST|DELETE /api/center/{id}/photo` — профиль и фото центра (владелец).
- `PATCH /api/partner/leads/{id}/status` — статус заявки (владелец центра); `GET /api/partner/leads?status=Confirmed`.
- `DELETE /api/admin/reviews/{id}` — удалить отзыв (Admin/SuperAdmin).
- `POST /api/admin/partners` — создать учётную запись партнёра (требуется роль SuperAdmin).
- `PUT /api/admin/centers/{centerId}/owner` — назначить владельца центру (требуется роль SuperAdmin).

Строка подключения для разработки находится в `WebAPI/appsettings.Development.json` (`localhost:5433`, совпадает с `docker compose up -d db`). В production задайте `ConnectionStrings__DefaultConnection`, `Jwt__Key` и `SeedAdmin__*` через переменные окружения: API не запустится с паролями и ключами из этого README.

## Остановка

```powershell
docker compose down
```

Данные PostgreSQL сохраняются в volume. Чтобы намеренно удалить локальную базу вместе с данными, используй `docker compose down --volumes`.
