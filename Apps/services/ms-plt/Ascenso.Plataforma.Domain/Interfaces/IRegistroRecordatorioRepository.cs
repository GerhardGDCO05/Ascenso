using Ascenso.Plataforma.Domain.Comunicaciones.Entidades;
using Ascenso.Plataforma.Domain.Comunicaciones.Enums;

namespace Ascenso.Plataforma.Domain.Interfaces;

/// <summary>
/// Puerto de persistencia para la huella inmutable de idempotencia de recordatorios (RN-PLT-06).
/// </summary>
public interface IRegistroRecordatorioRepository
{
    Task<bool> ExisteAsync(
        TipoPlazoVencimiento tipoPlazo,
        Guid referenciaId,
        Guid usuarioDestinatarioId,
        int diasAnticipacion,
        CancellationToken ct = default);

    Task AgregarAsync(RegistroRecordatorio registro, CancellationToken ct = default);
}
