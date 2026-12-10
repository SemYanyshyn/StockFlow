using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using StockFlow.BusinessLogic.Products;
using StockFlow.BusinessLogic.Users;
using StockFlow.DataAccess;
using StockFlow.DataAccess.Products;
using StockFlow.Domain;
using StockFlow.UI.Services;
using StockFlow.UI.ViewModels;
using Xunit;

namespace StockFlow.Tests;

public sealed class ProductsErrorLoggingTests
{
    private const string SensitiveMarker = "Password=products-screen-secret";

    [Fact]
    public async Task Load_UnexpectedRepositoryError_LogsSafeStackAndShowsConnectionMessage()
    {
        var logger = new FakeLogger<ProductsViewModel>();
        var screen = CreateScreen(new FailingProductRepository(new IOException(SensitiveMarker)), logger);

        await screen.LoadCommand.ExecuteAsync(null);

        Assert.Equal(DataErrorText.ConnectionFailed, screen.ErrorMessage);
        var entry = Assert.Single(logger.At(LogLevel.Error));
        Assert.Contains("Збій операції завантаження товарів і категорій (IOException", entry.Message);
        Assert.Contains(nameof(FailingProductRepository.GetAll), entry.Message);
        Assert.DoesNotContain(SensitiveMarker, entry.Message);
        Assert.Null(entry.Exception);
    }

    [Fact]
    public async Task Load_DatabaseOpenFailure_DoesNotDuplicateConnectionLog()
    {
        var logger = new FakeLogger<ProductsViewModel>();
        var screen = CreateScreen(new FailingProductRepository(new DatabaseOpenException()), logger);

        await screen.LoadCommand.ExecuteAsync(null);

        Assert.Equal(DataErrorText.ConnectionFailed, screen.ErrorMessage);
        Assert.Empty(logger.Entries);
    }

    private static ProductsViewModel CreateScreen(IProductRepository products, FakeLogger<ProductsViewModel> logger)
    {
        var user = new TemporaryUserContext(UserRole.Admin);
        return new ProductsViewModel(
            new ProductService(products, user, NullLogger<ProductService>.Instance),
            new CategoryService(new EmptyCategoryRepository(), user, NullLogger<CategoryService>.Instance),
            user,
            new Confirmation(),
            logger);
    }

    private sealed class FailingProductRepository(Exception error) : IProductRepository
    {
        public IReadOnlyList<Product> GetAll() => throw error;
        public int Add(Product product) => throw error;
        public Product? GetById(int productId) => throw error;
        public bool Update(Product product) => throw error;
        public bool HasRelatedRecords(int productId) => throw error;
        public bool Delete(int productId) => throw error;
    }

    private sealed class EmptyCategoryRepository : ICategoryRepository
    {
        public IReadOnlyList<Category> GetAll() => Array.Empty<Category>();
        public int Add(Category category) => throw new NotSupportedException();
        public bool Update(Category category) => throw new NotSupportedException();
        public int CountProducts(int categoryId) => throw new NotSupportedException();
        public bool Delete(int categoryId) => throw new NotSupportedException();
    }

    private sealed class Confirmation : IConfirmationService
    {
        public bool Confirm(string message) => true;
    }
}
