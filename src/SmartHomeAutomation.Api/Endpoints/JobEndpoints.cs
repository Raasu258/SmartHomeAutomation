using Microsoft.AspNetCore.Http.HttpResults;
using SmartHomeAutomation.Inventory.Contracts.Stock;
using SmartHomeAutomation.Kitchen.Application.Contracts;
using SmartHomeAutomation.Kitchen.Contracts.Jobs;
using SmartHomeAutomation.Kitchen.Contracts.Recipes;
using SmartHomeAutomation.Kitchen.Contracts.Runs;

namespace SmartHomeAutomation.Api.Endpoints;

internal static class JobEndpoints
{
    private const string GetJobById = nameof(GetJobById);

    public static IEndpointRouteBuilder MapJobEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/kitchen/jobs").WithTags("Kitchen: Jobs");

        group.MapGet("/", GetAll);
        group.MapGet("/{id:guid}", GetById).WithName(GetJobById);
        group.MapPost("/", Create);
        group.MapPut("/{id:guid}", Update);
        group.MapDelete("/{id:guid}", Delete);

        // Statuswechsel sind eigene Endpunkte statt "PUT status": Jeder macht etwas anderes mit dem Bestand.
        group.MapPost("/{id:guid}/start", Start);
        group.MapPost("/{id:guid}/complete", Complete);
        group.MapPost("/{id:guid}/fail", Fail);
        group.MapPost("/{id:guid}/cancel", Cancel);

        group.MapGet("/{id:guid}/availability", GetAvailability);
        group.MapGet("/{id:guid}/reserved", GetReserved);
        group.MapGet("/{id:guid}/plan", GetPlan);

        return app;
    }

    private static async Task<Ok<IReadOnlyList<JobSummaryDto>>> GetAll(IJobService service, CancellationToken ct) =>
        TypedResults.Ok(await service.GetAllAsync(ct));

    private static async Task<Results<Ok<JobDto>, NotFound>> GetById(
        Guid id, IJobService service, CancellationToken ct) =>
        await service.GetByIdAsync(id, ct) is { } job ? TypedResults.Ok(job) : TypedResults.NotFound();

    private static async Task<CreatedAtRoute<JobDto>> Create(
        CreateJobRequest request, IJobService service, CancellationToken ct)
    {
        var job = await service.CreateAsync(request, ct);
        return TypedResults.CreatedAtRoute(job, GetJobById, new { id = job.Id });
    }

    private static async Task<Results<Ok<JobDto>, NotFound>> Update(
        Guid id, UpdateJobRequest request, IJobService service, CancellationToken ct) =>
        await service.UpdateAsync(id, request, ct) is { } job ? TypedResults.Ok(job) : TypedResults.NotFound();

    private static async Task<Results<NoContent, NotFound>> Delete(
        Guid id, IJobService service, CancellationToken ct) =>
        await service.DeleteAsync(id, ct) ? TypedResults.NoContent() : TypedResults.NotFound();

    private static async Task<Results<Ok<JobDto>, NotFound>> Start(Guid id, IJobService service, CancellationToken ct) =>
        OkOrNotFound(await service.StartAsync(id, ct));

    private static async Task<Results<Ok<JobDto>, NotFound>> Complete(Guid id, IJobService service, CancellationToken ct) =>
        OkOrNotFound(await service.CompleteAsync(id, ct));

    private static async Task<Results<Ok<JobDto>, NotFound>> Fail(
        Guid id, FailJobRequest request, IJobService service, CancellationToken ct) =>
        OkOrNotFound(await service.FailAsync(id, request, ct));

    private static async Task<Results<Ok<JobDto>, NotFound>> Cancel(Guid id, IJobService service, CancellationToken ct) =>
        OkOrNotFound(await service.CancelAsync(id, ct));

    private static async Task<Results<Ok<IReadOnlyList<IngredientAvailabilityDto>>, NotFound>> GetAvailability(
        Guid id, IAvailabilityService service, CancellationToken ct) =>
        await service.GetForJobAsync(id, ct) is { } list ? TypedResults.Ok(list) : TypedResults.NotFound();

    private static async Task<Results<Ok<IReadOnlyList<ProductAmount>>, NotFound>> GetReserved(
        Guid id, IJobService service, CancellationToken ct) =>
        await service.GetReservedAsync(id, ct) is { } list ? TypedResults.Ok(list) : TypedResults.NotFound();

    // Die Checkliste: was die Küche tun wird, was von Hand zu tun ist und wie weit sie ist.
    private static async Task<Results<Ok<JobPlanDto>, NotFound>> GetPlan(Guid id, IJobPlanService service, CancellationToken ct) =>
        await service.GetAsync(id, ct) is { } plan ? TypedResults.Ok(plan) : TypedResults.NotFound();

    private static Results<Ok<JobDto>, NotFound> OkOrNotFound(JobDto? job) =>
        job is not null ? TypedResults.Ok(job) : TypedResults.NotFound();
}
