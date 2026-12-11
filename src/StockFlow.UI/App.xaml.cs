using System;
using System.Threading.Tasks;
using System.Windows;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using StockFlow.BusinessLogic;
using StockFlow.UI.Services;
using StockFlow.UI.ViewModels;
using StockFlow.UI.Views;

namespace StockFlow.UI;

public partial class App : Application
{
    private IConfigurationRoot? _configuration;
    private ILoggerFactory? _loggerFactory;
    private ILogger _logger = NullLogger.Instance;

    public static IServiceProvider ServiceProvider { get; private set; } = null!;
    public App()
    {
        DispatcherUnhandledException += (sender, args) =>
        {
            _logger.LogError(args.Exception, "Неочікувана помилка в інтерфейсі");
            MessageBox.Show(
                "Сталася неочікувана помилка. Спробуйте повторити дію. Подробиці записано в журнал. Зверніться до адміністратора.",
                "Помилка",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            args.Handled = true;
        };
        AppDomain.CurrentDomain.UnhandledException += (sender, args) =>
        {
            _logger.LogError(args.ExceptionObject as Exception,
                "Неочікувана помилка поза інтерфейсом (завершення процесу: {IsTerminating})", args.IsTerminating);
            if (args.IsTerminating)
            {
                _loggerFactory?.Dispose();
            }
        };
        TaskScheduler.UnobservedTaskException += (sender, args) =>
        {
            _logger.LogError(args.Exception, "Неспостережена помилка фонової задачі");
            args.SetObserved();
        };
    }

    private void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<INavigationService, NavigationService>();
        services.AddSingleton<IConfirmationService, ConfirmationService>();
        services.AddSingleton<IReportFileDialog, ReportFileDialog>();

        services.AddTransient<LoginViewModel>();
        services.AddTransient<LoginView>();

        services.AddSingleton<MainWindowViewModel>();
        services.AddSingleton<MainWindow>();

        services.AddTransient<ProductsViewModel>();
        services.AddTransient<CategoriesViewModel>();
        services.AddTransient<SuppliersViewModel>();
        services.AddTransient<WarehousesViewModel>();
        services.AddTransient<StockBalancesViewModel>();
        services.AddTransient<ReportsViewModel>();
        services.AddTransient<StockMovementsViewModel>();
        services.AddTransient<UsersViewModel>();
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        try
        {
            _configuration = StockFlowConfiguration.Load();
        }
        catch (InvalidOperationException error)
        {
            StartLogging(null, out _);
            FailStartup(error);
            return;
        }

        var loggerFactory = StartLogging(_configuration, out var logDirectory);
        try
        {
            var services = new ServiceCollection();
            services.AddSingleton(loggerFactory);
            services.AddSingleton(new FileLoggingDirectory(logDirectory));
            services.AddStockFlow(_configuration);
            ConfigureServices(services);
            ServiceProvider = services.BuildServiceProvider();

            ShutdownMode = ShutdownMode.OnExplicitShutdown;

            var login = ServiceProvider.GetRequiredService<LoginView>();
            if (login.ShowDialog() != true)
            {
                Shutdown();
                return;
            }
            // Construct the shell and all role-sensitive view models only after authentication.
            var mainWindow = ServiceProvider.GetRequiredService<MainWindow>();
            MainWindow = mainWindow;
            ShutdownMode = ShutdownMode.OnMainWindowClose;
            mainWindow.DataContext = ServiceProvider.GetRequiredService<MainWindowViewModel>();
            mainWindow.Show();
        }
        catch (InvalidOperationException error)
        {
            FailStartup(error);
        }
    }

    private ILoggerFactory StartLogging(IConfiguration? configuration, out string directory)
    {
        var loggerFactory = FileLogging.Create(StockFlowLogging.ResolveDirectory(configuration), out directory);
        _loggerFactory = loggerFactory;
        _logger = loggerFactory.CreateLogger<App>();
        _logger.LogInformation("StockFlow {Version} запущено. Каталог журналів: {LogDirectory}",
            typeof(App).Assembly.GetName().Version, directory);
        return loggerFactory;
    }

    private void FailStartup(InvalidOperationException error)
    {
        _logger.LogError(error, "Помилка конфігурації під час запуску");
        MessageBox.Show(error.Message, "StockFlow", MessageBoxButton.OK, MessageBoxImage.Error);
        Shutdown(1);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _logger.LogInformation("StockFlow завершено з кодом {ExitCode}", e.ApplicationExitCode);
        (ServiceProvider as IDisposable)?.Dispose();
        (_configuration as IDisposable)?.Dispose();
        _logger = NullLogger.Instance;
        _loggerFactory?.Dispose();
        base.OnExit(e);
    }
}
