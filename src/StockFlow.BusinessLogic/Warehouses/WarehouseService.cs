using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Extensions.Logging;
using StockFlow.BusinessLogic.Products;
using StockFlow.DataAccess.Products;
using StockFlow.DataAccess.Warehouses;
using StockFlow.Domain;
using StockFlow.BusinessLogic.Users;

namespace StockFlow.BusinessLogic.Warehouses;

public sealed class WarehouseService
{
    private readonly IWarehouseRepository _warehouseRepository;
    private readonly ICurrentUserContext _currentUserContext;
    private readonly ILogger<WarehouseService> _logger;

    public WarehouseService(
        IWarehouseRepository warehouseRepository,
        ICurrentUserContext currentUserContext,
        ILogger<WarehouseService> logger)
    {
        _warehouseRepository = warehouseRepository ?? throw new ArgumentNullException(nameof(warehouseRepository));
        _currentUserContext = currentUserContext ?? throw new ArgumentNullException(nameof(currentUserContext));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public IReadOnlyList<Warehouse> GetAll() => _warehouseRepository.GetAll();

    public int Add(string? name, string? address)
    {
        if (!_currentUserContext.IsAdmin)
        {
            LogRoleRefusal("додати склад");
            throw new InvalidOperationException("Додавати склади може лише Адміністратор.");
        }

        name = name?.Trim();
        address = string.IsNullOrWhiteSpace(address) ? null : address.Trim();

        if (string.IsNullOrWhiteSpace(name))
            throw new ValidationException("Назва складу обов'язкова.");

        var warehouse = new Warehouse
        {
            Name = name,
            Address = address
        };

        var id = _warehouseRepository.Add(warehouse);
        _logger.LogInformation("Склад {WarehouseId} «{WarehouseName}» додано. Користувач: {Username}",
            id, warehouse.Name, _currentUserContext.CurrentUser.Username);
        return id;
    }

    public bool Update(Warehouse warehouse)
    {
        if (!_currentUserContext.IsAdmin)
        {
            LogRoleRefusal("змінити склад");
            throw new InvalidOperationException("Редагувати склади може лише Адміністратор.");
        }

        ArgumentNullException.ThrowIfNull(warehouse);

        var name = warehouse.Name?.Trim();
        var address = string.IsNullOrWhiteSpace(warehouse.Address) ? null : warehouse.Address.Trim();

        if (string.IsNullOrWhiteSpace(name))
            throw new ValidationException("Назва складу обов'язкова.");

        warehouse.Name = name;
        warehouse.Address = address;

        var updated = _warehouseRepository.Update(warehouse);
        if (updated)
        {
            _logger.LogInformation("Склад {WarehouseId} перейменовано на «{WarehouseName}». Користувач: {Username}",
                warehouse.Id, warehouse.Name, _currentUserContext.CurrentUser.Username);
        }

        return updated;
    }

    public bool Delete(int id)
    {
        if (!_currentUserContext.IsAdmin)
        {
            LogRoleRefusal("видалити склад");
            throw new InvalidOperationException("Видаляти склади може лише Адміністратор.");
        }

        var warehouseName = _warehouseRepository.GetAll().FirstOrDefault(warehouse => warehouse.Id == id)?.Name;
        try
        {
            var deleted = _warehouseRepository.Delete(id);
            if (deleted)
            {
                _logger.LogInformation("Склад {WarehouseId} «{WarehouseName}» видалено. Користувач: {Username}",
                    id, warehouseName, _currentUserContext.CurrentUser.Username);
            }

            return deleted;
        }
        catch (Exception error) when (error is InvalidOperationException or RecordInUseException)
        {
            _logger.LogWarning(
                "Склад {WarehouseId} «{WarehouseName}» не видалено: є залишки або рухи товарів. Користувач: {Username}",
                id, warehouseName, _currentUserContext.CurrentUser.Username);
            throw new ValidationException(
                "Неможливо видалити склад, оскільки на ньому є залишки або рухи товарів.");
        }
    }

    private void LogRoleRefusal(string action) =>
        _logger.LogWarning("Відмова за роллю: користувач {Username} ({Role}), спроба {Action}",
            _currentUserContext.CurrentUser.Username, _currentUserContext.Role, action);
}
