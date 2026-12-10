using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using CommunityToolkit.Mvvm.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using StockFlow.BusinessLogic;
using BusinessValidationException = StockFlow.BusinessLogic.Products.ValidationException;

namespace StockFlow.UI.ViewModels
{
    public abstract class ViewModelBase : ObservableObject
    {
        private bool _isBusy;
        private string? _errorMessage;

        protected ViewModelBase() : this(NullLogger.Instance)
        {
        }

        protected ViewModelBase(ILogger logger)
        {
            Logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        protected ILogger Logger { get; }

        public bool IsBusy
        {
            get => _isBusy;
            protected set
            {
                if (SetProperty(ref _isBusy, value))
                {
                    OnIsBusyChanged(value);
                }
            }
        }

        public string? ErrorMessage
        {
            get => _errorMessage;
            protected set => SetProperty(ref _errorMessage, value);
        }

        protected virtual void OnIsBusyChanged(bool isBusy)
        {
        }

        protected async Task RunSafeAsync(
            Func<Task> action,
            string userMessage,
            [CallerMemberName] string operation = "")
        {
            ArgumentNullException.ThrowIfNull(action);
            ArgumentException.ThrowIfNullOrWhiteSpace(userMessage);

            try
            {
                IsBusy = true;
                ErrorMessage = null;
                await action();
            }
            catch (ValidationException error)
            {
                ErrorMessage = error.Message;
            }
            catch (BusinessValidationException error)
            {
                ErrorMessage = error.Message;
            }
            catch (Exception error)
            {
                ErrorDiagnostics.LogFailure(Logger, LogLevel.Error, operation, error);
                ErrorMessage = GetUserFacingErrorMessage(error, userMessage);
            }
            finally
            {
                IsBusy = false;
            }
        }

        internal const string DatabaseUnavailableMessage =
            "База даних недоступна. Перевірте підключення та повторіть спробу.";

        internal static string GetUserFacingErrorMessage(Exception error, string fallback)
        {
            ArgumentNullException.ThrowIfNull(error);

            return IsDatabaseUnavailable(error) ? DatabaseUnavailableMessage : fallback;
        }

        private static bool IsDatabaseUnavailable(Exception error)
        {
            if (error is PostgresException)
                return false;

            if (error is NpgsqlException or TimeoutException or SocketException or IOException or TaskCanceledException)
                return true;

            if (error is AggregateException aggregate)
                return aggregate.InnerExceptions.Any(IsDatabaseUnavailable);

            return error.InnerException is not null && IsDatabaseUnavailable(error.InnerException);
        }

        protected async Task<bool> ExecuteSafelyAsync(
            Func<Task> operation,
            Action<Exception> handleError,
            Action? onStarting = null,
            Action? onFinally = null)
        {
            ArgumentNullException.ThrowIfNull(operation);
            ArgumentNullException.ThrowIfNull(handleError);

            onStarting?.Invoke();
            try
            {
                await operation();
                return true;
            }
            catch (Exception error)
            {
                handleError(error);
                return false;
            }
            finally
            {
                onFinally?.Invoke();
            }
        }

    }
}
