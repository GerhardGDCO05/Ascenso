namespace Ascenso.Postulaciones.Application.IntegracionEventos;

/// <summary>
/// Puerto de lectura ligero para resolver el código de expediente (<c>CodigoPostulacion</c>)
/// sin exponer datos personales ni requerir la fila sembrada en flujos aislados de comité.
/// </summary>
public interface IConsultaCodigoExpedientePostulacion
{
    Task<string> ObtenerCodigoOAlternativoAsync(
        Guid postulacionId,
        CancellationToken cancellationToken = default);
}
