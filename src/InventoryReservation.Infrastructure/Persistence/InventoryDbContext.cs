using InventoryReservation.Domain.Inventory;
using InventoryReservation.Domain.Reservations;
using Microsoft.EntityFrameworkCore;

namespace InventoryReservation.Infrastructure.Persistence;

public sealed class InventoryDbContext : DbContext
{
    public InventoryDbContext(DbContextOptions<InventoryDbContext> options)
        : base(options)
    {
    }

    public DbSet<InventoryItem> Inventory => Set<InventoryItem>();
    public DbSet<Reservation> Reservations => Set<Reservation>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<InventoryItem>(entity =>
        {
            entity.HasKey(item => item.Sku);
            entity.Property(item => item.Sku).HasMaxLength(128);
            entity.ToTable(table => table.HasCheckConstraint(
                "CK_Inventory_AvailableQuantity_NonNegative",
                "AvailableQuantity >= 0"));
        });

        modelBuilder.Entity<Reservation>(entity =>
        {
            entity.HasKey(reservation => reservation.IdempotencyKey);
            entity.Property(reservation => reservation.IdempotencyKey).HasMaxLength(256);
            entity.Property(reservation => reservation.Sku).HasMaxLength(128);
            entity.Property(reservation => reservation.Status).HasConversion<string>();
        });
    }
}
