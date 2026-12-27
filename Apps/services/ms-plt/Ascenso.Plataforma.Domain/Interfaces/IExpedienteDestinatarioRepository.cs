using Ascenso.Plataforma.Domain.Comunicaciones.Entidades;
using Ascenso.Plataforma.Domain.Comunicaciones.Enums;

namespace Ascenso.Plataforma.Domain.Interfaces;

/// <summary>
/// Puerto de persistencia de la proyección que relaciona expedientes externos con su postulante titular (RF-29).
/// </summary>
public interface IExpedienteDestinatarioRepository
{
    Task<ExpedienteDestinatario?> ObtenerAsync(
        TipoExpedienteDestinatario tipoExpediente,
        Guid expedienteId,
        CancellationToken ct = default);

    Task AgregarAsync(ExpedienteDestinatario expediente, CancellationToken ct = default);
}
