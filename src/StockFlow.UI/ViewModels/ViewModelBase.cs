using System.IO;
using System.Linq;
using System.Net.Sockets;
using CommunityToolkit.Mvvm.ComponentModel;
using Npgsql;

namespace StockFlow.UI.ViewModels
{
    public abstract class ViewModelBase : ObservableObject
    {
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
