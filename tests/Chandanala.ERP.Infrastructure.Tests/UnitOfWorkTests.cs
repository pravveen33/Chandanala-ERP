using Chandanala.ERP.Application.Common.Exceptions;
using Chandanala.ERP.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;

namespace Chandanala.ERP.Infrastructure.Tests;

public sealed class UnitOfWorkTests
{
    [Fact]
    public async Task SaveChangesAsync_WhenCustomerCodeUniqueViolationOccurs_PreservesOriginalDbUpdateException()
    {
        var postgresException = new PostgresException(
            "duplicate key value violates unique constraint",
            "ERROR",
            "ERROR",
            PostgresErrorCodes.UniqueViolation,
            constraintName: "IX_Customers_CustomerCode");

        var originalException = new DbUpdateException(
            "A database update failed.",
            postgresException);

        var interceptor = new ThrowingSaveChangesInterceptor(originalException);
        var options = new DbContextOptionsBuilder<CoreDbContext>()
            .UseNpgsql("Host=localhost;Database=chandanala_test;Username=test;Password=test")
            .AddInterceptors(interceptor)
            .Options;

        await using var context = new CoreDbContext(options);
        var unitOfWork = new UnitOfWork(context);

        var actual = await Assert.ThrowsAsync<DuplicateCustomerCodeException>(
            () => unitOfWork.SaveChangesAsync());

        Assert.Same(originalException, actual.InnerException);
        Assert.Null(actual.CustomerCode);
        Assert.Equal(
            "A customer with the same code already exists.",
            actual.Message);
    }

    private sealed class ThrowingSaveChangesInterceptor : SaveChangesInterceptor
    {
        private readonly DbUpdateException _exception;

        public ThrowingSaveChangesInterceptor(DbUpdateException exception)
        {
            _exception = exception;
        }

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            return ValueTask.FromException<InterceptionResult<int>>(_exception);
        }
    }
}
