using Microsoft.EntityFrameworkCore;
using SmartHomeAutomation.Kitchen.Domain.Entities;
using SmartHomeAutomation.Kitchen.Domain.Helper;

namespace SmartHomeAutomation.Kitchen.Data;

internal class KitchenDbContext(DbContextOptions<KitchenDbContext> options) : DbContext(options)
{
    public DbSet<Recipe> Recipes => Set<Recipe>();
    public DbSet<Ingredient> Ingredients => Set<Ingredient>();
    public DbSet<CookingStep> CookingSteps => Set<CookingStep>();
    public DbSet<Job> Jobs => Set<Job>();
    public DbSet<Allergen> Allergens => Set<Allergen>();
    public DbSet<MeasuringUnit> MeasuringUnits => Set<MeasuringUnit>();
    
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("kitchen");
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(KitchenDbContext).Assembly);
    }
    
    
    
    
    
}