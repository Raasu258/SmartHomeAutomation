using SmartHomeAutomation.Kitchen.Domain.Entities;

namespace SmartHomeAutomation.Kitchen.Tests.Domain;

public class JobTests
{
    private static readonly DateTime Due = new(2026, 10, 12, 18, 0, 0, DateTimeKind.Utc);
    private static readonly Guid Pasta = Guid.NewGuid();
    private static readonly Guid Salad = Guid.NewGuid();

    [Fact]
    public void Reschedule_NonUtc_Throws()
    {
        // Ohne UTC wüsste niemand, ob 18:00 Ortszeit oder Serverzeit gemeint ist.
        var job = new Job("Abendessen", Due);

        Assert.Throws<ArgumentException>(() => job.Reschedule(new DateTime(2026, 10, 12, 18, 0, 0, DateTimeKind.Local)));
        Assert.Throws<ArgumentException>(() => job.Reschedule(new DateTime(2026, 10, 12, 18, 0, 0, DateTimeKind.Unspecified)));
    }

    [Fact]
    public void AddRecipe_SameRecipeTwice_AddsServingsToOneItem()
    {
        var job = new Job("Abendessen", Due);

        var first = job.AddRecipe(Pasta, 2);
        var second = job.AddRecipe(Pasta, 3);

        Assert.Same(first, second);
        Assert.Equal(5, job.Items.Single().Servings);
    }

    [Fact]
    public void AddRecipe_ZeroServings_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new Job("Abendessen", Due).AddRecipe(Pasta, 0));

    [Fact]
    public void AddRecipe_NegativeServingsOnExistingItem_ThrowsAndKeepsServings()
    {
        var job = new Job("Abendessen", Due);
        job.AddRecipe(Pasta, 4);

        Assert.Throws<ArgumentOutOfRangeException>(() => job.AddRecipe(Pasta, -3));

        Assert.Equal(4, job.Items.Single().Servings);
    }

    [Fact]
    public void ReplaceItems_NegativeServings_ThrowsAndChangesNothing()
    {
        // (Pasta, 3) + (Pasta, -1) ergäbe in Summe 2 und würde ohne Prüfung durchgehen.
        var job = new Job("Abendessen", Due);
        job.AddRecipe(Salad, 2);

        Assert.Throws<ArgumentOutOfRangeException>(() => job.ReplaceItems([(Pasta, 3), (Pasta, -1)]));

        Assert.Equal([Salad], job.Items.Select(i => i.RecipeId));
    }

    [Fact]
    public void RemoveRecipe_ReturnsWhetherSomethingWasRemoved()
    {
        var job = new Job("Abendessen", Due);
        job.AddRecipe(Pasta, 2);

        Assert.True(job.RemoveRecipe(Pasta));
        Assert.False(job.RemoveRecipe(Pasta));
        Assert.Empty(job.Items);
    }

    [Fact]
    public void ReplaceItems_SumsDuplicates()
    {
        var job = new Job("Abendessen", Due);

        job.ReplaceItems([(Pasta, 2), (Pasta, 1), (Salad, 4)]);

        Assert.Equal(3, job.Items.Single(i => i.RecipeId == Pasta).Servings);
        Assert.Equal(4, job.Items.Single(i => i.RecipeId == Salad).Servings);
    }

    [Fact]
    public void ReplaceItems_KeepsExistingItem_InsteadOfRecreating()
    {
        // Wichtig für EF: Ein neues Item mit gleicher RecipeId würde mit dem Unique-Index (JobId, RecipeId) kollidieren.
        var job = new Job("Abendessen", Due);
        var pastaItem = job.AddRecipe(Pasta, 2);

        job.ReplaceItems([(Pasta, 6)]);

        Assert.Same(pastaItem, job.Items.Single());
        Assert.Equal(6, pastaItem.Servings);
    }

    [Fact]
    public void ReplaceItems_RemovesRecipesNotInList()
    {
        var job = new Job("Abendessen", Due);
        job.AddRecipe(Pasta, 2);
        job.AddRecipe(Salad, 2);

        job.ReplaceItems([(Salad, 2)]);

        Assert.Equal([Salad], job.Items.Select(i => i.RecipeId));
    }
}
