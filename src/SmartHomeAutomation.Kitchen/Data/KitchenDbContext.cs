using Microsoft.EntityFrameworkCore;
using SmartHomeAutomation.Kitchen.Domain.Entities;
using SmartHomeAutomation.SharedKernel.Images;

namespace SmartHomeAutomation.Kitchen.Data;

internal sealed class KitchenDbContext(DbContextOptions<KitchenDbContext> options) : DbContext(options)
{
    public const string Schema = "kitchen";

    public DbSet<Recipe> Recipes => Set<Recipe>();
    public DbSet<Ingredient> Ingredients => Set<Ingredient>();
    public DbSet<CookingStep> CookingSteps => Set<CookingStep>();
    public DbSet<MachineRecipe> MachineRecipes => Set<MachineRecipe>();
    public DbSet<Job> Jobs => Set<Job>();
    public DbSet<ShoppingItem> ShoppingItems => Set<ShoppingItem>();
    public DbSet<Station> Stations => Set<Station>();
    public DbSet<StoredItem> StoredItems => Set<StoredItem>();
    public DbSet<Vessel> Vessels => Set<Vessel>();
    public DbSet<Wire> Wires => Set<Wire>();
    public DbSet<StoredImage> Images => Set<StoredImage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(KitchenDbContext).Assembly);
    }
}
