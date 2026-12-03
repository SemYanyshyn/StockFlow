using Microsoft.Extensions.Logging;
using StockFlow.BusinessLogic.Products;
using StockFlow.BusinessLogic.Suppliers;
using StockFlow.BusinessLogic.Users;
using StockFlow.DataAccess.Suppliers;
using StockFlow.Domain;
using Xunit;

namespace StockFlow.Tests;

public sealed class SupplierServiceTests
{
    private sealed class FakeSupplierRepository : ISupplierRepository
    {
        public List<Supplier> Suppliers { get; } = new();
        public int AddCalls { get; private set; }

        public IReadOnlyList<Supplier> GetAll() => Suppliers.ToList();

        public bool InUse { get; set; }
        public bool Update(Supplier supplier)
        {
            var index = Suppliers.FindIndex(s => s.Id == supplier.Id);
            if (index < 0) return false;
            Suppliers[index] = supplier;
            return true;
        }
        public bool Delete(int id)
        {
            if (InUse) throw new StockFlow.DataAccess.Products.RecordInUseException();
            return Suppliers.RemoveAll(s => s.Id == id) == 1;
        }

        public int Add(Supplier supplier)
        {
            AddCalls++;
            var id = Suppliers.Count + 1;
            Suppliers.Add(new Supplier
            {
                Id = id,
                Name = supplier.Name,
                Phone = supplier.Phone,
                Email = supplier.Email
            });
            return id;
        }
    }

    private static (SupplierService Service, FakeSupplierRepository Repository) Create(UserRole role = UserRole.Admin)
    {
        var repository = new FakeSupplierRepository();
        return (new SupplierService(repository, new TemporaryUserContext(role)), repository);
    }

    [Fact]
    public void MissingRepositoryIsRejected() =>
        Assert.Throws<ArgumentNullException>(() =>
            new SupplierService(null!, new TemporaryUserContext(UserRole.Admin)));

    [Fact]
    public void SupplierAuditLogsWritesAndDenialsWithoutContactData()
    {
        var repository = new FakeSupplierRepository();
        var logger = new FakeLogger<SupplierService>();
        var admin = new SupplierService(repository, new TemporaryUserContext(UserRole.Admin), logger);
        var employee = new SupplierService(repository, new TemporaryUserContext(UserRole.Employee), logger);

        var supplier = admin.Add("Private Supplier", "12345678", "private@example.test");
        admin.Update(supplier.Id, "Updated", "12345678", "private@example.test");
        Assert.Throws<ValidationException>(() => employee.Add("Denied"));
        Assert.Throws<ValidationException>(() => employee.Update(supplier.Id, "Denied"));
        Assert.Throws<ValidationException>(() => employee.Delete(supplier.Id));
        repository.InUse = true;
        Assert.Throws<ValidationException>(() => admin.Delete(supplier.Id));
        repository.InUse = false;
        admin.Delete(supplier.Id);

        Assert.Equal(new[] { "add", "edit", "delete" },
            logger.At(LogLevel.Information).Select(entry => entry.Message.Split(' ')[1]));
        Assert.All(logger.At(LogLevel.Information), entry =>
            Assert.Contains($"administrator 1, supplier {supplier.Id}", entry.Message));
        Assert.Equal(3, logger.At(LogLevel.Warning).Count(entry => entry.Message.Contains("admin role required")));
        Assert.Contains($"Supplier {supplier.Id} delete denied",
            Assert.Single(logger.At(LogLevel.Warning), entry => entry.Message.Contains("movement history")).Message);
        Assert.All(logger.Entries, entry =>
        {
            Assert.DoesNotContain("Private Supplier", entry.Message);
            Assert.DoesNotContain("12345678", entry.Message);
            Assert.DoesNotContain("private@example.test", entry.Message);
            Assert.Null(entry.Exception);
        });
    }

    [Fact]
    public void MissingUserContextIsRejected() =>
        Assert.Throws<ArgumentNullException>(() => new SupplierService(new FakeSupplierRepository(), null!));

    [Fact]
    public void EmployeeCanReadSuppliers()
    {
        var (service, repository) = Create(UserRole.Employee);
        repository.Suppliers.Add(new Supplier { Id = 1, Name = "ТОВ Молоко" });
        Assert.Equal("ТОВ Молоко", Assert.Single(service.GetAll()).Name);
    }

    [Fact]
    public void EmployeeCannotAddSupplier()
    {
        var (service, repository) = Create(UserRole.Employee);
        var error = Assert.Throws<ValidationException>(() => service.Add("ТОВ Молоко"));
        Assert.Equal(SupplierService.AdminOnlyMessage, error.Message);
        Assert.Equal(0, repository.AddCalls);
    }

    [Fact]
    public void AdminCanAddSupplierWithTrimmedContactData()
    {
        var (service, repository) = Create();
        var added = service.Add("  ТОВ Молоко  ", "  +380 50 123 45 67  ", "  Sales@Milk.example  ");
        Assert.Equal(1, added.Id);
        Assert.Equal("ТОВ Молоко", added.Name);
        Assert.Equal("+380 50 123 45 67", added.Phone);
        Assert.Equal("Sales@Milk.example", added.Email);
        Assert.Equal(1, repository.AddCalls);
        Assert.Equal(added.Email, Assert.Single(repository.Suppliers).Email);
    }

    [Fact]
    public void BlankOptionalFieldsBecomeNull()
    {
        var (service, repository) = Create();
        var added = service.Add("ФОП Сад", "  ", "\t");
        Assert.Null(added.Phone);
        Assert.Null(added.Email);
        Assert.Null(Assert.Single(repository.Suppliers).Phone);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void MissingNameIsRejectedWithoutSaving(string? name)
    {
        var (service, repository) = Create();
        var error = Assert.Throws<ValidationException>(() => service.Add(name));
        Assert.Equal(SupplierService.NameRequiredMessage, error.Message);
        Assert.Equal(0, repository.AddCalls);
    }

    [Fact]
    public void TooLongNameIsRejectedWithoutSaving()
    {
        var (service, repository) = Create();
        var error = Assert.Throws<ValidationException>(() => service.Add(new string('а', Supplier.MaxNameLength + 1)));
        Assert.Equal(SupplierService.NameTooLongMessage, error.Message);
        Assert.Equal(0, repository.AddCalls);
    }

    [Fact]
    public void TooLongPhoneIsRejectedWithoutSaving()
    {
        var (service, repository) = Create();
        var error = Assert.Throws<ValidationException>(() => service.Add("ФОП Сад", new string('1', Supplier.MaxPhoneLength + 1)));
        Assert.Equal(SupplierService.PhoneTooLongMessage, error.Message);
        Assert.Equal(0, repository.AddCalls);
    }

    [Theory]
    [InlineData("bad-email")]
    [InlineData("@example.com")]
    [InlineData("name@")]
    [InlineData("a@b@c.com")]
    [InlineData("hello @example.com")]
    public void InvalidEmailIsRejectedWithoutSaving(string email)
    {
        var (service, repository) = Create();
        var error = Assert.Throws<ValidationException>(() => service.Add("ФОП Сад", email: email));
        Assert.Equal(SupplierService.InvalidEmailMessage, error.Message);
        Assert.Equal(0, repository.AddCalls);
    }

    [Fact]
    public void TooLongEmailIsRejectedWithoutSaving()
    {
        var (service, repository) = Create();
        var email = new string('x', Supplier.MaxEmailLength - 8) + "@mail.com";
        var error = Assert.Throws<ValidationException>(() => service.Add("ФОП Сад", email: email));
        Assert.Equal(SupplierService.InvalidEmailMessage, error.Message);
        Assert.Equal(0, repository.AddCalls);
    }

    [Theory]
    [InlineData("молок")]
    [InlineData("МОЛОКО")]
    [InlineData("38050")]
    [InlineData("DAIRY.EXAMPLE")]
    [InlineData("  milk  ")]
    public void FilterMatchesNamePhoneAndEmailIgnoringCase(string query)
    {
        var suppliers = new[]
        {
            new Supplier { Name = "ТОВ Молоко", Phone = "+380501234567", Email = "milk@dairy.example" },
            new Supplier { Name = "ФОП Яблуко", Phone = "+380671234567" }
        };
        var filtered = SupplierService.Filter(suppliers, query);
        Assert.Equal("ТОВ Молоко", Assert.Single(filtered).Name);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void FilterWithBlankQueryReturnsAllSuppliers(string? query)
    {
        var suppliers = new[]
        {
            new Supplier { Name = "Перший" },
            new Supplier { Name = "Другий" }
        };
        Assert.Equal(2, SupplierService.Filter(suppliers, query).Count);
    }

    [Fact]
    public void FilterWithoutMatchesReturnsEmpty()
    {
        var suppliers = new[] { new Supplier { Name = "ФОП Яблуко" } };
        Assert.Empty(SupplierService.Filter(suppliers, "молоко"));
    }

    [Fact]
    public void FilterRejectsNullCollection() =>
        Assert.Throws<ArgumentNullException>(() => SupplierService.Filter(null!, "тест"));
    [Fact]
    public void UpdateTrimsAndClearsOptionalFieldsWithoutMutatingOriginal()
    {
        var (service, repository) = Create();
        var original = service.Add("Original", "123", "a@b");
        var updated = service.Update(original.Id, " Updated ", " ", null);
        Assert.Equal("Updated", updated.Name);
        Assert.Null(updated.Phone);
        Assert.Null(updated.Email);
        Assert.Equal("Original", original.Name);
        Assert.Single(SupplierService.Filter(service.GetAll(), "updated"));
        Assert.Empty(SupplierService.Filter(service.GetAll(), "original"));
        Assert.Throws<ValidationException>(() => service.Update(original.Id, " "));
        Assert.Throws<ValidationException>(() => service.Update(original.Id, "Name", email: "bad"));
        Assert.Equal("Updated", Assert.Single(repository.Suppliers).Name);
    }

    [Fact]
    public void EmployeeCannotUpdateOrDelete()
    {
        var (service, repository) = Create(UserRole.Employee);
        Assert.Throws<ValidationException>(() => service.Update(1, "Name"));
        Assert.Throws<ValidationException>(() => service.Delete(1));
        Assert.Empty(repository.Suppliers);
    }

    [Fact]
    public void DeleteProtectsHistoryAndRemovesUnusedSupplier()
    {
        var (service, repository) = Create();
        var supplier = service.Add("Name");
        repository.InUse = true;
        Assert.Contains("рухами", Assert.Throws<ValidationException>(() => service.Delete(supplier.Id)).Message);
        Assert.Single(repository.Suppliers);
        repository.InUse = false;
        service.Delete(supplier.Id);
        Assert.Empty(repository.Suppliers);
        Assert.Throws<ValidationException>(() => service.Update(supplier.Id, "Name"));
        Assert.Throws<ValidationException>(() => service.Delete(supplier.Id));
    }
}
