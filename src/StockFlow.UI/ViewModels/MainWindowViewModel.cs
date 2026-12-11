using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Security;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using StockFlow.BusinessLogic;
using StockFlow.BusinessLogic.Users;
using StockFlow.UI;
using StockFlow.UI.Services;

namespace StockFlow.UI.ViewModels
{
    public class MainWindowViewModel : ViewModelBase
    {
        public INavigationService Navigation { get; }
        private readonly ICurrentUserContext _currentUser;
        private readonly FileLoggingDirectory _logDirectory;
        private readonly ILogger<MainWindowViewModel> _logger;
        public bool IsAdmin => _currentUser.IsAdmin;

        public IRelayCommand NavigateProductsCommand { get; }
        public IRelayCommand NavigateCategoriesCommand { get; }
        public IRelayCommand NavigateSuppliersCommand { get; }
        public IRelayCommand NavigateMovementsCommand { get; }
        public IRelayCommand NavigateStockCommand { get; }
        public IRelayCommand NavigateWarehousesCommand { get; }
        public IRelayCommand NavigateReportsCommand { get; }
        public IRelayCommand NavigateUsersCommand { get; }
        public IRelayCommand OpenLogDirectoryCommand { get; }

        public MainWindowViewModel(
            INavigationService navigation,
            ICurrentUserContext currentUser,
            FileLoggingDirectory logDirectory,
            ILogger<MainWindowViewModel> logger)
        {
            Navigation = navigation;
            _currentUser = currentUser;
            _logDirectory = logDirectory;
            _logger = logger;

            OpenLogDirectoryCommand = new RelayCommand(OpenLogDirectory, () => IsAdmin);
            if (currentUser is AuthenticatedUserContext context)
                context.UserChanged += () =>
                {
                    OnPropertyChanged(nameof(IsAdmin));
                    OpenLogDirectoryCommand.NotifyCanExecuteChanged();
                };

            NavigateProductsCommand = new RelayCommand(() => Navigation.NavigateTo<ProductsViewModel>());
            NavigateCategoriesCommand = new RelayCommand(() => Navigation.NavigateTo<CategoriesViewModel>());
            NavigateSuppliersCommand = new RelayCommand(() => Navigation.NavigateTo<SuppliersViewModel>());
            NavigateMovementsCommand = new RelayCommand(() => Navigation.NavigateTo<StockMovementsViewModel>());
            NavigateStockCommand = new RelayCommand(() => Navigation.NavigateTo<StockBalancesViewModel>());
            NavigateWarehousesCommand = new RelayCommand(() => Navigation.NavigateTo<WarehousesViewModel>());
            NavigateReportsCommand = new RelayCommand(() => Navigation.NavigateTo<ReportsViewModel>());
            NavigateUsersCommand = new RelayCommand(() => { if (IsAdmin) Navigation.NavigateTo<UsersViewModel>(); });

            Navigation.NavigateTo<WarehousesViewModel>();
        }

        private void OpenLogDirectory()
        {
            if (!IsAdmin)
                return;

            try
            {
                Directory.CreateDirectory(_logDirectory.Path);
                Process.Start(new ProcessStartInfo(_logDirectory.Path) { UseShellExecute = true });
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or Win32Exception or
                                           InvalidOperationException or ArgumentException or NotSupportedException or SecurityException)
            {
                ErrorDiagnostics.LogFailure(_logger, LogLevel.Error, "відкриття папки журналів", error);
                MessageBox.Show(
                    "Не вдалося відкрити папку журналів. Перевірте доступ до каталогу і спробуйте ще раз.",
                    "StockFlow",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }
    }
}
