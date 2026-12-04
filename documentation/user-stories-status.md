# Відповідність user stories

Документ показує, які історії з [user-stories.md](user-stories.md) реалізовано і чим це перевірено. Звірено з кодом `main` на коміті `cd12aa2` (03.12.2026), завдання TA10-2. Статуси: ✅ реалізовано · ⚠️ частково · ❌ не реалізовано. «Тести» — юніт-тести `StockFlow.Tests`; «БД» — `DatabaseChecks`; «WPF» — `WindowsChecks`; «Ручн.» — ручна перевірка за [scenarios.md](scenarios.md).

**Підсумок:** 33 ✅ з 33.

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
| Видалити склад | ✅ | Ручн. Репозиторій перекладає відмову 23503 у повідомлення «Неможливо видалити склад…», але БД-перевірки на це немає |
| Мінімальний поріг | ✅ | Тести: `StockTests` (`UpdateMinThreshold`: відмова працівнику, поріг менше нуля, нульовий поріг, перерахунок критичного стану); БД: `StockRepository.UpdateMinThreshold changes only min_threshold`; WPF: `stock balances saves a threshold and immediately removes critical highlighting`, `stock balances rejects an empty threshold without changing the database`. PR #277 |
| Звіт про залишки | ✅ | Тести: `GetStockBalances_УсіСклади_ПовертаєСумуПоТовару`, `GetStockBalances_КонкретнийСклад_ЗалишаєЙогоРядкиБезАгрегації`; WPF: `звіт про залишки підсумовує товар по всіх складах`, `звіт про залишки фільтрується за одним складом` |
| Звіт про рух за складами | ✅ | Тести: `GetMovementReport_ФільтруєСкладІПовертаєПідсумкиЗаСкладом`, `GetMovementReport_УсіСклади_РахуєПідсумкиОкремоЗаСкладомТаОдиницею`; WPF: `звіт про рух відображає підсумки окремо за кожним складом` |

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
| Недоступна БД | ✅ | Усі екрани показують зрозуміле повідомлення, звернення до БД виконуються поза потоком UI. WPF: `connection failure handled by login VM without crash`, `stock balances displays a localized database-unavailable error`, `warehouses displays a localized database-unavailable error`, `reports displays a localized database-unavailable error`; Тести: `GetUserFacingErrorMessage_*` |

## Що лишилося

Історії, яких бракувало під час першої звірки (мінімальний поріг, звіт про залишки, звіт про рух за складами, повідомлення про недоступну БД на екранах складів, залишків і звітів), реалізовано в PR #277 і коміті `19540ec`.

| Що | Власник | Пріоритет |
|---|---|---|
| Перевірка БД для відмови видалити склад із залишками | Саша | бажано |
