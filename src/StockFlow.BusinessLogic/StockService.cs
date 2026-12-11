using Microsoft.Extensions.Logging;
using StockFlow.BusinessLogic.Products;
using StockFlow.DataAccess;
using StockFlow.DataAccess.Products;
using StockFlow.DataAccess.Warehouses;
using StockFlow.Domain;
using StockFlow.BusinessLogic.Users;

namespace StockFlow.BusinessLogic;

public sealed class StockService
{
    public const string MinThresholdAdminOnlyMessage =
        "Змінювати мінімальну норму запасу може лише Адміністратор.";
    public const string NegativeMinThresholdMessage =
        "Мінімальна норма запасу не може бути від'ємною.";
    public const string InvalidStockLocationMessage =
        "Потрібно обрати товар і склад.";

    private readonly IStockRepository _stockRepository;
    private readonly IProductRepository _productRepository;
    private readonly IWarehouseRepository _warehouseRepository;
    private readonly ICurrentUserContext _currentUser;
    private readonly ILogger<StockService> _logger;

    public StockService(
        IStockRepository stockRepository,
        IProductRepository productRepository,
        IWarehouseRepository warehouseRepository,
        ICurrentUserContext currentUser,
        ILogger<StockService> logger)
    {
        _stockRepository = stockRepository ?? throw new ArgumentNullException(nameof(stockRepository));
        _productRepository = productRepository ?? throw new ArgumentNullException(nameof(productRepository));
        _warehouseRepository = warehouseRepository ?? throw new ArgumentNullException(nameof(warehouseRepository));
        _currentUser = currentUser ?? throw new ArgumentNullException(nameof(currentUser));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public static bool IsBelowThreshold(int quantity, int minThreshold) =>
        minThreshold > 0 && quantity < minThreshold;

    public IReadOnlyList<StockBalanceRowDto> GetRows(int? warehouseId = null)
    {
        if (warehouseId is <= 0)
        {
            throw new ValidationException("Некоректний ідентифікатор складу.");
        }

        var stocks = _stockRepository.GetAll(warehouseId);
        if (stocks.Count == 0)
        {
            return Array.Empty<StockBalanceRowDto>();
        }

        var products = _productRepository








.GetAll().ToDictionary(p => p.Id);
        var warehouses = _warehouseRepository.GetAll().ToDictionary(w => w.Id);

        return stocks
            .Select(s =>
            {
                var hasProduct = products.TryGetValue(s.ProductId, out var product);
                var hasWarehouse = warehouses.TryGetValue(s.WarehouseId, out var warehouse);










                return new StockBalanceRowDto(
                    ProductId: s.ProductId,
                    WarehouseId: s.WarehouseId,
                     ProductName: hasProduct ? product!.Name : $"Товар #{s.ProductId}",
                     Unit: hasProduct ? MapUnit(product!.Unit) : "piece",
                     WarehouseName: hasWarehouse ? warehouse!.Name : $"Склад #{s.WarehouseId}",
                     Quantity: s.Quantity,
                     MinThreshold: s.MinThreshold,






                    IsLow: IsBelowThreshold(s.Quantity, s.MinThreshold));
            })
            .OrderBy(r => r.ProductName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(r => r.WarehouseName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public void UpdateMinThreshold(int productId, int warehouseId, int minThreshold)
    {
        if (!_currentUser.IsAdmin)
        {
            _logger.LogWarning("Відмова за роллю: користувач {Username} ({Role}), спроба змінити мінімальну норму товару {ProductId} на складі {WarehouseId}",
                _currentUser.CurrentUser.Username, _currentUser.Role, productId, warehouseId);
            throw new InvalidOperationException(MinThresholdAdminOnlyMessage);
        }

        if (minThreshold < 0)
        {
            throw new ValidationException(NegativeMinThresholdMessage);
        }

        if (productId <= 0 || warehouseId <= 0)
        {
            throw new ValidationException(InvalidStockLocationMessage);
        }

        _stockRepository.UpdateMinThreshold(productId, warehouseId, minThreshold);
        _logger.LogInformation(
            "Мінімальну норму товару {ProductId} на складі {WarehouseId} змінено на {MinThreshold}. Користувач: {Username}",
            productId, warehouseId, minThreshold, _currentUser.CurrentUser.Username);
    }







    private static string MapUnit(UnitOfMeasure unit) => unit switch
    {
        UnitOfMeasure.Kilogram => "kg",
        UnitOfMeasure.Liter => "liter",
        _ => "piece"
    };
}

public sealed record StockBalanceRowDto(
    int ProductId,
    int WarehouseId,
    string ProductName,
    string Unit,
    string WarehouseName,
    int Quantity,
    int MinThreshold,
    bool IsLow);
