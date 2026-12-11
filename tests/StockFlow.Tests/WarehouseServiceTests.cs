using System;
using System.Collections.Generic;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using StockFlow.BusinessLogic.Products;
using StockFlow.BusinessLogic.Users;
using StockFlow.BusinessLogic.Warehouses;
using StockFlow.DataAccess.Warehouses;
using StockFlow.Domain;
using Xunit;

namespace StockFlow.Tests;

public sealed class WarehouseServiceTests
{
    private sealed class FakeWarehouseRepository : IWarehouseRepository
    {
        public List<Warehouse> Warehouses { get; } = new();
        public int AddCalls { get; private set; }
        public Exception? DeleteException { get; set; }
        public IReadOnlyList<Warehouse> GetAll() => Warehouses.ToArray();
        public int Add(Warehouse warehouse)
        {
            AddCalls++;
            Warehouses.Add(new Warehouse
            {
                Id = AddCalls,
                Name = warehouse.Name,
                Address = warehouse.Address
            });
            return AddCalls;
        }

        public bool Update(Warehouse warehouse)
        {
            var index = Warehouses.FindIndex(w => w.Id == warehouse.Id);
            if (index < 0) return false;
            Warehouses[index] = new Warehouse { Id = warehouse.Id, Name = warehouse.Name, Address = warehouse.Address };
            return true;
        }

        public bool Delete(int id)
        {
            if (DeleteException is not null)
                throw DeleteException;

            return Warehouses.RemoveAll(w => w.Id == id) > 0;
        }
    }

    private sealed class FakeUserContext : ICurrentUserContext
    {
        public bool IsAdmin { get; set; }
        public UserRole Role => IsAdmin ? UserRole.Admin : UserRole.Employee;
        public int UserId => IsAdmin ? 1 : 2;
        public User CurrentUser => new User
        {
            Id = UserId,
            Username = IsAdmin ? "admin" : "employee",
            PasswordHash = "hash",
            FullName = IsAdmin ? "Адміністратор" : "Працівник складу",
            Role = Role,
            IsActive = true
        };
    }


    [Fact]
    public void Add_WhenUserIsNotAdmin_ThrowsInvalidOperationException()
    {
        var repo = new FakeWarehouseRepository();
        var user = new FakeUserContext { IsAdmin = false };
        var service = new WarehouseService(repo, user, NullLogger<WarehouseService>.Instance);

        var ex = Assert.Throws<InvalidOperationException>(() => service.Add("Склад", "Адреса"));
        Assert.Equal("Додавати склади може лише Адміністратор.", ex.Message);
        Assert.Empty(repo.Warehouses);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Add_WhenNameIsEmptyOrWhitespace_ThrowsValidationException(string? name)
    {
        var repo = new FakeWarehouseRepository();
        var user = new FakeUserContext { IsAdmin = true };
        var service = new WarehouseService(repo, user, NullLogger<WarehouseService>.Instance);

        var ex = Assert.Throws<ValidationException>(() => service.Add(name, "Адреса"));
        Assert.Equal("Назва складу обов'язкова.", ex.Message);
        Assert.Empty(repo.Warehouses);
    }

    [Fact]
    public void Add_WhenValidData_TrimsStringsAndSavesToRepository()
    {
        var repo = new FakeWarehouseRepository();
        var user = new FakeUserContext { IsAdmin = true };
        var service = new WarehouseService(repo, user, NullLogger<WarehouseService>.Instance);

        var id = service.Add("  Склад 1  ", "   вул. Київська  ");
        Assert.Equal(1, id);
        Assert.Single(repo.Warehouses);
        Assert.Equal("Склад 1", repo.Warehouses[0].Name);
        Assert.Equal("вул. Київська", repo.Warehouses[0].Address);

        var id2 = service.Add("Склад 2", "   ");
        Assert.Equal(2, id2);
        Assert.Equal("Склад 2", repo.Warehouses[1].Name);
        Assert.Null(repo.Warehouses[1].Address);
    }

    [Fact]
    public void Add_WhenValidData_LogsWarehouseIdAndName()
    {
        var repository = new FakeWarehouseRepository();
        var logger = new FakeLogger<WarehouseService>();
        var service = new WarehouseService(repository, new FakeUserContext { IsAdmin = true }, logger);

        var id = service.Add("Склад журналювання", null);

        var entry = Assert.Single(logger.At(LogLevel.Information));
        Assert.Contains(id.ToString(), entry.Message);
        Assert.Contains("Склад журналювання", entry.Message);
        Assert.Contains("admin", entry.Message);
    }

    [Fact]
    public void Delete_WhenWarehouseHasStock_LogsWarningAndThrowsValidationException()
    {
        const string expectedMessage =
            "Неможливо видалити склад, оскільки на ньому є залишки або рухи товарів.";
        var repository = new FakeWarehouseRepository
        {
            DeleteException = new InvalidOperationException(expectedMessage)
        };
        repository.Warehouses.Add(new Warehouse { Id = 1, Name = "Склад із залишками" });
        var logger = new FakeLogger<WarehouseService>();
        var service = new WarehouseService(repository, new FakeUserContext { IsAdmin = true }, logger);

        var error = Assert.Throws<ValidationException>(() => service.Delete(1));

        Assert.Equal(expectedMessage, error.Message);
        Assert.Single(logger.At(LogLevel.Warning));
        Assert.Empty(logger.At(LogLevel.Error));
    }

    [Fact]
    public void GetAll_ReturnsAllWarehousesFromRepository()
    {
        var repo = new FakeWarehouseRepository();
        repo.Warehouses.Add(new Warehouse { Id = 1, Name = "Склад 1", Address = "Адреса 1" });
        repo.Warehouses.Add(new Warehouse { Id = 2, Name = "Склад 2", Address = null });
        var user = new FakeUserContext { IsAdmin = false };
        var service = new WarehouseService(repo, user, NullLogger<WarehouseService>.Instance);

        var all = service.GetAll();
        Assert.Equal(2, all.Count);
        Assert.Equal("Склад 1", all[0].Name);
        Assert.Equal("Склад 2", all[1].Name);
    }
}
