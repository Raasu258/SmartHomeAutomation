using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Kitchen.Contracts.Jobs;
using SmartHomeAutomation.Kitchen.Domain.Entities;
using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Kitchen.Tests.Domain;

public class JobStatusTests
{
    private static readonly Dictionary<JobStatus, Action<Job>> Changes = new()
    {
        [JobStatus.Running] = job => job.Start(),
        [JobStatus.Done] = job => job.Complete(),
        [JobStatus.Failed] = job => job.Fail(),
        [JobStatus.Cancelled] = job => job.Cancel(),
    };

    // Diese vier und keine anderen. Der Test probiert alle Kombinationen durch.
    private static readonly HashSet<(JobStatus, JobStatus)> Allowed =
    [
        (JobStatus.Pending, JobStatus.Running),
        (JobStatus.Pending, JobStatus.Cancelled),
        (JobStatus.Running, JobStatus.Done),
        (JobStatus.Running, JobStatus.Failed),
    ];

    public static TheoryData<JobStatus, JobStatus> AllCombinations()
    {
        var data = new TheoryData<JobStatus, JobStatus>();
        foreach (var from in Enum.GetValues<JobStatus>())
            foreach (var to in Changes.Keys)
                data.Add(from, to);
        return data;
    }

    [Theory]
    [MemberData(nameof(AllCombinations))]
    public void OnlyListedChanges_AreAllowed(JobStatus from, JobStatus to)
    {
        var job = JobIn(from);

        if (Allowed.Contains((from, to)))
        {
            Changes[to](job);
            Assert.Equal(to, job.Status);
        }
        else
        {
            Assert.Throws<ConflictException>(() => Changes[to](job));
            Assert.Equal(from, job.Status);
        }
    }

    [Theory]
    [InlineData(JobStatus.Running)]
    [InlineData(JobStatus.Done)]
    [InlineData(JobStatus.Failed)]
    [InlineData(JobStatus.Cancelled)]
    public void OnlyPendingJobs_CanBeChanged(JobStatus status)
    {
        var job = JobIn(status);

        Assert.Throws<ConflictException>(() => job.Rename("Neu"));
        Assert.Throws<ConflictException>(() => job.ChangeDescription("Neu"));
        Assert.Throws<ConflictException>(() => job.Reschedule(DateTime.UtcNow));
        Assert.Throws<ConflictException>(() => job.AddRecipe(Guid.NewGuid(), 1));
        Assert.Throws<ConflictException>(() => job.RemoveRecipe(Guid.NewGuid()));
        Assert.Throws<ConflictException>(() => job.ReplaceItems([]));
    }

    [Fact]
    public void OnlyRunningJobs_CannotBeDeleted()
    {
        Assert.Throws<ConflictException>(() => JobIn(JobStatus.Running).EnsureCanBeDeleted());
        JobIn(JobStatus.Pending).EnsureCanBeDeleted();
        JobIn(JobStatus.Done).EnsureCanBeDeleted();
    }

    [Theory]
    [InlineData(6, 150)]
    [InlineData(4, 100)]
    [InlineData(1, 25)]
    public void Recipe_ScalesIngredientsToServings(int servings, decimal expected)
    {
        var recipe = new Recipe("Pfannkuchen", "Test", servings: 4);
        recipe.AddIngredient(Guid.NewGuid(), 100, MeasuringUnit.Gram);

        Assert.Equal(expected, recipe.IngredientsFor(servings).Single().Amount);
    }

    private static Job JobIn(JobStatus status)
    {
        var job = new Job("Abendessen", DateTime.UtcNow);
        if (status is JobStatus.Running or JobStatus.Done or JobStatus.Failed)
            job.Start();
        if (status is JobStatus.Done or JobStatus.Failed or JobStatus.Cancelled)
            Changes[status](job);
        return job;
    }
}
