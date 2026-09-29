using Microsoft.AspNetCore.Diagnostics;
using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Api.Infrastructure;

// Übersetzt den Fehlervertrag der Module in HTTP:
//   BadHttpRequestException   → dessen StatusCode (meist 400, z. B. kaputtes JSON)
//   ArgumentException        → 400 (ungültige Eingabe)
//   ConflictException         → 409 (Konflikt, z. B. Name schon vergeben, Rezept noch in Job)
// Alles andere bleibt unbehandelt und wird ein 500 – bewusst auch InvalidOperationException,
// denn die wirft z. B. EF Core bei echten Programmierfehlern.
internal sealed class DomainExceptionHandler(IProblemDetailsService problemDetails) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        var (status, title) = exception switch
        {
            // Kaputtes JSON, fehlender Body usw. Wird in Development als Exception geworfen.
            BadHttpRequestException bad => (bad.StatusCode, "Ungültiger Request"),
            ArgumentException => (StatusCodes.Status400BadRequest, "Ungültige Eingabe"),
            ConflictException => (StatusCodes.Status409Conflict, "Konflikt"),
            _ => (0, null)
        };

        if (status == 0)
            return false;

        context.Response.StatusCode = status;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            Exception = exception,
            ProblemDetails = { Status = status, Title = title, Detail = exception.Message }
        });
    }
}
