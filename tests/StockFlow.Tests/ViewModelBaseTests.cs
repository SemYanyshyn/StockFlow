using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Logging;
using StockFlow.DataAccess;
using Xunit;

namespace StockFlow.Tests;

public sealed class ViewModelBaseTests
{
    [Fact]
    public async Task RunSafeAsync_ValidationException_ShowsValidationMessageWithoutErrorLog()
    {
        var logger = new FakeLogger<TestViewModel>();
        var viewModel = new TestViewModel(logger);

        await viewModel.Run(() => Task.FromException(new ValidationException("Перевірте дані.")));

        Assert.Equal("Перевірте дані.", viewModel.ErrorMessage);
        Assert.Empty(logger.At(LogLevel.Error));
        Assert.False(viewModel.IsBusy);
    }

    [Fact]
    public async Task RunSafeAsync_UnexpectedException_LogsSafelyAndShowsUserMessage()
    {
        var logger = new FakeLogger<TestViewModel>();
        var viewModel = new TestViewModel(logger);

        await viewModel.Run(() => Task.FromException(new InvalidOperationException("sensitive connection details")));

        Assert.Equal("Не вдалося виконати дію.", viewModel.ErrorMessage);
        var logEntry = Assert.Single(logger.At(LogLevel.Error));
        Assert.Contains("Збій операції Run (InvalidOperationException", logEntry.Message);
        Assert.Contains("Стек:", logEntry.Message);
        Assert.DoesNotContain("sensitive connection details", logEntry.Message);
        Assert.Null(logEntry.Exception);
        Assert.False(viewModel.IsBusy);
    }

    [Fact]
    public async Task RunSafeAsync_DatabaseOpenFailure_ShowsUnavailableMessageWithoutDuplicateLog()
    {
        var logger = new FakeLogger<TestViewModel>();
        var viewModel = new TestViewModel(logger);

        await viewModel.Run(() => Task.FromException(new DatabaseOpenException()));

        Assert.Equal(StockFlow.UI.ViewModels.ViewModelBase.DatabaseUnavailableMessage, viewModel.ErrorMessage);
        Assert.Empty(logger.Entries);
        Assert.False(viewModel.IsBusy);
    }

    [Fact]
    public async Task RunSafeAsync_Success_ResetsIsBusyAfterAction()
    {
        var viewModel = new TestViewModel(new FakeLogger<TestViewModel>());

        await viewModel.Run(() =>
        {
            Assert.True(viewModel.IsBusy);
            return Task.CompletedTask;
        });

        Assert.False(viewModel.IsBusy);
        Assert.Null(viewModel.ErrorMessage);
    }

    private sealed class TestViewModel : StockFlow.UI.ViewModels.ViewModelBase
    {
        public TestViewModel(ILogger logger) : base(logger)
        {
        }

        public Task Run(Func<Task> action) =>
            RunSafeAsync(action, "Не вдалося виконати дію.");
    }
}
