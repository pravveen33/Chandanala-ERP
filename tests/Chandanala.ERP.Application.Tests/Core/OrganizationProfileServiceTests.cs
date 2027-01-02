using System.Collections;
using System.Linq.Expressions;
using Chandanala.ERP.Application.Abstractions.Persistence;
using Chandanala.ERP.Application.Core.Organization;
using Chandanala.ERP.Domain.Administration.Entities;
using Chandanala.ERP.Domain.Core;
using Chandanala.ERP.Domain.Customers.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;

namespace Chandanala.ERP.Application.Tests.Core;

public sealed class OrganizationProfileServiceTests
{
    private static readonly DateTimeOffset FixedUtc = new(2026, 12, 29, 6, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task GetCurrentProfileAsync_ReturnsPrimaryProfile()
    {
        var db = new FakeCoreDbContext();
        var first = CreateProfile("First Pharmacy", "36ABCDE1234F1Z5", FixedUtc);
        var second = CreateProfile("Second Pharmacy", "36ABCDE1234F1Z6", FixedUtc.AddHours(1));
        db.Profiles.AddRange(second, first);

        var service = new OrganizationProfileService(db);
        var current = await service.GetCurrentProfileAsync();

        Assert.NotNull(current);
        Assert.Equal("First Pharmacy", current!.BusinessName);
    }

    [Fact]
    public async Task GetCurrentProfileAsync_SameCreatedAtUtc_OrdersDeterministicallyById()
    {
        var db = new FakeCoreDbContext();
        var a = CreateProfile("Profile A", null, FixedUtc);
        var b = CreateProfile("Profile B", null, FixedUtc);
        var expectedFirst = a.Id.CompareTo(b.Id) <= 0 ? a : b;
        var second = ReferenceEquals(expectedFirst, a) ? b : a;
        db.Profiles.AddRange(second, expectedFirst);

        var service = new OrganizationProfileService(db);
        var current = await service.GetCurrentProfileAsync();

        Assert.NotNull(current);
        Assert.Equal(expectedFirst.Id, current!.Id);
    }

    [Fact]
    public async Task UpdateProfileAsync_ValidRequest_UpdatesAndNormalizesFields()
    {
        var db = new FakeCoreDbContext();
        var profile = CreateProfile("Old Name", "36ABCDE1234F1Z5", FixedUtc);
        db.Profiles.Add(profile);

        var service = new OrganizationProfileService(db);
        var result = await service.UpdateProfileAsync(new UpdateOrganizationProfileRequest(
            ProfileId: profile.Id,
            ExpectedRowVersion: profile.RowVersion,
            BusinessName: " New Shaarada Pharma ",
            BusinessType: PharmacyBusinessType.RetailAndWholesale,
            OwnerFullName: " Praveen Kumar ",
            MobileNumber: "9876543210",
            Email: "owner@shaarada.in",
            AddressLine1: "Main Road",
            City: "Hyderabad",
            State: "Telangana",
            Pincode: "500001",
            DrugLicenceNo20B: " DL-20B-123 ",
            DrugLicenceNo21B: " DL-21B-456 ",
            DrugLicenceValidTill: new DateOnly(2029, 3, 31),
            Gstin: "36xyzde1234f1z9",
            PanNumber: "xyzde1234f",
            FssaiNumber: "12345678901234",
            RegisteredPharmacistName: "Dr. Rao",
            PharmacistRegistrationNo: "TSPCI-99"));

        Assert.Equal(OrganizationProfileUpdateStatus.Updated, result.Status);
        Assert.Equal("New Shaarada Pharma", result.Profile!.BusinessName);
        Assert.Equal("36XYZDE1234F1Z9", result.Profile.Gstin);
        Assert.Equal("XYZDE1234F", result.Profile.PanNumber);
        Assert.Equal("DL-20B-123", result.Profile.DrugLicenceNo20B);
        Assert.Equal("DL-21B-456", result.Profile.DrugLicenceNo21B);
    }

    [Fact]
    public async Task UpdateProfileAsync_InvalidGstinOrEmptyName_ReturnsValidationFailed()
    {
        var db = new FakeCoreDbContext();
        var profile = CreateProfile("Valid Name", null, FixedUtc);
        db.Profiles.Add(profile);

        var service = new OrganizationProfileService(db);
        var badGstin = await service.UpdateProfileAsync(new UpdateOrganizationProfileRequest(
            profile.Id, profile.RowVersion, "Valid Name", PharmacyBusinessType.RetailPharmacy,
            "Owner", "9999999999", "a@b.com", "Addr", "City", "State", "500001", Gstin: "SHORT"));

        Assert.Equal(OrganizationProfileUpdateStatus.ValidationFailed, badGstin.Status);

        var emptyName = await service.UpdateProfileAsync(new UpdateOrganizationProfileRequest(
            profile.Id, profile.RowVersion, " ", PharmacyBusinessType.RetailPharmacy,
            "Owner", "9999999999", "a@b.com", "Addr", "City", "State", "500001"));

        Assert.Equal(OrganizationProfileUpdateStatus.ValidationFailed, emptyName.Status);
    }

    [Fact]
    public async Task UpdateProfileAsync_StaleRowVersion_ReturnsConcurrencyConflict()
    {
        var db = new FakeCoreDbContext();
        var profile = CreateProfile("Shop", null, FixedUtc);
        db.Profiles.Add(profile);

        var service = new OrganizationProfileService(db);
        var result = await service.UpdateProfileAsync(new UpdateOrganizationProfileRequest(
            profile.Id, ExpectedRowVersion: profile.RowVersion + 1, "Shop Updated",
            PharmacyBusinessType.RetailPharmacy, "Owner", "9999999999", "a@b.com", "Addr", "City", "State", "500001"));

        Assert.Equal(OrganizationProfileUpdateStatus.ConcurrencyConflict, result.Status);
    }

    [Fact]
    public async Task UpdateProfileAsync_DuplicateGstin_ReturnsDuplicateGstin()
    {
        var db = new FakeCoreDbContext();
        var first = CreateProfile("First", "36ABCDE1234F1Z5", FixedUtc);
        var second = CreateProfile("Second", "36XYZDE1234F1Z9", FixedUtc.AddMinutes(10));
        db.Profiles.AddRange(first, second);

        var service = new OrganizationProfileService(db);
        var result = await service.UpdateProfileAsync(new UpdateOrganizationProfileRequest(
            second.Id, second.RowVersion, "Second", PharmacyBusinessType.RetailPharmacy,
            "Owner", "9999999999", "a@b.com", "Addr", "City", "State", "500001",
            Gstin: "36abcde1234f1z5"));

        Assert.Equal(OrganizationProfileUpdateStatus.DuplicateGstin, result.Status);
    }

    private static OrganizationProfile CreateProfile(string name, string? gstin, DateTimeOffset createdAt) =>
        OrganizationProfile.Create(
            Guid.NewGuid(),
            name,
            PharmacyBusinessType.RetailPharmacy,
            "Owner",
            "9876543210",
            "owner@example.com",
            "Main Road",
            "Hyderabad",
            "Telangana",
            "500001",
            createdAt,
            gstin: gstin);

    private sealed class FakeCoreDbContext : ICoreDbContext
    {
        public List<OrganizationProfile> Profiles { get; } = [];
        public DbSet<OrganizationProfile> OrganizationProfiles => new AsyncInMemoryDbSet<OrganizationProfile>(Profiles);
        public DbSet<Customer> Customers => new AsyncInMemoryDbSet<Customer>([]);
        public DbSet<User> Users => new AsyncInMemoryDbSet<User>([]);
        public DbSet<Role> Roles => new AsyncInMemoryDbSet<Role>([]);
        public DbSet<UserRole> UserRoles => new AsyncInMemoryDbSet<UserRole>([]);
        public DbSet<AuditLog> AuditLogs => new AsyncInMemoryDbSet<AuditLog>([]);
        public DbSet<ModuleToggle> ModuleToggles => new AsyncInMemoryDbSet<ModuleToggle>([]);
        public DbSet<ModuleToggleAuditLog> ModuleToggleAuditLogs => new AsyncInMemoryDbSet<ModuleToggleAuditLog>([]);
        public DbSet<PrintConfiguration> PrintConfigurations => new AsyncInMemoryDbSet<PrintConfiguration>([]);
        public DbSet<PrinterProfile> PrinterProfiles => new AsyncInMemoryDbSet<PrinterProfile>([]);
        public DbSet<StoreSettings> StoreSettings => new AsyncInMemoryDbSet<StoreSettings>([]);

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(1);
    }

    private sealed class AsyncInMemoryDbSet<T> : DbSet<T>, IQueryable<T>, IAsyncEnumerable<T>
        where T : class
    {
        private readonly List<T> _data;
        private readonly IQueryable<T> _queryable;

        public AsyncInMemoryDbSet(List<T> data)
        {
            _data = data;
            _queryable = data.AsQueryable();
        }

        public override Microsoft.EntityFrameworkCore.Metadata.IEntityType EntityType => throw new NotSupportedException();
        public Type ElementType => _queryable.ElementType;
        public Expression Expression => _queryable.Expression;
        public IQueryProvider Provider => new AsyncQueryProvider<T>(_queryable.Provider);

        public IEnumerator<T> GetEnumerator() => _data.GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => _data.GetEnumerator();
        public override IAsyncEnumerator<T> GetAsyncEnumerator(CancellationToken cancellationToken = default) =>
            new AsyncEnumerator<T>(_data.GetEnumerator());
    }

    private sealed class AsyncQueryProvider<TEntity> : IAsyncQueryProvider
    {
        private readonly IQueryProvider _inner;

        public AsyncQueryProvider(IQueryProvider inner) => _inner = inner;

        public IQueryable CreateQuery(Expression expression) => new AsyncEnumerable<TEntity>(expression);
        public IQueryable<TElement> CreateQuery<TElement>(Expression expression) => new AsyncEnumerable<TElement>(expression);
        public object? Execute(Expression expression) => _inner.Execute(expression);
        public TResult Execute<TResult>(Expression expression) => _inner.Execute<TResult>(expression);

        public TResult ExecuteAsync<TResult>(Expression expression, CancellationToken cancellationToken = default)
        {
            var resultType = typeof(TResult).GetGenericArguments()[0];
            var exec = typeof(IQueryProvider)
                .GetMethods()
                .Single(m => m.Name == nameof(IQueryProvider.Execute) && m.IsGenericMethod && m.GetParameters().Length == 1)
                .MakeGenericMethod(resultType)
                .Invoke(_inner, [expression]);

            return (TResult)typeof(Task)
                .GetMethod(nameof(Task.FromResult))!
                .MakeGenericMethod(resultType)
                .Invoke(null, [exec])!;
        }
    }

    private sealed class AsyncEnumerable<T> : EnumerableQuery<T>, IAsyncEnumerable<T>, IQueryable<T>
    {
        public AsyncEnumerable(Expression expression) : base(expression) { }
        public IAsyncEnumerator<T> GetAsyncEnumerator(CancellationToken cancellationToken = default) =>
            new AsyncEnumerator<T>(this.AsEnumerable().GetEnumerator());
        IQueryProvider IQueryable.Provider => new AsyncQueryProvider<T>(this);
    }

    private sealed class AsyncEnumerator<T> : IAsyncEnumerator<T>
    {
        private readonly IEnumerator<T> _inner;
        public AsyncEnumerator(IEnumerator<T> inner) => _inner = inner;
        public T Current => _inner.Current;
        public ValueTask<bool> MoveNextAsync() => new(_inner.MoveNext());
        public ValueTask DisposeAsync()
        {
            _inner.Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
