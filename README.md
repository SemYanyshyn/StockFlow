# Система складського обліку товарів для інтернет-магазину

[![CI](https://github.com/SemYanyshyn/StockFlow/actions/workflows/ci.yml/badge.svg)](https://github.com/SemYanyshyn/StockFlow/actions/workflows/ci.yml)

Настільний застосунок для ведення товарів інтернет-магазину, контролю надходжень і відвантажень, перегляду актуальних залишків та історії руху товарів на складі.

## Про проєкт

Під час ручного ведення складського обліку дані про товари, постачання та залишки часто зберігаються в різних таблицях або оновлюються із запізненням. Через це працівники можуть бачити неактуальну кількість товару, помилятися під час відвантаження замовлень або надто пізно дізнаватися про необхідність поповнення запасів.

Проєкт об’єднує основні складські операції в одній системі та зберігає історію змін, щоб працівники інтернет-магазину могли швидко отримувати достовірну інформацію про стан складу.

## Мета

Створити зрозумілу та надійну систему, яка допомагає:

- вести єдиний каталог товарів і категорій;
- контролювати актуальні складські залишки;
- зберігати контактну інформацію постачальників;
- реєструвати надходження та вибуття товарів;
- швидко знаходити, фільтрувати й аналізувати інформацію про товари та їх рух.

## Цільові користувачі

- **Працівник складу** — реєструє надходження й відвантаження та перевіряє наявність товарів.
- **Менеджер інтернет-магазину** — переглядає залишки, шукає товари та аналізує рух товарів.
- **Адміністратор або керівник** — підтримує довідники, контролює правильність даних і переглядає звітну інформацію.

## Основні можливості

**Керування товарами та категоріями** — додавання, редагування, видалення та перегляд.

**Облік складських залишків** — контроль актуальної кількості товарів.

**Облік постачальників** — контактна інформація.

**Робота з накладними та списаннями** — реєстрація надходження і вибуття товарів.

**Пошук, фільтрація та звіти** — швидкий доступ до інформації про товари й рух товарів.

**Облік кількості, а не вартості** — система відповідає на питання «скільки товару є і на якому складі», а не «скільки він коштує». Цього достатньо, щоб вчасно поповнювати запаси й не продавати товар, якого немає в наявності. Тому ціни товарів не зберігаються: закупівельна ціна змінюється від поставки до поставки, а продажі ведуться поза системою. Без цін каталог простіше підтримувати, а дані про залишки й рух товару не залежать від цінових даних, що швидко застарівають. Докладніше — в [обґрунтуванні рішення](documentation/architecture.md#товар-без-ціни).

## Функціональні модулі

| Модуль | Відповідальність |
| --- | --- |
| Товари та категорії | Додавання, редагування, видалення та перегляд каталогу |
| Складські залишки | Контроль актуальної кількості товарів |
| Постачальники | Зберігання і перегляд контактної інформації |
| Накладні та списання | Реєстрація надходження і вибуття товарів |
| Пошук, фільтрація та звіти | Доступ до інформації про товари та історію їх руху |

Робота розподіляється за вертикальними модулями. Власник модуля бере участь у всьому його циклі: від моделі даних і бізнес-правил до користувацького інтерфейсу та тестів.

## Основні сценарії використання

1. Працівник додає нову категорію та реєструє товар у каталозі.
2. Працівник додає або оновлює контактну інформацію постачальника.
3. Працівник реєструє надходження товару за накладною, після чого складський залишок збільшується.
4. Працівник реєструє списання або інше вибуття товару, після чого складський залишок зменшується.
5. Менеджер знаходить потрібний товар, застосовує фільтри та перевіряє його актуальну кількість.
6. Керівник формує звіт і переглядає інформацію про рух товарів.

## Технології

- **.NET 8**, C#
- **WPF** і XAML, патерн **MVVM** (CommunityToolkit.Mvvm)
- **PostgreSQL** 15+ через **ADO.NET** (Npgsql), лише параметризовані запити
- **xUnit** для юніт-тестів, **GitHub Actions** для CI

Детальні вимоги — у [requirements.md](documentation/requirements.md).

## Архітектура

Шарова архітектура: **UI → BusinessLogic → DataAccess → PostgreSQL**, а спільні сутності лежать в окремому проєкті **Domain**.

- **UI** (`StockFlow.UI`) — вікна WPF і ViewModels; не має доступу до DataAccess.
- **BusinessLogic** — сервіси, правила, перевірка ролі, реєстрація залежностей (`AddStockFlow`).
- **DataAccess** — репозиторії з SQL і `DbConnectionFactory`.
- **Domain** — сутності з методами перевірки (`Validate`, `MatchesSearch`).

Структура рішення, залежності між проєктами й обґрунтування рішень — у [architecture.md](documentation/architecture.md).

## Вимоги до середовища

- Windows 10/11 (WPF працює лише на Windows)
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) 8.0.4xx або новіший 8.0 (версію фіксує `global.json`)
- PostgreSQL 15 або новіший
- Git

## Організація командної роботи

- суттєві зміни виконуються в окремих гілках виду `feature/<module>-<short-description>`;
- кожна функціональна можливість або технічне завдання оформлюється окремим issue;
- рекомендовані стани дошки: `Backlog` → `To Do` → `In Progress` → `In Review` → `Done`;
- зміни додаються до основної гілки через pull request;
- кожен pull request перевіряє щонайменше 2 учасники;
- об’єднання дозволяється після успішної перевірки CI `build-and-test` і схвалення;
- внесок кожного учасника підтверджується завданнями, комітами, pull request і переглядами коду.

## Команда

| Учасник | Модуль | GitHub |
| --- | --- | --- |
| Таня | Товари й категорії | [fhyhtyh](https://github.com/fhyhtyh) |
| Мар'ян | Постачальники, база даних, користувачі | [DemusMaryan](https://github.com/DemusMaryan) |
| Семен | Накладні (рух товару), каркас рішення | [SemYanyshyn](https://github.com/SemYanyshyn) |
| Саша | Залишки, склади, звіти, оболонка UI | [loktiska](https://github.com/loktiska) |

## Документація

Усі документи лежать у [documentation/](documentation/):

- [requirements.md](documentation/requirements.md) — функціональні й нефункціональні вимоги, стиль інтерфейсу;
- [user-stories.md](documentation/user-stories.md) — історії користувачів із критеріями приймання;
- [user-stories-status.md](documentation/user-stories-status.md) — що з історій реалізовано і чим це перевірено;
- [scenarios.md](documentation/scenarios.md) — сценарії використання;
- [architecture.md](documentation/architecture.md) — архітектура, структура рішення, модель даних, обґрунтування рішень;
- [testing-strategy.md](documentation/testing-strategy.md) — рівні тестування, угоди, крайові ситуації, приклади рефакторингу;
- [stage5-integration.md](documentation/stage5-integration.md) — контракти між модулями й технічні нотатки каркаса;
- [us21-verification.md](documentation/us21-verification.md) — список накладних, фактичні перевірки та передача на Windows;
- [diagrams/](documentation/diagrams/) — UML, ER-діаграма, wireframes.

## Налаштування бази даних

Потрібен PostgreSQL 15 або новіший зі встановленою підтримкою ICU. Скрипти лежать у `database/`:

- `01_schema.sql` — таблиці за ER-діаграмою, ключі, `ON DELETE RESTRICT` і `CHECK`;
- `02_seed.sql` — тестові дані: користувачі `admin` і `employee`, категорії, товари, склади, постачальники й залишки (кілька позицій нижче мінімальної норми);
- `03_update_demo_passwords.sql` — необов’язкове оновлення початкових демонстраційних placeholder-паролів у наявній БД;
- `04_categories_case_insensitive.sql` — захист категорій від дублікатів без урахування регістру для наявної БД.

`01_schema.sql` і `02_seed.sql` розраховані на порожню базу. Команди виконуються з кореня репозиторію в PowerShell. Якщо `psql` немає в `PATH`, використовуйте повний шлях, наприклад `& "C:\Program Files\PostgreSQL\17\bin\psql.exe"`.

1. Створіть користувача й базу від імені `postgres`. Команда `\password` запросить локальний пароль інтерактивно.

   ```powershell
   psql -U postgres -c "CREATE ROLE stockflow_app LOGIN;"
   psql -U postgres -c '\password stockflow_app'
   psql -U postgres -c "CREATE DATABASE stockflow OWNER stockflow_app ENCODING 'UTF8' TEMPLATE template0;"
   ```

2. Створіть таблиці й заповніть тестові дані:

   ```powershell
   psql -h localhost -U stockflow_app -d stockflow -v ON_ERROR_STOP=1 -f database/01_schema.sql
   psql -h localhost -U stockflow_app -d stockflow -v ON_ERROR_STOP=1 -f database/02_seed.sql
   ```

3. Скопіюйте `src/StockFlow.UI/appsettings.example.json` у `src/StockFlow.UI/appsettings.json` і замініть `<set-locally>` своїм паролем. Файл `appsettings.json` ігнорується Git. Замість нього можна задати змінну середовища `STOCKFLOW_ConnectionStrings__StockFlow`.

Для перевірки схеми, seed, демовходу й міграцій використовуйте `scripts/Verify-Isolated.ps1`. Скрипт готує окрему БД для актуальної схеми та окрему БД зі старими тестовими даними для `03` і `04`. [Перевірки PostgreSQL і WPF](#перевірки-postgresql-і-wpf)

### Справжній вхід і демонстраційні користувачі

Головне вікно відкривається лише після успішного входу. Закриття вікна входу завершує застосунок. Роль береться з облікового запису в БД; `StockFlow:CurrentRole` більше не використовується.

| Логін | Демонстраційний пароль | Роль |
|---|---|---|
| `admin` | `AdminDemo!2026` | Адміністратор |
| `employee` | `EmployeeDemo!2026` | Працівник |

Це публічні демонстраційні облікові записи для локальної тестової БД. Для робочого середовища створіть власні облікові записи з іншими паролями.
Паролі зберігаються як `pbkdf2-sha256$v1$iterations$saltBase64$hashBase64`: PBKDF2-SHA256, 600000 ітерацій, випадкова сіль 16 байт, хеш 32 байти, порівняння FixedTimeEquals.

**Наявна БД:** перед оновленням зробіть резервну копію. Не запускайте `01_schema.sql` чи `02_seed.sql` повторно. Для початкових демонстраційних записів виконайте:

```powershell
psql -h localhost -U stockflow_app -d stockflow -v ON_ERROR_STOP=1 -f database/03_update_demo_passwords.sql
```

Скрипт замінює тільки `placeholder-not-a-hash` для точних логінів `admin` і `employee`; існуючі справжні хеші, ролі, статуси, ідентифікатори та рухи зберігаються. Якщо записів немає, скрипт їх не створює. Повторний запуск безпечний.

### Категорії: оновлення наявної БД

Після резервного копіювання виконайте:

```powershell
psql -h localhost -U stockflow_app -d stockflow -v ON_ERROR_STOP=1 -f database/04_categories_case_insensitive.sql
```

У чистій БД цей індекс уже створює `01_schema.sql`. Міграція повторно виконується без зміни даних. ICU-колація `und-u-ks-level2` і унікальний індекс порівнюють Unicode без регістру, з урахуванням діакритики: «Напої»/«напої» — дублікат, «ї»/«і» — різні символи. Перевірено на PostgreSQL 16 навіть з locale `C`. ICU також порівнює канонічно еквівалентні Unicode-послідовності; це дещо ширше за `OrdinalIgnoreCase` сервісу, а повідомлення про DB-дублікат лишається тим самим.

За конфліктів скрипт завершується помилкою з ID та назвами у `DETAIL`, а транзакція відкочується. Нічого не видаляється й не об’єднується. Перегляньте перелічені записи, явно перейменуйте одну з конфліктних категорій через UI або параметризовану адміністративну операцію, зберігши ID, і повторіть міграцію. Якщо PostgreSQL зібраний без ICU, спочатку встановіть збірку з підтримкою ICU; автоматичного переходу на залежний від locale `lower(name)` немає.

### Керування користувачами

Розділ доступний лише Адміну; роль перевіряється також у сервісі для списку, пошуку й усіх змін. Логін після створення незмінний. Збережено чинне правило `UNIQUE(username)`: регістр логіна має значення (`Demo` і `demo` — різні облікові записи), тоді як пошук за логіном/ПІБ ігнорує регістр. Логін і ПІБ обрізаються через Trim (максимум 50 і 100 символів). Новий пароль має від 8 до 1024 символів і зберігає пробіли. Наявні паролі продовжують працювати.

Після п’яти невдалих спроб за п’ять хвилин подальший вхід для цього логіна призупиняється на п’ять хвилин. Успішний вхід скидає лічильник. Лічильники зберігаються в пам’яті поточного екземпляра застосунку.

Не можна заблокувати/видалити себе або позбавити систему останнього активного Адміна. Користувача з рухами можна заблокувати, але не видалити. Для кожного запису UserService відкриває `READ COMMITTED` транзакцію, до перевірок бере `SHARE ROW EXCLUSIVE` на `users`, повторно перевіряє поточну роль/статус виконавця, читає ціль і кількість активних Адмінів, виконує зміну та commit. Усі записи через репозиторій використовують той самий протокол; перевірка й запис не розділені між транзакціями. Це коротке блокування серіалізує записи користувачів, залишаючи звичайний SELECT/вхід доступним. Після зміни власної ролі оновлюються контекст, меню й CanManage.

### Типові помилки

- **`password authentication failed for user "stockflow_app"`** — пароль у `appsettings.json` не збігається з паролем із кроку 1.
- **`Connection refused`** — PostgreSQL не запущений або слухає інший порт; перевірте службу `postgresql-x64-<версія>` і `Port` у рядку підключення (типово 5432).
- **`database "stockflow" does not exist`** — база не створена: виконайте крок 1.
- **`relation "categories" does not exist`** — не виконано `01_schema.sql` (крок 2).
- **`relation "categories" already exists`** під час кроку 2 — це наявна БД. Не запускайте початкову схему/seed повторно; застосуйте скрипти оновлення нижче.
- **«Не задано ConnectionStrings:StockFlow»** — немає `appsettings.json` біля застосунку: виконайте крок 3 і перезберіть проєкт.

## Збирання, тести й запуск

Спершу налаштуйте базу й `appsettings.json` (розділ вище), потім з кореня репозиторію в PowerShell:

```powershell
dotnet restore StockFlow.sln
dotnet build StockFlow.sln -c Release --no-restore
dotnet test tests/StockFlow.Tests/StockFlow.Tests.csproj -c Release --no-build
dotnet run --project src/StockFlow.UI/StockFlow.UI.csproj -c Release --no-build
```

- `appsettings.json` копіюється біля застосунку під час збирання. Якщо створили або змінили його після `build`, зберіть проєкт ще раз.
- Юніт-тести можна запускати без PostgreSQL. Решту наборів описано в розділі [«Тестування»](#тестування), перевірки PR — у розділі [«CI»](#ci).
- Якщо PostgreSQL недоступний, вікно входу показує повідомлення про підключення й дозволяє повторити спробу.

## Журнали

Застосунок пише журнал у файл через [Serilog](https://serilog.net/). `StockFlow.BusinessLogic` і `StockFlow.DataAccess` знають лише абстракцію `ILogger<T>` і не залежать від того, куди пишеться журнал; файловий запис налаштовується тільки в `StockFlow.UI`.

- **Де лежать файли:** `%LOCALAPPDATA%\StockFlow\logs\stockflow-YYYYMMDD.log`. Новий файл щодня, зберігаються 14 останніх. Каталог можна змінити через `Logging:Directory` в `appsettings.json` або змінну `STOCKFLOW_Logging__Directory` (змінна має пріоритет). Якщо вказаний каталог створити не вдалося, використовується типовий.
- **Формат рядка:** час, рівень, категорія (ім'я класу), повідомлення, виняток зі стеком.
- **Що пишеться завжди:** запуск (версія, каталог журналів) і завершення застосунку; помилка конфігурації під час запуску; кожен неочікуваний виняток, що дійшов до глобальних обробників (`DispatcherUnhandledException`, `AppDomain.UnhandledException`, `TaskScheduler.UnobservedTaskException`). Користувач бачить те саме повідомлення, що й раніше: журнал — додатковий канал для розробника.

| Рівень | Коли | Приклад |
|---|---|---|
| `Information` | успішні значущі дії | вхід користувача; створено накладну; адмін заблокував користувача |
| `Warning` | очікувані відмови й підозрілі ситуації | невдалий вхід; відмова за роллю; конфлікт одночасного запису; дубль назви |
| `Error` | неочікувані винятки | `catch (Exception)`, глобальний обробник, помилка підключення до БД |

**Ніколи не пишуться:** паролі (навіть невірні), хеші паролів, рядок підключення, вміст `appsettings.json`, повний текст SQL зі значеннями.

### Як додати журнал у свій сервіс

Сервіс отримує `ILogger<T>` через конструктор — реєстрація вже є в `AddStockFlow`. Журналюйте там, де виняток обробляється (ловиться й не кидається далі), і пишіть структуровані повідомлення з параметрами, а не склеєні рядки:

```csharp
public sealed class CategoryService(ICategoryRepository repository, ILogger<CategoryService> logger)
{
    public void Delete(int id)
    {
        repository.Delete(id);
        logger.LogInformation("Категорію {CategoryId} видалено", id);
    }
}
```

У юніт-тестах передавайте `NullLogger<T>.Instance`, а там, де перевіряєте сам запис, — `FakeLogger<T>` з `tests/StockFlow.Tests/FakeLogger.cs`: він зберігає рівень, відформатований текст і виняток кожного запису (`logger.Entries`, `logger.At(LogLevel.Warning)`).

## Поточний стан

Етап 6 — ітеративна реалізація функціональності.

**Реалізовано в поточній робочій гілці (база — `main` на `ddaed43`):**

- каркас рішення з п'яти проєктів, `DbConnectionFactory`, конфігурація й DI;
- скрипти бази даних і тестові дані;
- CI: форматування, збірка без попереджень, юніт-тести з покриттям, перевірки PostgreSQL і WPF для кожного pull request;
- головне вікно з меню (пункт «Користувачі» лише для Адміністратора) і стилі інтерфейсу;
- **Товари**: список, пошук, фільтр, додавання, редагування та видалення з перевіркою ролі й пов’язаних даних;
- **Категорії**: список, додавання, редагування й видалення (Адмін); валідація, захист зв’язків і DB-унікальність без регістру;
- **Постачальники**: список і пошук; додавання, редагування й видалення лише Адміністратором, зі збереженням історії рухів;
- **Користувачі**: список, пошук/фільтр, створення, редагування, блокування/розблокування, видалення й конкурентний захист останнього Адміна;
- **Склади**: список і додавання;
- справжній вхід із PBKDF2, перевіркою блокування та контекстом авторизованого користувача.

**Ще не завершено в командних модулях:** рух товару з транзакцією, екрани накладних і звітів, повний облік залишків, розширені операції зі складами. Ці модулі не змінювалися цим завданням.

## Тестування

Підходи, угоди й каталог крайових ситуацій описано в [стратегії тестування](documentation/testing-strategy.md).

| Набір | Що перевіряє | Що потрібно | У CI |
| --- | --- | --- | --- |
| `tests/StockFlow.Tests` | домен, сервіси з фейковими репозиторіями, реєстрацію DI, конфігурацію | лише .NET 8 SDK | `build-and-test` |
| `tests/StockFlow.DatabaseChecks` | репозиторії на справжній PostgreSQL, обмеження схеми, ICU-унікальність, конкурентні зміни | PostgreSQL з ICU | `database-checks`, `windows-checks` |
| `tests/StockFlow.WindowsChecks` | ViewModels і XAML реальних екранів: права ролей, фільтри, повідомлення, помилки підключення | Windows, PostgreSQL з ICU | `windows-checks` |
| `tests/StockFlow.MovementChecks` | запити списку накладних на справжній PostgreSQL | bash, Python 3, PostgreSQL | ні, запуск вручну |

`StockFlow.Tests` входить у `StockFlow.sln`. Три інші проєкти запускаються окремо, кожен у власній тимчасовій БД з префіксом `stockflow_isolated_`. Рядок підключення робочої БД вони не використовують.

### Юніт-тести

```powershell
dotnet test tests/StockFlow.Tests/StockFlow.Tests.csproj -c Release
dotnet test tests/StockFlow.Tests/StockFlow.Tests.csproj -c Release --filter 'FullyQualifiedName~CategoryServiceTests'
```

### Перевірки PostgreSQL і WPF

На Windows із локальними бінарними файлами PostgreSQL виконайте:

```powershell
.\scripts\Verify-Isolated.ps1 -PostgreSqlBin 'C:\Program Files\PostgreSQL\17\bin'
```

Скрипт створює окремий тимчасовий кластер на вільному loopback-порту і три БД з префіксом `stockflow_isolated_`, виконує перевірки репозиторіїв, конкурентних змін, WPF ViewModels/XAML та безпечності міграцій і зупиняє кластер у finally. Каталог зупиненого кластера зберігається у `%TEMP%` для огляду; шлях друкується наприкінці. Рендери й журнали — у `TestResults/` (Git ігнорує їх). `-SkipWindowsChecks` пропускає WPF-проєкт.

Фактичні результати, обмеження ручної перевірки й порядок локальних гілок — у [звіті MA-8–MA-10](documentation/ma8-ma10-report.md). Тексти PR — у [documentation/pull-requests/](documentation/pull-requests/).

### Перевірки накладних

На macOS або Linux:

```bash
STOCKFLOW_PG_BIN="$(pg_config --bindir)" ./scripts/Verify-Movements-Isolated.sh
```

Скрипт створює тимчасовий кластер, завантажує схему й seed, запускає `StockFlow.MovementChecks` і видаляє кластер. Без `STOCKFLOW_PG_BIN` він шукає PostgreSQL у Postgres.app. Подробиці — у [us21-verification.md](documentation/us21-verification.md).

## CI

[![CI](https://github.com/SemYanyshyn/StockFlow/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/SemYanyshyn/StockFlow/actions/workflows/ci.yml?query=branch%3Amain)

Workflow `CI` запускається для PR у `main` і push у `main` і містить три jobs:

- `build-and-test` на `windows-latest`: restore, перевірка форматування, Release-збірка з `-warnaserror`, те саме для `DatabaseChecks`, `WindowsChecks` і `MovementChecks` (вони не входять у `StockFlow.sln`), xUnit зі збором покриття. Обов’язковий для злиття в `main`.
- `database-checks` на Ubuntu: PostgreSQL 16 з ICU як сервіс, схема й seed у `stockflow_isolated_ci`, потім `StockFlow.DatabaseChecks`, а `StockFlow.MovementChecks` — в окремій новій базі `stockflow_isolated_movements`.
- `windows-checks` на `windows-latest`: `Verify-Isolated.ps1` з PostgreSQL з `PGBIN` запускає перевірки БД, WPF і міграцій.

Ті самі кроки `build-and-test` у PowerShell з кореня репозиторію:

```powershell
dotnet restore StockFlow.sln
dotnet format StockFlow.sln --verify-no-changes --no-restore
dotnet build StockFlow.sln -c Release --no-restore -warnaserror
foreach ($name in 'DatabaseChecks', 'WindowsChecks', 'MovementChecks') {
    dotnet format "tests/StockFlow.$name/StockFlow.$name.csproj" --verify-no-changes
    dotnet build "tests/StockFlow.$name/StockFlow.$name.csproj" -c Release -warnaserror
}
dotnet test tests/StockFlow.Tests/StockFlow.Tests.csproj -c Release --no-build --no-restore --logger trx --collect 'XPlat Code Coverage' --results-directory TestResults/ci
```

Версію SDK CI бере з `global.json`.

Після успішного `build-and-test` відкрийте **Summary**, щоб переглянути покриття. У **Artifacts** завантажте `coverage-html`, розпакуйте архів і відкрийте `index.html`. Артефакт зберігається 14 днів. Покриття публікується як метрика без порога.

Для локального HTML-звіту використайте той самий ReportGenerator. Запускайте збір покриття з порожнім каталогом результатів, щоб звіт охоплював один прогін.

```powershell
dotnet tool install dotnet-reportgenerator-globaltool --version 5.4.12 --tool-path TestResults/tools
& ./TestResults/tools/reportgenerator.exe '-reports:TestResults/ci/*/coverage.cobertura.xml' '-targetdir:TestResults/coverage' '-reporttypes:Html;MarkdownSummaryGithub'
```

Відкрийте `TestResults/coverage/index.html`. Markdown-резюме лежить поруч у `SummaryGithub.md`.

Якщо CI падає, відкрийте перший червоний крок і відтворіть його команду локально. Для форматування застосуйте `dotnet format StockFlow.sln` (або `dotnet format` для проєкту з `tests/StockFlow.*Checks`) і перегляньте diff. Для збірки виправте причину за кодом діагностики. Для xUnit відтворіть тест із `--filter 'FullyQualifiedName~НазваТесту'`, виправте причину й повторіть повний прогін. Результати xUnit у форматі `.trx` лежать в артефакті `test-results`, навіть якщо тести впали. Якщо впав `windows-checks`, завантажте артефакт `isolated-check-logs`: там логи міграцій і `server.log` тимчасового кластера. Для `database-checks` лог PostgreSQL виводить крок **Show PostgreSQL logs**. Надішліть виправлення в той самий PR і дочекайтеся зеленого запуску.

WPF-прогін у `windows-checks` працює з STA Dispatcher і зберігає PNG-рендери в `TestResults/windows-checks`. Jobs `database-checks` і `windows-checks` стануть обов’язковими після п’яти успішних запусків поспіль. [Стратегія тестування](documentation/testing-strategy.md#8-ci)
