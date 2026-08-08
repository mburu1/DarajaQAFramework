using DarajaSandbox.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace DarajaSandbox.Api.Data;

public class SandboxDbContext(DbContextOptions<SandboxDbContext> options) : DbContext(options)
{
    public DbSet<StkPushRequest> StkPushRequests => Set<StkPushRequest>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<StkPushRequest>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.CheckoutRequestId).IsUnique();
            e.Property(x => x.Amount).HasColumnType("decimal(18,2)");
            e.Property(x => x.Status).HasConversion<string>();
        });
    }
}