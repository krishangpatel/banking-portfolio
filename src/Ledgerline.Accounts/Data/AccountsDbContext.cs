using Ledgerline.Accounts.Entities;
using Microsoft.EntityFrameworkCore;

namespace Ledgerline.Accounts.Data;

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
            //
            // Concurrency token: an UPDATE also checks the status is still the
            // one that was read, so two verification workers can't overwrite
            // each other's answer. The loser gets DbUpdateConcurrencyException.
            account.Property(a => a.Status)
                .HasConversion<string>()
                .HasMaxLength(20)
                .IsConcurrencyToken();

            // Restrict, not EF's default Cascade for a required relationship:
            // deleting an owner must never silently delete their account.
            // Bank records have to be kept, so the database refuses instead.
            account.HasOne(a => a.Owner)
                .WithOne()
                .HasForeignKey<Account>(a => a.AccountOwnerId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
