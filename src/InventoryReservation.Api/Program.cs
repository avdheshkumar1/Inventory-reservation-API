using InventoryReservation.Application.Reservations;
using InventoryReservation.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddDbContextFactory<InventoryDbContext>(options =>
    options.UseSqlite(
        builder.Configuration.GetConnectionString("Inventory")
        ?? throw new InvalidOperationException(
            "The Inventory connection string is not configured.")));
builder.Services.AddScoped<IInventoryReservationStore, EfInventoryReservationStore>();
builder.Services.AddScoped<IInventoryReservationService, InventoryReservationService>();

var app = builder.Build();

await using (var scope = app.Services.CreateAsyncScope())
{
    var dbContextFactory = scope.ServiceProvider
        .GetRequiredService<IDbContextFactory<InventoryDbContext>>();
    await using var dbContext = await dbContextFactory.CreateDbContextAsync();
    await dbContext.Database.EnsureCreatedAsync();
}

app.MapControllers();
app.UseSwagger();
app.UseSwaggerUI();
app.Run();

public partial class Program
{
}
