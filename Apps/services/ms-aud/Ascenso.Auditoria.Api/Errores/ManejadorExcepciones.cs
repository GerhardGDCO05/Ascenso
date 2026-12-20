using Ascenso.Auditoria.Application.Comun;
using Ascenso.Auditoria.Domain.Excepciones;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Auditoria.Api.Errores;

/// <summary>
/// Traduce las excepciones de dominio y de consulta a <see cref="ProblemDetails"/>.
/// </summary>
public sealed class ManejadorExcepciones : IExceptionHandler
{
    private readonly IProblemDetailsService _problemDetails;

    public ManejadorExcepciones(IProblemDetailsService problemDetails)
    {
        _problemDetails = problemDetails ?? throw new ArgumentNullException(nameof(problemDetails));
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(httpContext);

        var (estado, codigo) = exception switch
        {
            ConsultaInvalidaException => (StatusCodes.Status400BadRequest, ConsultaInvalidaException.CodigoError),
            DomainException dominio => (dominio.EstadoHttp, dominio.Codigo),
            _ => (0, string.Empty)
        };

        if (estado == 0)
        {
            return false;
        }

        httpContext.Response.StatusCode = estado;
        var detalle = new ProblemDetails
        {
            Status = estado,
            Title = codigo,
            Detail = exception.Message
        };
        detalle.Extensions["codigo"] = codigo;

        return await _problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = detalle,
            Exception = exception
        });
    }
}
