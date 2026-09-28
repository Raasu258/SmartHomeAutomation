using Microsoft.AspNetCore.Http.HttpResults;
using SmartHomeAutomation.Kitchen.Application.Contracts;
using SmartHomeAutomation.Kitchen.Application.Contracts.Jobs;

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
}
