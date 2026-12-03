using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using StockFlow.BusinessLogic.Products;
using StockFlow.BusinessLogic.Suppliers;
using StockFlow.BusinessLogic.Users;
using StockFlow.BusinessLogic.Warehouses;
using StockFlow.DataAccess;
using StockFlow.DataAccess.Products;
using StockFlow.DataAccess.Suppliers;
using StockFlow.DataAccess.Warehouses;
using StockFlow.DataAccess.Users;

namespace StockFlow.BusinessLogic;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddStockFlow(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddStockFlowLogging();
        services.TryAddSingleton(TimeProvider.System);

        // Lazy singleton stores configuration only. No shared connection or database access at startup.
        services.AddSingleton(sp => new DbConnectionFactory(configuration, sp.GetRequiredService<ILogger<DbConnectionFactory>>()));
        services.AddSingleton<IStockMovementRepository, StockMovementRepository>();
        services.AddSingleton<IStockTransactionFactory, NpgsqlStockTransactionFactory>();
        // Module owners add their real services/repositories here when implemented.
        services.AddSingleton<AuthenticatedUserContext>();
        services.AddSingleton<ICurrentUserContext>(sp => sp.GetRequiredService<AuthenticatedUserContext>());
        services.AddSingleton<IUserRepository, UserRepository>();
        services.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();
        services.AddSingleton<UserService>();
        // Resolve the repository inside Login, so missing/invalid DB settings are shown in the login window.
        services.AddSingleton<AuthService>(sp => new AuthService(
            () => sp.GetRequiredService<IUserRepository>(), sp.GetRequiredService<IPasswordHasher>(),
            sp.GetRequiredService<AuthenticatedUserContext>(), sp.GetRequiredService<ILogger<AuthService>>(),
            sp.GetRequiredService<TimeProvider>()));
        services.AddSingleton<ICategoryRepository, CategoryRepository>();
        services.AddSingleton<IProductRepository, ProductRepository>();
        services.AddSingleton<CategoryService>();
        services.AddSingleton<ProductService>();
        services.AddSingleton<ISupplierRepository, SupplierRepository>();
        services.AddSingleton<SupplierService>();
        services.AddSingleton<IWarehouseRepository, WarehouseRepository>();
        services.AddSingleton<WarehouseService>();
        // Read-only invoices do not depend on the stock registration module.
        services.AddSingleton<IStockMovementReadRepository, StockMovementReadRepository>();
        services.AddSingleton<StockMovementQueryService>();
        services.AddSingleton<IStockRepository, StockRepository>();
        services.AddSingleton<StockService>();
        services.AddSingleton<IStockReportingQueryRepository, StockReportingQueryRepository>();
        services.AddSingleton<StockReportingQueryService>();
        services.AddStockMovementServices();
        services.AddSingleton<StockMovementNumberRepository>();
        services.AddTransient<IStockMovementEditorService, StockMovementEditorService>();
        return services;
    }
}
