using SmartHomeAutomation.Inventory.Contracts.Stock;
using SmartHomeAutomation.Kitchen.Contracts.Jobs;

namespace SmartHomeAutomation.Kitchen.Application.Contracts;

public interface IJobService
{
    Task<JobDto> CreateAsync(CreateJobRequest request, CancellationToken ct = default);
    Task<JobDto?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<JobSummaryDto>> GetAllAsync(CancellationToken ct = default);
    Task<JobDto?> UpdateAsync(Guid id, UpdateJobRequest request, CancellationToken ct = default);
    Task<bool> DeleteAsync(Guid id, CancellationToken ct = default);

    // Statuswechsel. null = Job unbekannt, ConflictException = in diesem Status nicht erlaubt.
    // Start reserviert die Zutaten (ConflictException, wenn etwas fehlt), Complete bucht sie ab,
    // Fail bucht nur die Verluste ab und gibt den Rest frei. Cancel geht nur vor dem Start.
    // Complete und Fail gehen nicht, solange die Küche daran kocht (IKitchenRunner).
    Task<JobDto?> StartAsync(Guid id, CancellationToken ct = default);
    Task<JobDto?> CompleteAsync(Guid id, CancellationToken ct = default);
    Task<JobDto?> FailAsync(Guid id, FailJobRequest request, CancellationToken ct = default);
    Task<JobDto?> CancelAsync(Guid id, CancellationToken ct = default);

    // Was der Job gerade reserviert hat. Leer, wenn er nicht läuft. null = Job unbekannt.
    Task<IReadOnlyList<ProductAmount>?> GetReservedAsync(Guid id, CancellationToken ct = default);
}
