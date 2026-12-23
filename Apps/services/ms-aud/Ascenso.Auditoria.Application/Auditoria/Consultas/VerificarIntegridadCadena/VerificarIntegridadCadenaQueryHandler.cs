using Ascenso.Auditoria.Application.Auditoria.Puertos;
using Ascenso.Auditoria.Domain.Auditoria.Servicios;

namespace Ascenso.Auditoria.Application.Auditoria.Consultas.VerificarIntegridadCadena;

/// <summary>
/// Lee la cadena por tramos ordenados por secuencia y delega la verificación en
/// <see cref="VerificadorCadenaAuditoria"/>.
/// </summary>
public sealed class VerificarIntegridadCadenaQueryHandler
{
    public const int TamanoTramo = 500;

    private readonly IRegistroAuditoriaLectura _lectura;
    private readonly TimeProvider _timeProvider;

    public VerificarIntegridadCadenaQueryHandler(IRegistroAuditoriaLectura lectura, TimeProvider timeProvider)
    {
        _lectura = lectura ?? throw new ArgumentNullException(nameof(lectura));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public async Task<ResultadoIntegridadCadenaDto> HandleAsync(
        VerificarIntegridadCadenaQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var verificador = new VerificadorCadenaAuditoria();
        var desde = 1L;

        while (true)
        {
            var tramo = await _lectura.ObtenerTramoAsync(desde, TamanoTramo, cancellationToken);
            if (tramo.Count == 0 || !verificador.VerificarTramo(tramo) || tramo.Count < TamanoTramo)
            {
                break;
            }

            desde = tramo[^1].Secuencia + 1;
        }

        return new ResultadoIntegridadCadenaDto(
            verificador.EsIntegra,
            verificador.RegistrosVerificados,
            verificador.SecuenciaComprometida,
            _timeProvider.GetUtcNow());
    }
}
