# Відповідність user stories

Документ показує, які історії з [user-stories.md](user-stories.md) реалізовано і чим це перевірено. Звірено з кодом `main` на коміті `974b9b1` (03.12.2026), завдання TA10-2. Статуси: ✅ реалізовано · ⚠️ частково · ❌ не реалізовано. «Тести» — юніт-тести `StockFlow.Tests`; «БД» — `DatabaseChecks`; «WPF» — `WindowsChecks`; «Ручн.» — ручна перевірка за [scenarios.md](scenarios.md).

**Підсумок:** 29 ✅ · 2 ⚠️ · 2 ❌ з 33.

## Товари й категорії (Таня)

| Історія | Статус | Чим перевірено |
|---|---|---|
| Перегляд списку товарів | ✅ | Тести: `ProductServiceTests` (фільтр за категорією); Ручн. |
| Додати категорію | ✅ | Тести: `CategoryServiceTests` (обов'язкова назва, дубль, роль); БД: ICU-індекс «Напої/напої» |
| Пошук товару за назвою | ✅ | Тести: `ProductTests`, `ProductServiceTests` (без регістру, разом із категорією); Ручн. |
| Додати товар | ✅ | Тести: `ProductServiceTests`; БД: `product Add and GetById` |
| Редагувати товар | ✅ | Тести: `ProductServiceTests` (заборона зміни одиниці виміру); БД: `product Update saves name and unit` |
| Видалити товар | ✅ | Тести: `ProductServiceTests`; БД: `product with stock/movement: RESTRICT 23503 translated`, `unused product deleted` |
| Редагувати категорію | ✅ | Тести: `CategoryServiceTests`; БД: `category Update saves new name` |
| Видалити категорію | ✅ | Тести: `CategoryServiceTests`; БД: `Категорію не можна видалити: у ній 1 товар.` |
| Перегляд списку категорій | ✅ | Тести: `CategoryServiceTests`; Ручн. |
| Пошук категорії | ✅ | Тести: `CategoryTests`, `CategoryServiceTests`; Ручн. |

## Постачальники (Мар'ян)

| Історія | Статус | Чим перевірено |
|---|---|---|
| Додати постачальника | ✅ | Тести: `SupplierServiceTests`; БД: `optional contacts are SQL NULL`; WPF: `employee supplier controls hidden` |
| Пошук постачальника | ✅ | Тести: `SupplierTests`; WPF: `supplier save refreshes active search` |
| Редагувати постачальника | ✅ | WPF: `supplier editor prefill`, `supplier cancellation leaves original unchanged`; БД: `supplier SQL update, Trim and NULL mapping` |
| Видалити постачальника | ✅ | БД: `supplier FK 23503 translated by service`, `unused supplier removed`; WPF: `supplier deletion cancellation`, `supplier confirmed delete` |

## Накладні (Семен)

| Історія | Статус | Чим перевірено |
|---|---|---|
| Надходження | ✅ | Тести: `StockMovementServiceTests`; БД: CHECK-обмеження, `InvoiceDatabaseChecks`; WPF: `receipt cannot be saved without a supplier`, `receipt commits, increases the actual stock`; `MovementChecks` |
| Списання | ✅ | Тести: `StockMovementTests` (нестача товару); БД: `InvoiceConcurrencyChecks` (одна транзакція, `FOR UPDATE`); `MovementChecks` |
| Список накладних | ✅ | Тести: `StockMovementListTests`; WPF: `invoice create button is hidden for Admin`, `empty search shows its own message` |

## Залишки, склади, звіти (Саша)

| Історія | Статус | Чим перевірено / чого бракує |
|---|---|---|
| Поточні залишки | ✅ | Тести: `StockTests`; WPF: `екран залишків визначає критичний рядок`, `stock-balances-list` |
| Додати склад | ✅ | Тести: `WarehouseServiceTests`; Ручн. (новий склад з'являється у формі накладної, бо дані форми завантажуються щоразу) |
| Звіт про рух товару за період | ✅ | Тести: `StockReportingQueryServiceTests`; БД: `StockReportingDatabaseChecks`; WPF: `reports-with-data`, `reports-invalid-period` |
| Редагувати склад | ✅ | Тести: `WarehouseServiceTests`; Ручн. |
| Видалити склад | ✅ | Ручн. Зауваження: немає БД-перевірки відмови 23503 для складу; повідомлення береться з `ex.Message` |
| **Мінімальний поріг** | ❌ | У `main` немає ні методу зміни порогу в `StockService`, ні поля у вікні залишків. Робота є в гілці `feature/sa7-5-min-threshold`, але PR #263 і #268 закрито без злиття |
| **Звіт про залишки** | ⚠️ | Підсвічування є. Бракує: вибору одного складу у звіті та підсумку на товар для «усіх складів» — зараз рядки лише в розрізі товар × склад |
| **Звіт про рух за складами** | ❌ | Немає підсумків надходжень і списань на склад і фільтра за одним складом. Наявний звіт групує за товаром і складом |

## Вхід і ролі (Мар'ян)

| Історія | Статус | Чим перевірено / чого бракує |
|---|---|---|
| Вхід | ✅ | Тести: `AuthServiceTests`; WPF: `login VM invalid credentials`, `admin login VM establishes real context` |
| Створити користувача | ✅ | Тести: `UserServiceTests`; БД: `user password persisted only as PBKDF2 hash`; WPF: `user creation command and list refresh` |
| Пошук і фільтр користувачів | ✅ | БД: `Cyrillic search and role filter`; WPF: `user Cyrillic case-insensitive search`, `role filter displays empty-result state` |
| Редагувати користувача | ✅ | WPF: `user editor prefill and immutable login mode`, `self-demotion refreshes context`; Тести: `UserServiceTests` (останній адмін) |
| Блокування й розблокування | ✅ | WPF: `user block/unblock updates status`, `user UI shows self-block refusal`; БД: `unblocking restores login` |
| Видалити користувача | ✅ | БД: `user FK 23503 translated`, `unused user removed`; WPF: `user confirmed deletion` |
| Меню за роллю | ✅ | WPF: `employee login and shell permissions`, `employee user-screen access denied by service` |
| **Недоступна БД** | ⚠️ | Товари, категорії, постачальники, користувачі, накладні й вхід показують зрозуміле повідомлення (WPF: `connection failure handled by login VM without crash`). Склади, залишки й звіти показують сирий `ex.Message` (технічний текст Npgsql англійською), а склади ще й звертаються до БД у потоці UI, тож вікно «зависає» на час тайм-ауту |

## Що лишилося

| Що | Власник | Пріоритет |
|---|---|---|
| Мінімальний поріг: відновити роботу з гілки `feature/sa7-5-min-threshold` разом із тестами валідації (#235) | Саша | критично, фаза 3 |
| Звіт про залишки й звіт про рух за складами: доробити або звузити історії в `user-stories.md`. На [wireframe звітів](diagrams/wireframes/wireframe-reports.png) є лише звіт у розрізі товар × склад, як зараз | Саша | рішення команди |
| Склади, залишки й звіти: людські повідомлення замість `ex.Message`; склади — звернення до БД поза потоком UI | Саша | SA9-1, SA9-3 |
| Перевірка БД для відмови видалити склад із залишками | Саша | бажано |
