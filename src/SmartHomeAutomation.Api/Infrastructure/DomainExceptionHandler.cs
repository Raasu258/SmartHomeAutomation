using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;
using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Api.Infrastructure;

// Übersetzt den Fehlervertrag der Module in HTTP:
//   BadHttpRequestException   → dessen StatusCode (meist 400, z. B. kaputtes JSON)
//   ArgumentException        → 400 (ungültige Eingabe)
//   ConflictException         → 409 (Konflikt, z. B. Name schon vergeben, Rezept noch in Job)
//   DbUpdateConcurrencyException → 409 (jemand anderes hat denselben Datensatz gleichzeitig geändert)
// Alles andere bleibt unbehandelt und wird ein 500 – bewusst auch InvalidOperationException,
// denn die wirft z. B. EF Core bei echten Programmierfehlern.
internal sealed class DomainExceptionHandler(IProblemDetailsService problemDetails) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        var (status, title) = exception switch
        {
            // Kaputtes JSON, fehlender Body usw. Wird in Development als Exception geworfen.
            BadHttpRequestException bad => (bad.StatusCode, T("Ungültiger Request")),
            ArgumentException => (StatusCodes.Status400BadRequest, T("Ungültige Eingabe")),
            ConflictException => (StatusCodes.Status409Conflict, T("Konflikt")),
            DbUpdateConcurrencyException => (StatusCodes.Status409Conflict, T("Konflikt")),
            _ => (0, null)
        };

        if (status == 0)
            return false;

        // Die Meldung von EF ist englisch und technisch.
        var detail = exception is DbUpdateConcurrencyException
            ? T("Das wurde gerade auf einem anderen Gerät geändert. Bitte neu laden.")
            : exception.Message;

        context.Response.StatusCode = status;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            Exception = exception,
            ProblemDetails = { Status = status, Title = title, Detail = detail }
        });
    }
}
