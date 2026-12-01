using Dfe.ManageEntitlementFunding.Domain.Children;
using Microsoft.EntityFrameworkCore;

namespace Dfe.ManageEntitlementFunding.Api.Data;

public sealed class FundingDbContext(DbContextOptions<FundingDbContext> options) : DbContext(options)
{
    public DbSet<Child> Children => Set<Child>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Child>(child =>
        {
            child.Property(c => c.Name).HasMaxLength(200);
            child.Property(c => c.CreatedByUserId).HasMaxLength(200);
            child.HasIndex(c => c.CreatedByUserId);

            // Owned by the default /DevLogin subject id so it is visible after a default dev login.
            // Seed data is emitted into the migration and applied by the migration bundle.
            child.HasData(new Child { Id = new Guid("5b0f6d0e-6a0b-4c58-9d0a-3b8c1f1d2a01"), Name = "Seeded Child", CreatedByUserId = "user-123-test" });
        });
    }
}
