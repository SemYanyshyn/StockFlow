using CommunityToolkit.Mvvm.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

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

        protected async Task RunSafeAsync(Func<Task> action, string userMessage)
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
            catch (Exception error)
            {
                Logger.LogError(
                    "Unexpected ViewModel operation failure ({ExceptionType})",
                    error.GetType().Name);
                ErrorMessage = userMessage;
            }
            finally
            {
                IsBusy = false;
            }
        }
    }
}
