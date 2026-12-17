# Відповідність user stories

Документ показує, які історії з [user-stories.md](user-stories.md) реалізовано і чим це перевірено. Звірено з кодом `main` на коміті `cd12aa2` (03.12.2026). Статуси: ✅ реалізовано · ⚠️ частково · ❌ не реалізовано. «Тести» — юніт-тести `StockFlow.Tests`; «БД» — `DatabaseChecks`; «WPF» — `WindowsChecks`; «Ручн.» — ручна перевірка за [scenarios.md](scenarios.md).

**Підсумок:** 33 ✅ з 33.

## Товари й категорії (Таня)

| Історія | Issue | Статус | Чим перевірено |
|---|---|---|---|
| Перегляд списку товарів | [#21](https://github.com/SemYanyshyn/StockFlow/issues/21) | ✅ | Тести: `ProductServiceTests` (фільтр за категорією); Ручн. |
| Додати категорію | [#22](https://github.com/SemYanyshyn/StockFlow/issues/22) | ✅ | Тести: `CategoryServiceTests` (обов'язкова назва, дубль, роль); БД: ICU-індекс «Напої/напої» |
| Пошук товару за назвою | [#152](https://github.com/SemYanyshyn/StockFlow/issues/152) | ✅ | Тести: `ProductTests`, `ProductServiceTests` (без регістру, разом із категорією); Ручн. |
| Додати товар | [#153](https://github.com/SemYanyshyn/StockFlow/issues/153) | ✅ | Тести: `ProductServiceTests`; БД: `product Add and GetById` |
| Редагувати товар | [#154](https://github.com/SemYanyshyn/StockFlow/issues/154) | ✅ | Тести: `ProductServiceTests` (заборона зміни одиниці виміру); БД: `product Update saves name and unit` |
| Видалити товар | [#155](https://github.com/SemYanyshyn/StockFlow/issues/155) | ✅ | Тести: `ProductServiceTests`; БД: `product with stock/movement: RESTRICT 23503 translated`, `unused product deleted` |
| Редагувати категорію | [#156](https://github.com/SemYanyshyn/StockFlow/issues/156) | ✅ | Тести: `CategoryServiceTests`; БД: `category Update saves new name` |
| Видалити категорію | [#157](https://github.com/SemYanyshyn/StockFlow/issues/157) | ✅ | Тести: `CategoryServiceTests`; БД: `Категорію не можна видалити: у ній 1 товар.` |
| Перегляд списку категорій | [#158](https://github.com/SemYanyshyn/StockFlow/issues/158) | ✅ | Тести: `CategoryServiceTests`; Ручн. |
| Пошук категорії | [#191](https://github.com/SemYanyshyn/StockFlow/issues/191) | ✅ | Тести: `CategoryTests`, `CategoryServiceTests`; Ручн. |

## Постачальники (Мар'ян)

| Історія | Issue | Статус | Чим перевірено |
|---|---|---|---|
| Додати постачальника | [#33](https://github.com/SemYanyshyn/StockFlow/issues/33) | ✅ | Тести: `SupplierServiceTests`; БД: `optional contacts are SQL NULL`; WPF: `employee supplier controls hidden` |
| Пошук постачальника | [#34](https://github.com/SemYanyshyn/StockFlow/issues/34) | ✅ | Тести: `SupplierTests`; WPF: `supplier save refreshes active search` |
| Редагувати постачальника | [#159](https://github.com/SemYanyshyn/StockFlow/issues/159) | ✅ | WPF: `supplier editor prefill`, `supplier cancellation leaves original unchanged`; БД: `supplier SQL update, Trim and NULL mapping` |
| Видалити постачальника | [#160](https://github.com/SemYanyshyn/StockFlow/issues/160) | ✅ | БД: `supplier FK 23503 translated by service`, `unused supplier removed`; WPF: `supplier deletion cancellation`, `supplier confirmed delete` |

## Накладні (Семен)

| Історія | Issue | Статус | Чим перевірено |
|---|---|---|---|
| Надходження | [#30](https://github.com/SemYanyshyn/StockFlow/issues/30) | ✅ | Тести: `StockMovementServiceTests`; БД: CHECK-обмеження, `InvoiceDatabaseChecks`; WPF: `receipt cannot be saved without a supplier`, `receipt commits, increases the actual stock`; `MovementChecks` |
| Списання | [#32](https://github.com/SemYanyshyn/StockFlow/issues/32) | ✅ | Тести: `StockMovementTests` (нестача товару); БД: `InvoiceConcurrencyChecks` (одна транзакція, `FOR UPDATE`); `MovementChecks` |
| Список накладних | [#161](https://github.com/SemYanyshyn/StockFlow/issues/161) | ✅ | Тести: `StockMovementListTests`; WPF: `invoice create button is hidden for Admin`, `empty search shows its own message` |

## Залишки, склади, звіти (Саша)

| Історія | Issue | Статус | Чим перевірено / чого бракує |
|---|---|---|---|
| Поточні залишки | [#31](https://github.com/SemYanyshyn/StockFlow/issues/31) | ✅ | Тести: `StockTests`; WPF: `екран залишків визначає критичний рядок`, `stock-balances-list` |
| Додати склад | [#57](https://github.com/SemYanyshyn/StockFlow/issues/57) | ✅ | Тести: `WarehouseServiceTests`; Ручн. (новий склад з'являється у формі накладної, бо дані форми завантажуються щоразу) |
| Звіт про рух товару за період | [#58](https://github.com/SemYanyshyn/StockFlow/issues/58) | ✅ | Тести: `StockReportingQueryServiceTests`; БД: `StockReportingDatabaseChecks`; WPF: `reports-with-data`, `reports-invalid-period` |
| Редагувати склад | [#162](https://github.com/SemYanyshyn/StockFlow/issues/162) | ✅ | Тести: `WarehouseServiceTests`; Ручн. |
| Видалити склад | [#163](https://github.com/SemYanyshyn/StockFlow/issues/163) | ✅ | Тести: `Delete_WhenWarehouseHasStock_LogsWarningAndThrowsValidationException`; БД: `stock_warehouse_id_fkey` і `stock_movements_warehouse_id_fkey blocks parent deletion`; Ручн. |
| Мінімальний поріг | [#164](https://github.com/SemYanyshyn/StockFlow/issues/164) | ✅ | Тести: `StockTests` (`UpdateMinThreshold`: відмова працівнику, поріг менше нуля, нульовий поріг, перерахунок критичного стану); БД: `StockRepository.UpdateMinThreshold changes only min_threshold`; WPF: `stock balances saves a threshold and immediately removes critical highlighting`, `stock balances rejects an empty threshold without changing the database`. PR #277 |
| Звіт про залишки | [#165](https://github.com/SemYanyshyn/StockFlow/issues/165) | ✅ | Тести: `GetStockBalances_УсіСклади_ПовертаєСумуПоТовару`, `GetStockBalances_КонкретнийСклад_ЗалишаєЙогоРядкиБезАгрегації`; WPF: `звіт про залишки підсумовує товар по всіх складах`, `звіт про залишки фільтрується за одним складом` |
| Звіт про рух за складами | [#166](https://github.com/SemYanyshyn/StockFlow/issues/166) | ✅ | Тести: `GetMovementReport_ФільтруєСкладІПовертаєПідсумкиЗаСкладом`, `GetMovementReport_УсіСклади_РахуєПідсумкиОкремоЗаСкладомТаОдиницею`; WPF: `звіт про рух відображає підсумки окремо за кожним складом` |

## Вхід і ролі (Мар'ян)

| Історія | Issue | Статус | Чим перевірено / чого бракує |
|---|---|---|---|
| Вхід | [#23](https://github.com/SemYanyshyn/StockFlow/issues/23) | ✅ | Тести: `AuthServiceTests`; WPF: `login VM invalid credentials`, `admin login VM establishes real context` |
| Створити користувача | [#24](https://github.com/SemYanyshyn/StockFlow/issues/24) | ✅ | Тести: `UserServiceTests`; БД: `user password persisted only as PBKDF2 hash`; WPF: `user creation command and list refresh` |
| Пошук і фільтр користувачів | [#167](https://github.com/SemYanyshyn/StockFlow/issues/167) | ✅ | БД: `Cyrillic search and role filter`; WPF: `user Cyrillic case-insensitive search`, `role filter displays empty-result state` |
| Редагувати користувача | [#168](https://github.com/SemYanyshyn/StockFlow/issues/168) | ✅ | WPF: `user editor prefill and immutable login mode`, `self-demotion refreshes context`; Тести: `UserServiceTests` (останній адмін) |
| Блокування й розблокування | [#169](https://github.com/SemYanyshyn/StockFlow/issues/169) | ✅ | WPF: `user block/unblock updates status`, `user UI shows self-block refusal`; БД: `unblocking restores login` |
| Видалити користувача | [#170](https://github.com/SemYanyshyn/StockFlow/issues/170) | ✅ | БД: `user FK 23503 translated`, `unused user removed`; WPF: `user confirmed deletion` |
| Меню за роллю | [#171](https://github.com/SemYanyshyn/StockFlow/issues/171) | ✅ | WPF: `employee login and shell permissions`, `employee user-screen access denied by service` |
| Недоступна БД | [#172](https://github.com/SemYanyshyn/StockFlow/issues/172) | ✅ | Усі екрани показують зрозуміле повідомлення, звернення до БД виконуються поза потоком UI. WPF: `connection failure handled by login VM without crash`, `stock balances displays a localized database-unavailable error`, `warehouses displays a localized database-unavailable error`, `reports displays a localized database-unavailable error`; Тести: `GetUserFacingErrorMessage_*` |

## Відомі обмеження

- **Видалення складу.** Те, що PostgreSQL забороняє видалити склад із залишками чи накладними, перевіряють `DatabaseChecks`. Реакцію сервісу на таку відмову перевіряє юніт-тест. Окремої перевірки на справжній БД, що `WarehouseRepository` перетворює помилку `23503` на повідомлення «Неможливо видалити склад…», немає: це перевірено вручну.
