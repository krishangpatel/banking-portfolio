using Microsoft.EntityFrameworkCore;

namespace Ledgerline.Accounts;

public class AccountsDbContext(DbContextOptions<AccountsDbContext> options) : DbContext(options)
{
    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<AccountOwner> AccountOwners => Set<AccountOwner>();

    // Fluent API, not data annotations — keeps Account/AccountOwner free of
    // any EF Core reference. Full rationale: docs/05-design-patterns.md.
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AccountOwner>(owner =>
        {
            owner.ToTable("AccountOwners");
            owner.HasKey(o => o.Id);
            owner.Property(o => o.FullName).IsRequired().HasMaxLength(200);
            owner.Property(o => o.SsnLast4).IsRequired().HasMaxLength(4).IsFixedLength();
        });

        modelBuilder.Entity<Account>(account =>
        {
            account.ToTable("Accounts");
            account.HasKey(a => a.Id);
            account.Property(a => a.InitialDepositAmount).HasColumnType("decimal(18,2)");

            // Stored as text, not an int, so the column is readable
            // directly in a query/audit without a lookup table.
            account.Property(a => a.Status).HasConversion<string>().HasMaxLength(20);

            account.HasOne(a => a.Owner)
                .WithOne()
                .HasForeignKey<Account>(a => a.AccountOwnerId)
                .IsRequired();
        });
    }
}
