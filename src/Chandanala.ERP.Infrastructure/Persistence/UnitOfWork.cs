using Chandanala.ERP.Application.Common.Exceptions;
using Chandanala.ERP.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;
using Npgsql;
namespace Chandanala.ERP.Infrastructure.Persistence;

public sealed class UnitOfWork : IUnitOfWork
{
    private readonly CoreDbContext _context;
    public UnitOfWork(CoreDbContext context)
    {
        _context = context;
    }
    public async Task<int> SaveChangesAsync(
        CancellationToken cancellationToken = default)
    {
        try
        {
            return await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is PostgresException pg
                  && pg.SqlState == PostgresErrorCodes.UniqueViolation
                  && pg.ConstraintName == "IX_Customers_CustomerCode")
        {
            throw new DuplicateCustomerCodeException(
                customerCode: null,
                innerException: ex);
        }
    }
}