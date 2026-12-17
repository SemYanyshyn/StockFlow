# Стратегія тестування StockFlow

Документ описує, як і що ми тестуємо, як запускати перевірки та де їхні межі. Результати перевірок із датами та SHA наведено в розділі [«Результати прогону»](#результати-прогону).

## 1. Мета й обсяг

Тести гарантують бізнес-правила (валідація, права ролей, заборона видаляти пов'язані записи, правила накладних), цілісність даних у PostgreSQL (обмеження схеми, транзакції, конкурентні зміни) і поведінку частини WPF-екранів (команди ViewModel, видимість дій за роллю, обробка помилок без падіння).

Тести **не** гарантують візуальний вигляд екранів (кольори, розташування — це ручна перевірка зі скріншотами в PR) і продуктивність на великих обсягах даних: її ми не вимірювали.

## 2. Рівні тестування

| Рівень | Проєкт | Що перевіряє | Інструмент | Кількість | Де запускається |
|---|---|---|---|---|---|
| Модульні | `tests/StockFlow.Tests` | домен, сервіси, реєстрація DI, конфігурація; без бази | xUnit, ручні фейки | 535 тестів | job `build-and-test`; локально `dotnet test` |
| Перевірки БД | `tests/StockFlow.DatabaseChecks` | репозиторії на справжній PostgreSQL, обмеження схеми, ICU-унікальність, конкурентні зміни | консольна програма, Npgsql | 244 перевірки | jobs `database-checks` і `windows-checks`; локально `scripts/Verify-Isolated.ps1` |
| Перевірки WPF | `tests/StockFlow.WindowsChecks` | ViewModel і XAML реальних екранів: вхід, постачальники, користувачі, накладні, права ролей, помилки підключення | консольна програма, WPF Dispatcher | 77 перевірок | job `windows-checks`; локально `scripts/Verify-Isolated.ps1` |
| Перевірки накладних і звітів | `tests/StockFlow.MovementChecks` | запити списку накладних і звітів на справжньому PostgreSQL | консольна програма, Npgsql | 18 перевірок | job `database-checks`; локально `scripts/Verify-Movements-Isolated.sh` (macOS, Linux) |

Перевірки БД і WPF запускаються окремо від `StockFlow.sln` з PostgreSQL із підтримкою ICU. Для WPF потрібна Windows. Обидві програми приймають лише рядок підключення до БД `stockflow_isolated_*` на loopback-адресі.

Кількості в таблиці відповідають прогону від 17.12.2026.

### Результати прогону

**Базовий автоматизований прогін перед фінальним тестуванням:** [CI від 04.12.2026](https://github.com/SemYanyshyn/StockFlow/actions/runs/47284400128), коміт `52cb3df`: 505/505 модульних тестів, 244/244 перевірок БД, 70/70 автоматизованих WPF-перевірок і успішний прогін міграцій. Цей запуск не включав `MovementChecks` та ручне тестування. Не зараховувати як фінальний результат #273.

#### Перевірка кандидата від 17.12.2026

Перевірений коміт `main` — [`7dd0afb9da8248ebf7995f059459ae7665613ac8`](https://github.com/SemYanyshyn/StockFlow/commit/7dd0afb9da8248ebf7995f059459ae7665613ac8). До нього ввійшли #295, #296 і #297. Локальні перевірки повторено 17.12.2026 у чистому клоні на macOS ARM64 з .NET SDK 8.0.428. Командне погодження фінального SHA очікується в [#273](https://github.com/SemYanyshyn/StockFlow/issues/273).

Між перевіреним `7dd0afb` і [`a4c8219`](https://github.com/SemYanyshyn/StockFlow/commit/a4c8219d2d43a92f702941fedafdc8cbde61a851) змінилася лише документація в PR #310. Якщо виправлення #308 змінить код, оновимо SHA та результати після успішного CI для нового коміту.

| Перевірка | Фактичний результат | Доказ |
|---|---|---|
| `dotnet test StockFlow.sln -c Release` | 535/535, 0 невдалих, 0 пропущених. Для таргетингу Windows на macOS задано `EnableWindowsTargeting=true`. | [CI `build-and-test` для того самого SHA](https://github.com/SemYanyshyn/StockFlow/actions/runs/50092214470/job/154441154896) |
| Форматування і Release-збірка | Пройшли, 0 попереджень збірки | [CI `build-and-test`](https://github.com/SemYanyshyn/StockFlow/actions/runs/50092214470/job/154441154896) |
| `MovementChecks` через `scripts/Verify-Movements-Isolated.sh` | 18/18 на новому локальному кластері PostgreSQL 18.4 з актуальною схемою і seed. CI також дав 18/18 на окремій свіжій БД PostgreSQL 16. | [CI `database-checks`](https://github.com/SemYanyshyn/StockFlow/actions/runs/50092214470/job/154441155102) |
| `scripts/Verify-Isolated.ps1` на Windows | Повторний CI від 17.12.2026 пройшов. `DatabaseChecks` — 244/244, програмні `WindowsChecks` — 77/77, перевірки міграцій — пройшли. | [CI `windows-checks`, спроба 2](https://github.com/SemYanyshyn/StockFlow/actions/runs/50092214470/job/154464632937) |

Локальний `dotnet test` завершився рядком `Failed: 0, Passed: 535, Skipped: 0, Total: 535`. `MovementChecks` завершився рядком `All 18 PostgreSQL movement and report checks passed.` Обидві команди повернули код `0`.

##### Ручний прогін WPF

Стан на 17.12.2026 — ручний прогін під обома ролями вирішено пропустити. Результати для цих сценаріїв відсутні. [Рішення в #273](https://github.com/SemYanyshyn/StockFlow/issues/273).

| Роль | Сценарій | Фактичний статус |
|---|---|---|
| Admin | Вхід, доступна навігація, вихід і відмова у створенні накладної | Не виконано |
| Employee | Вхід, доступна навігація, вихід і відмова в керуванні користувачами | Не виконано |
| Admin | Товари, категорії, постачальники, склади, залишки, користувачі та журнал із меню | Не виконано |
| Employee | Надходження з постачальником і зміна залишку | Не виконано |
| Employee | Списання без постачальника і зміна залишку | Не виконано |
| Employee | Фільтри списку та деталі накладної | Не виконано |
| Employee | Списання понад залишок, відмова, збереження полів і залишку | Не виконано |
| Admin | Звіт за коректний та перевернутий періоди | Не виконано |
| Employee | Звіт за коректний та перевернутий періоди | Не виконано |
| Admin | Кнопки «Сформувати» й «Експорт» у вікні шириною 1000 | Не виконано. Відстежується в [#308](https://github.com/SemYanyshyn/StockFlow/issues/308) |
| Employee | Кнопки «Сформувати» й «Експорт» у вікні шириною 1000 | Не виконано. Відстежується в [#308](https://github.com/SemYanyshyn/StockFlow/issues/308) |
| Employee | Зупинка тестової БД перед відкриттям форми, відновлення і повтор | Не виконано |
| Employee | Зупинка тестової БД перед збереженням, стан полів, відновлення і повтор | Не виконано |
| Employee | Зупинка тестової БД перед фільтрацією, стан фільтрів, відновлення і повтор | Не виконано |
| Employee | Записи журналу для збоїв тестової БД | Не виконано |

[#308](https://github.com/SemYanyshyn/StockFlow/issues/308) відкрито з міткою `bug` і призначено @loktiska за спостереженням із [#307](https://github.com/SemYanyshyn/StockFlow/pull/307). Для README (#300) і презентації передано підтверджені результати автоматизованих перевірок кандидата.

#### Історичний прогін

Чистий клон `main`, без `appsettings.json` і локальних налаштувань, .NET SDK 8.0.427, PostgreSQL 17 на Windows 10.

| Набір | Кількість | Результат | Дата | Коміт |
|---|---|---|---|---|
| Модульні (`dotnet test -c Release`) | 446 | усі пройшли | 27.11.2026 | `6c1816e` |
| `DatabaseChecks` (`Verify-Isolated.ps1`) | 198 | усі пройшли | 27.11.2026 | `6c1816e` |
| `WindowsChecks` (`Verify-Isolated.ps1`) | 47 | усі пройшли | 27.11.2026 | `6c1816e` |
| Міграції (`Verify-Isolated.ps1`) | — | пройшли | 27.11.2026 | `6c1816e` |
| `MovementChecks` | 15 | усі пройшли | 20.11.2026 | `3288910` |
| Покриття рядків: Domain / BusinessLogic | 97,5 % / 94,0 % | гілки BusinessLogic 86,5 % | 27.11.2026 | `6c1816e` |

Збірка з `-warnaserror` дала 0 попереджень, `dotnet format --verify-no-changes` змін не знайшов. Той самий коміт у CI: усі три jobs зелені. [Прогін на `main`](https://github.com/SemYanyshyn/StockFlow/actions/runs/45957534968)

Покриття рахує лише модульні тести, тому DataAccess має 17,1 %: репозиторії перевіряють `DatabaseChecks` на справжньому PostgreSQL. `Verify-Movements-Isolated.sh` розрахований на macOS і Linux, тож на Windows ті самі кроки (тимчасовий кластер, схема, seed, `dotnet run`) виконано вручну. У прогоні 27.11 `MovementChecks` не запускали, тому в таблиці лишився результат від 20.11.

## 3. Що де тестуємо

| Правило | Рівень |
|---|---|
| Валідація полів, межі довжини, обчислення (`Validate`, `Apply`, `MatchesSearch`, `Filter`) | модульні |
| Права ролей у сервісах (Адмін / Працівник) | модульні |
| Унікальність, `ON DELETE RESTRICT`, `CHECK`, транзакції, блокування рядка | перевірки БД |
| Видимість кнопок за роллю, фільтрація й повідомлення на екрані | перевірки WPF |
| Транзакційна логіка сервісу | модульні з фейками плюс перевірки БД |

Якщо правило дублюється в коді й у базі (як унікальність назви категорії), тестуємо обидва місця: сервіс — модульним тестом, базу — перевіркою БД.

## 4. Дані й фейки

- Репозиторії підмінюються ручними фейками всередині тестових класів (наприклад, `FakeCategoryRepository` у `CategoryServiceTests`). Бібліотеку імітацій не використовуємо: фейк рахує виклики (`AddCalls`, `DeleteCalls`) і вміє кидати потрібний виняток (`ThrowDuplicateOnAdd`).
- Перевірки БД і WPF ніколи не працюють із робочою базою. Скрипт створює окремий кластер PostgreSQL на вільному порту, бази `stockflow_isolated_*` з `database/01_schema.sql` і `database/02_seed.sql`, а наприкінці зупиняє кластер.
- Тестові дані — це `02_seed.sql` плюс записи, які перевірка створює сама з випадковим суфіксом.

## 5. Угоди

- **Назви нових тестів**: `Метод_Сценарій_Результат`, наприклад `Validate_WriteOffAboveStock_ReturnsError`. Наявні тести не перейменовуємо, щоб не створювати шум у diff.
- **Структура**: Arrange-Act-Assert; один тест перевіряє одну поведінку.
- **Тест відмови в кожному PR**: нова логіка не мерджиться без тесту, і хоча б один тест перевіряє відмову.
- **Відмова перевіряється повністю**: текст повідомлення дослівно (через константу сервісу, наприклад `CategoryService.DuplicateNameMessage`) і те, що репозиторій не викликався (`Assert.Equal(0, repository.AddCalls)`).

## 6. Крайові ситуації

Каталог із реальними назвами тестів — у розділі [«Крайові ситуації»](#крайові-ситуації) нижче.

## 7. Запуск

```powershell
dotnet restore
dotnet build StockFlow.sln -c Release
dotnet test StockFlow.sln -c Release

# список усіх тестів (перевірити, що тест із каталогу існує)
dotnet test StockFlow.sln --list-tests

# один клас або тест за частиною назви
dotnet test StockFlow.sln --filter "FullyQualifiedName~CategoryServiceTests"

# перевірки БД і WPF у тимчасовому кластері (шлях до bin вашої версії PostgreSQL)
.\scripts\Verify-Isolated.ps1 -PostgreSqlBin 'C:\Program Files\PostgreSQL\17\bin'
```

`-SkipWindowsChecks` пропускає WPF-перевірки. Журнали й рендери скрипт кладе в `TestResults/`, Git їх ігнорує.

Для ручного прогону на Linux потрібні .NET SDK 8, Python 3 і бінарні файли PostgreSQL 16 з ICU. Запустіть з кореня репозиторію.

```bash
(
  set -e
  pg_bin=$(pg_config --bindir)
  cluster=$(mktemp -d)
  port=$(python3 -c 'import socket; s = socket.socket(); s.bind(("127.0.0.1", 0)); print(s.getsockname()[1])')
  "$pg_bin/initdb" -D "$cluster/data" --encoding=UTF8 --locale=C --auth=trust -U stockflow_check
  "$pg_bin/pg_ctl" -D "$cluster/data" -l "$cluster/server.log" -o "-h 127.0.0.1 -p $port -k $cluster" -w start
  trap '"$pg_bin/pg_ctl" -D "$cluster/data" -m fast -w stop' EXIT
  export PGHOST=127.0.0.1 PGPORT="$port" PGUSER=stockflow_check PGDATABASE=stockflow_isolated_ci
  "$pg_bin/createdb" "$PGDATABASE"
  "$pg_bin/psql" -X -v ON_ERROR_STOP=1 -f database/01_schema.sql -f database/02_seed.sql
  export STOCKFLOW_TEST_CONNECTION="Host=$PGHOST;Port=$PGPORT;Database=$PGDATABASE;Username=$PGUSER;Timeout=3;Command Timeout=15"
  dotnet run --project tests/StockFlow.DatabaseChecks/StockFlow.DatabaseChecks.csproj -c Release
)
```

Після завершення PostgreSQL зупиниться. Шлях до тимчасового каталогу покаже `initdb`.

## 8. CI

Workflow `CI` запускається для PR у `main` та push у `main` і має три jobs. Станом на 04.12.2026 обов’язковий для злиття у `main` лише `build-and-test`. [Конфігурація workflow](../.github/workflows/ci.yml) · [Прогін на `main`](https://github.com/SemYanyshyn/StockFlow/actions/runs/47284400128)

`build-and-test` на Windows виконує restore, перевірку форматування (`dotnet format --verify-no-changes`), Release-збірку з `-warnaserror` і xUnit зі збором покриття. Ту саму перевірку форматування й збірку з `-warnaserror` проходять `DatabaseChecks`, `WindowsChecks` і `MovementChecks`, бо вони не входять у `StockFlow.sln`. Резюме покриття видно на сторінці запуску (**Summary**), HTML-звіт — в артефакті `coverage-html`, який зберігається 14 днів. Порога покриття немає. Результати xUnit (`.trx`) публікуються в артефакті `test-results` і тоді, коли тести впали. [Локальний запуск і звіт](../README.md#ci)

`DatabaseChecks` та її залежності мають цільову платформу `net8.0`. В окремому job `database-checks` на Ubuntu PostgreSQL 16 з ICU працює як сервіс. `psql` застосовує схему та seed, після чого `dotnet run` використовує `STOCKFLOW_TEST_CONNECTION` з loopback-адресою й іменем `stockflow_isolated_ci`.

Той самий job запускає `MovementChecks` у новій базі `stockflow_isolated_movements` із тією самою схемою та seed. Окрема база потрібна для перевірок порожнього списку, меж дат і вибірки звітів без даних від `DatabaseChecks`. Локальний варіант — `scripts/Verify-Movements-Isolated.sh`.

У `windows-checks` скрипт `Verify-Isolated.ps1` створює тимчасовий кластер і запускає перевірки БД, WPF та міграцій. `WindowsChecks` має цільову платформу `net8.0-windows` і програмно рендерить WPF через STA Dispatcher. Якщо job падає, логи з `TestResults/isolated-checks` і `server.log` тимчасового кластера потрапляють в артефакт `isolated-check-logs`. У `database-checks` при падінні виводиться лог контейнера PostgreSQL.

`database-checks` і `windows-checks` були зелені в п’яти послідовних push-прогонах `main`: [e51b85b](https://github.com/SemYanyshyn/StockFlow/actions/runs/47206181108), [e389d40](https://github.com/SemYanyshyn/StockFlow/actions/runs/47281752507), [6d74b75](https://github.com/SemYanyshyn/StockFlow/actions/runs/47284015995), [5777833](https://github.com/SemYanyshyn/StockFlow/actions/runs/47284225020), [52cb3df](https://github.com/SemYanyshyn/StockFlow/actions/runs/47284400128). Зміна ruleset і перевірка блокування злиття залишаються в #221 та #230; зелений CI сам не робить job обов’язковим.

## 9. Баги й регресії

Помилка оформлюється issue з лейблом `bug`: кроки, очікувано, фактично, скріншот. Спершу пишемо тест, який її відтворює й падає, потім виправлення, після якого тест зелений. Назва тесту додається в issue.

## 10. Рефакторинг

Правило: тести зелені до змін і після, нових функцій у PR рефакторингу немає. Приклади — у розділі [«Приклади рефакторингу»](#приклади-рефакторингу) нижче.

## 11. Обмеження й прогалини

- Екрани «Товари» й «Категорії» не мають WPF-перевірок: їх перевіряли вручну в PR (скріншоти) і UI Automation-скриптами, які в репозиторій не входять.
- `database-checks` і `windows-checks` поки не обов’язкові для злиття (розділ 8).
- `WindowsChecks` перевіряє, що пункт «Відкрити папку журналів» видно Адміністратору й приховано для Працівника; команда використовує фактичний каталог файлового журналу.
- Запити звітів перевіряються на PostgreSQL у `StockReportingDatabaseChecks` і `MovementChecks`. `WindowsChecks` перевіряє дані, стани й відображення екранів звітів та залишків (закриття #234); автоматизований WPF-рендеринг не замінює ручного прогону для #273.
- Покриття коду показуємо як інформацію, а не як вимогу. Воно не враховує перевірки БД і WPF.

---

## Крайові ситуації

Рядки всіх модулів, що є в `main` на коміті `6c1816e`.

| № | Модуль | Ситуація | Очікувана поведінка | Тест | Рівень |
|---|---|---|---|---|---|
| 1 | Категорії | Назва рівно 100 символів | Приймається | `CategoryTests.NameAtMaxLengthIsAccepted` | модульний |
| 2 | Категорії | Назва 101 символ | «Назва категорії не може бути довшою за 100 символів.», запис не зберігається | `CategoryServiceTests.TooLongNameIsRejectedWithoutSaving` | модульний |
| 3 | Категорії | Назва `null`, порожня або з самих пробілів | «Назва категорії обов'язкова.», запис не зберігається | `CategoryServiceTests.MissingNameIsRejectedWithoutSaving` | модульний |
| 4 | Категорії | Дубль іншим регістром: «Напої» / «НАПОЇ» / «  напої », «Ґудзики» / «ґудзики» | «Категорія з такою назвою вже існує.», запис не зберігається | `CategoryServiceTests.DuplicateNameIsRejectedWithoutSaving` | модульний |
| 5 | Категорії | Той самий дубль в обхід сервісу, база з локаллю C | Унікальний ICU-індекс відхиляє, репозиторій кидає `DuplicateNameException` | `DatabaseChecks`: «ICU unique index rejects Напої/напої in locale C» | БД |
| 6 | Категорії | «ї» і «і» в назві | Різні назви, не дублікат | `DatabaseChecks`: «ICU keeps Ukrainian accents distinct» | БД |
| 7 | Категорії | Перейменування «напої» → «Напої» (лише регістр власної назви) | Дозволено | `CategoryServiceTests.CategoryCanChangeCaseOfItsOwnName` | модульний |
| 8 | Категорії | Видалення категорії, у якій 1, 3, 5, 11, 12, 21, 22 товари | Відмова з правильним відмінком: «Категорію не можна видалити: у ній 21 товар.», «… 22 товари.», «… 11 товарів.» | `CategoryServiceTests.CategoryWithProductsIsNotDeletedAndCountIsShown` | модульний |
| 9 | Категорії | Пошук із `null`, порожнім рядком або пробілами | Повертає всі категорії | `CategoryTests.EmptyQueryMatchesEveryCategory` | модульний |
| 10 | Товари | Пошук «МОЛОКО», «мол», «  мол  » | Знаходить «Молоко» | `ProductTests.MatchingQueryIsFound` | модульний |
| 11 | Товари | Пошук «ґудзики ЇЖАЧОК» | Знаходить «Ґудзики їжачок» | `ProductTests.SearchIgnoresCaseOfUkrainianLetters` | модульний |
| 12 | Товари | Фільтр: категорія + пошук без жодного збігу | Порожній список, без помилки | `ProductServiceTests.NoMatchesReturnsEmptyList` | модульний |
| 13 | Товари | Невідома одиниця виміру `(UnitOfMeasure)99` | «Оберіть одиницю виміру.», запис не зберігається | `ProductServiceTests.MissingOrUnknownUnitIsRejectedWithoutSaving` | модульний |
| 14 | Товари | Зміна одиниці виміру товару, для якого є залишки або рухи | «Одиницю виміру не можна змінити: для товару вже є залишки або рухи.», оновлення не викликається | `ProductServiceTests.UnitCannotChangeWhenProductHasStockOrMovements` | модульний |
| 15 | Товари | Видалення товару із залишками або рухами | «Товар не можна видалити: для нього є залишки або рухи товару.», запис лишається | `ProductServiceTests.ProductWithStockOrMovementsIsNotDeleted` | модульний |
| 16 | Товари | Два товари з однаковою назвою | Дозволено (на відміну від категорій) | `ProductServiceTests.DuplicateProductNamesAreAllowed` | модульний |
| 17 | Постачальники | Email рівно 100 символів | Приймається | `SupplierTests.EmailAtMaxLengthIsAccepted` | модульний |
| 18 | Постачальники | Email `bad-email`, `name@`, `a@b@c.com`, `hello @example.com` | «Некоректна електронна пошта постачальника.», запис не зберігається | `SupplierServiceTests.InvalidEmailIsRejectedWithoutSaving` | модульний |
| 19 | Постачальники | Телефон і email порожні або з самих пробілів | Зберігаються як `null` | `SupplierServiceTests.BlankOptionalFieldsBecomeNull` | модульний |
| 20 | Постачальники | Видалення постачальника, для якого є рухи | Відмова, запис лишається; постачальника без рухів видаляє | `SupplierServiceTests.DeleteProtectsHistoryAndRemovesUnusedSupplier` | модульний |
| 21 | Склади | Назва `null`, порожня або з самих пробілів | «Назва складу обов'язкова.» | `WarehouseServiceTests.Add_WhenNameIsEmptyOrWhitespace_ThrowsValidationException` | модульний |
| 22 | Користувачі | Логін «NewUser» уже є, створюємо «NewUser» і «newuser» | Точний дубль: «Користувач із таким логіном уже існує.»; інший регістр дозволено | `UserServiceTests.CreateTrimsIdentityHashesPasswordAndPreservesCaseSensitiveUsernameRule` | модульний |
| 23 | Користувачі | Зміна ролі останнього активного Адміністратора на Працівника | «Не можна позбавити систему останнього активного Адміністратора.»; змінити ім'я можна | `UserServiceTests.LastActiveAdminCannotBeDemotedButCanChangeName` | модульний |
| 24 | Користувачі | Адміністратор блокує або видаляє власний обліковий запис | «Не можна заблокувати власний обліковий запис.» / «Не можна видалити власний обліковий запис.» | `UserServiceTests.CannotBlockOrDeleteSelfAndCanBlockUnblockOtherUsers` | модульний |
| 25 | Користувачі | Адміністратора заблокували або понизили в БД, поки його сесія відкрита | «Виконувати цю дію може лише Адміністратор.», жодних змін | `UserServiceTests.StaleAdminSessionCannotReadOrWriteWhenBlockedOrDemotedInDatabase` | модульний |
| 26 | Користувачі | Видалення користувача, який має рухи товарів | «Користувач має зареєстровані рухи товарів. Замість видалення заблокуйте обліковий запис.» | `UserServiceTests.DeleteChecksMovementsAndTranslatesForeignKeyRaceWithoutCommit` | модульний |
| 27 | Вхід | Невідомий логін, неправильний пароль, пошкоджений хеш | Однакове «Невірний логін або пароль»; заблокований із правильним паролем — «Обліковий запис заблоковано. Зверніться до Адміністратора.» | `AuthServiceTests.UnknownWrongAndCorruptCredentialsHaveSameMessageAndBlockedStatusNeedsCorrectPassword` | модульний |
| 28 | Вхід | Пароль « secret » із пробілами | Пароль не обрізається: «secret» не підходить | `AuthServiceTests.HashUsesRandomSaltAndVerifiesExactPassword` | модульний |
| 29 | Накладні | Списання 11 при залишку 10; списання 1 при залишку 0 | «Недостатньо товару на складі», залишок не змінюється | `StockMovementTests.RejectedMovementProvidesOneErrorAndCannotChangeStock` | модульний |
| 30 | Накладні | Надходження без постачальника; списання з постачальником | «Для надходження потрібно обрати постачальника» / «Для списання постачальник не зазначається» | `StockMovementTests.RejectedMovementProvidesOneErrorAndCannotChangeStock` | модульний |
| 31 | Накладні | Надходження, після якого залишок перевищив би `int.MaxValue` | «Кількість перевищує допустиму», залишок не змінюється | `StockMovementTests.RejectedMovementProvidesOneErrorAndCannotChangeStock` | модульний |
| 32 | Накладні | Списання всього залишку: 10 із 10 | Приймається, залишок 0 | `StockMovementTests.WriteOffSupportsPartialAndWholeStock` | модульний |
| 33 | Накладні | Номер рівно 50 символів; 49 символів із пробілами по краях | 50 приймається; з пробілами — ні, бо пробіли теж зберігаються | `StockMovementTests.NumberWithExactlyTheSchemaLimitIsAccepted`, `StockMovementTests.WhitespaceStillCountsTowardTheStoredNumberLength` | модульний |
| 34 | Накладні | Фільтр: дата «з» пізніша за дату «по» | Відмова до запиту в БД | `StockMovementListTests.InvalidRangeRejectedBeforeRepositoryAndSameDayTimesNormalize` | модульний |
| 35 | Накладні | Порожня база, немає збігів за фільтром, помилка БД | «Накладних ще немає.» / «За обраними фільтрами накладних не знайдено.» / «Не вдалося завантажити…» без тексту винятку; повторне завантаження працює | `StockMovementListTests.EmptyDatabaseNoMatchAndFailureAreDifferentStatesAndCanRetry` | модульний |
| 36 | Залишки | Кількість 4, 10, 15 при порозі 10; 0 при порозі 0 | Низький залишок лише 4 із 10; рівно на порозі — не низький | `StockTests.IsBelowThreshold_EvaluatesCorrectly` | модульний |
| 37 | Залишки | Склад без жодного запису | Порожній список, без помилки | `StockServiceTests.GetRows_WarehouseWithoutRecords_ReturnsEmptyList` | модульний |
| 38 | Залишки | Ідентифікатор складу 0 або −3 | «Некоректний ідентифікатор складу.», репозиторії не викликаються | `StockServiceTests.GetRows_InvalidWarehouseId_ThrowsValidationExceptionAndDoesNotCallRepositories` | модульний |
| 39 | Залишки | Два з'єднання одночасно читають той самий залишок для зміни | Друге чекає, доки перше зробить COMMIT | `DatabaseChecks`: «StockRepository.GetForUpdate blocks second connection until COMMIT» | БД |
| 40 | Залишки | Від'ємна кількість або другий рядок для тієї самої пари товар–склад в обхід коду | Відхиляють `CHECK` і `PRIMARY KEY` | `DatabaseChecks`: «stock.quantity < 0 rejected by CHECK constraint», «stock duplicate (product_id, warehouse_id) rejected by PRIMARY KEY» | БД |
| 41 | Звіти | Дата початку пізніша за кінцеву | «Дата початку не може бути пізнішою за кінцеву дату.», без запиту до бази | `StockReportingQueryServiceTests.GetMovementSummary_ПеревернутийПеріод_КидаєValidationExceptionБезВикликівРепозиторію` | модульний |
| 42 | Звіти | Звіт за один день, рух о 23:59 | Рух враховано | `StockReportingQueryServiceTests.GetMovementSummary_ОдинДень_ВключаєРухО2359` | модульний |
| 43 | Звіти | Рухи о 00:00 першого дня й в останню мікросекунду останнього; рухи за секунду до періоду й одразу після | Перші два враховано, другі два — ні | `StockReportingQueryServiceTests.GetMovementSummary_ПочатокТаОстанняМікросекунда_ВключаєОбидваРухи`, `StockReportingQueryServiceTests.GetMovementSummary_РухПозамежамиПеріоду_ВиключаєОбидваРухи` | модульний |
| 44 | Накладні | Два одночасні списання 8 із залишку 10 | Проходить одне, друге отримує «Спробуйте ще раз»; залишок 2, один рух | `DatabaseChecks`: «invoice concurrency: exactly one of two 8-from-10 write-offs commits and one gets a serialization refusal» | БД |
| 45 | Накладні | Номер накладної вже існує | «Накладна з таким номером уже існує», транзакція відкочується | `StockMovementServiceTests.DuplicateNumberReturnsNumberSpecificMessageAndRollsBack` | модульний |
| 46 | Накладні | Помилка під час збереження | Відкіт: ні нового руху, ні зміни залишку | `StockMovementServiceTests.SaveFailureRollsBackStagedFakeMovementAndStock` | модульний |
| 47 | Накладні | Фільтр або пошук змінено, поки завантажуються деталі накладної | Після завантаження деталей список перечитується з новими фільтрами, помилка деталей лишається на екрані | `StockMovementListTests.FilterChangedWhileDetailsLoadReloadsListWithLatestFilter`, `StockMovementListTests.SearchTypedWhileDetailsFailReloadsListAndKeepsDetailError` | модульний |

---

## Приклади рефакторингу

### 1. Один `ValidationException` і одна реєстрація DI (#177)

**Проблема.** Гілка складів принесла власні копії вже наявних класів: `StockFlow.BusinessLogic.ValidationException` поруч зі спільним `StockFlow.BusinessLogic.Products.ValidationException`, другий метод `DependencyInjection.AddStockFlow` поруч із `ServiceCollectionExtensions.AddStockFlow` і інтерфейс `IDbConnectionFactory`, який ніхто не реалізовував. Два однойменні винятки — це два різні типи: `catch (ValidationException)` ловить лише той, чий простір імен підключено. У #177 через це падали 12 тестів постачальників, а склади не реєструвалися в DI.

**До** (видалений файл `src/StockFlow.BusinessLogic/ValidationException.cs`):

```csharp
namespace StockFlow.BusinessLogic;

public class ValidationException : Exception
{
    public ValidationException() { }
    public ValidationException(string message) : base(message) { }
    public ValidationException(string message, Exception innerException)
        : base(message, innerException) { }
}
```

**Після** (`WarehouseService` використовує спільний виняток, склади реєструються там само, де й інші модулі):

```csharp
using StockFlow.BusinessLogic.Products;
...
services.AddSingleton<IWarehouseRepository, WarehouseRepository>();
services.AddSingleton<WarehouseService>();
```

**Чому краще.** Один тип помилки валідації для всіх сервісів: ViewModel ловить його однаково на кожному екрані. Одна точка реєстрації DI замість двох методів з однаковою назвою. Мертвий інтерфейс прибрано.

**Як збережено поведінку.** Коміт `84d5395`. Тести постачальників і складів знову зелені; додано `WarehousesRegistrationTests`, який перевіряє, що склади отримуються з DI. [CI #177 — success](https://github.com/SemYanyshyn/StockFlow/actions/runs/41026339236/job/123965231991).

### 2. Спільна валідація Add і Update у товарах (#174)

**Проблема.** У #150 вся валідація товару жила всередині `ProductService.Add`. Для редагування в #174 її довелося б скопіювати в `Update`, і тоді будь-яка зміна правил вимагала б правок у двох місцях.

**До** (#150, `ProductService.Add`):

```csharp
var trimmedName = name?.Trim() ?? string.Empty;
if (trimmedName.Length == 0)
    throw new ValidationException(NameRequiredMessage);
if (trimmedName.Length > Product.MaxNameLength)
    throw new ValidationException(NameTooLongMessage);
if (categoryId is not > 0)
    throw new ValidationException(CategoryRequiredMessage);
if (unit is null || !Enum.IsDefined(unit.Value))
    throw new ValidationException(UnitRequiredMessage);
var product = new Product { Name = trimmedName, CategoryId = categoryId.Value, Unit = unit.Value };
...
product.Id = _repository.Add(product);
```

**Після** (#174): перевірки винесено в `CreateValidProduct`, і обидва методи його викликають:

```csharp
public Product Add(string? name, int? categoryId, UnitOfMeasure? unit)
{
    ...
    var product = CreateValidProduct(0, name, categoryId, unit);
    product.Id = _repository.Add(product);
    return product;
}

public Product Update(int id, string? name, int? categoryId, UnitOfMeasure? unit)
{
    ...
    var product = CreateValidProduct(id, name, categoryId, unit);
    ...
}
```

**Чому краще.** Правила валідації товару описані в одному місці, тож Add і Update не можуть розійтися. Той самий підхід застосовано до категорій (`CreateValidCategory`, #173).

**Як збережено поведінку.** Тести додавання з #150 (`MissingNameIsRejectedWithoutSaving`, `TooLongNameIsRejectedWithoutSaving`, `MissingCategoryIsRejectedWithoutSaving`, `MissingOrUnknownUnitIsRejectedWithoutSaving`) не змінювалися й лишилися зеленими; новий `EditUsesTheSameValidationAsAdd` перевіряє, що редагування дає ті самі повідомлення. [CI #174 — success](https://github.com/SemYanyshyn/StockFlow/actions/runs/41023112395/job/123954832617).

### 3. Дублікати категорій без `LOWER()` (#120, #192)

**Проблема.** Початковий план пропонував шукати дублікат назви в SQL через `LOWER(name) = LOWER(@name)`. Перевірка показала, що для кирилиці це не працює: у локалі C `LOWER()` змінює лише латиницю. До коду цей варіант не потрапив, тож це радше виправлене проєктне рішення, ніж переписаний код.

Перевірка на PostgreSQL 17:

```sql
SELECT lower('НАПОЇ' COLLATE "C") = 'напої';           -- false, повертає «НАПОЇ»
SELECT lower('НАПОЇ' COLLATE "uk-UA-x-icu") = 'напої'; -- true
```

**До** (запропоновано, у коді не було): порівняння через `LOWER()` у запиті до бази.

**Після.** Сервіс порівнює назви в C# без урахування регістру (#120):

```csharp
if (_repository.GetAll().Any(existing => existing.Id != id && IsSameName(existing.Name, category.Name)))
    throw new ValidationException(DuplicateNameMessage);

private static bool IsSameName(string existing, string candidate) =>
    string.Equals(existing.Trim(), candidate, StringComparison.OrdinalIgnoreCase);
```

Згодом (#192) база отримала другу лінію захисту — унікальний індекс з ICU-правилом порівняння, незалежний від локалі бази (`database/01_schema.sql`, міграція `04_categories_case_insensitive.sql`):

```sql
CREATE UNIQUE INDEX categories_name_case_insensitive_key
    ON categories (name COLLATE stockflow_case_insensitive);
```

Порушення індексу (`23505`) репозиторій перетворює на `DuplicateNameException`, а сервіс — на те саме повідомлення «Категорія з такою назвою вже існує.».

**Чому краще.** Результат не залежить від локалі бази. Сервіс дає зрозуміле повідомлення ще до запиту на запис, а індекс захищає від двох одночасних додавань.

**Як збережено поведінку.** `CategoryServiceTests.DuplicateNameIsRejectedWithoutSaving` (зокрема «Ґудзики» / «ґудзики», «Їжа для тварин» / «їЖА ДЛЯ ТВАРИН»), `DuplicateDetectedByDatabaseIsReportedAsValidationError` і перевірки БД з рядків 5–6 каталогу. [CI #192 — success](https://github.com/SemYanyshyn/StockFlow/actions/runs/43314390640/job/131518466492).

Інші приклади додамо після рефакторингу модулів накладних, залишків і постачальників.
