using Ascenso.Plataforma.Domain.Mensajeria.Agregados;
using Ascenso.Plataforma.Domain.Mensajeria.Entidades;
using Ascenso.Plataforma.Domain.Mensajeria.Enums;

namespace Ascenso.Plataforma.Domain.Interfaces;

/// <summary>
/// Puerto saliente de persistencia para el agregado <see cref="Consulta"/> y sus mensajes inmutables.
/// </summary>
public interface IConsultaRepository
{
    Task<Consulta?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default);

    Task<Consulta?> ObtenerPorIdConMensajesAsync(Guid id, int limiteMensajes, CancellationToken ct = default);

    Task<(IReadOnlyList<Consulta> Elementos, int Total)> ListarPorSolicitanteAsync(
        Guid usuarioSolicitanteId,
        EstadoConsulta? estado,
        TipoReferenciaConsulta? tipoReferencia,
        int pagina,
        int tamanoPagina,
        CancellationToken ct = default);

    Task<(IReadOnlyList<Consulta> Elementos, int Total)> ListarBandejaEquipoAsync(
        IReadOnlyCollection<TipoReferenciaConsulta> tiposPermitidos,
        IReadOnlyCollection<Guid>? programaIdsPermitidos,
        EstadoConsulta? estado,
        Guid? programaIdFiltro,
        int pagina,
        int tamanoPagina,
        CancellationToken ct = default);

    Task<IReadOnlyDictionary<Guid, string>> ObtenerNombresSolicitantesAsync(
        IReadOnlyCollection<Guid> usuarioIds,
        CancellationToken ct = default);

    Task<IReadOnlyList<MensajeConsulta>> ObtenerMensajesSincronizacionAsync(
        Guid consultaId,
        DateTimeOffset? despuesDeFechaUtc,
        Guid? despuesDeMensajeId,
        int limite,
        CancellationToken ct = default);

    Task<bool> ExisteMensajeEnConsultaAsync(
        Guid consultaId,
        Guid mensajeId,
        CancellationToken ct = default);

    Task AgregarAsync(Consulta consulta, CancellationToken ct = default);

    Task AgregarMensajeAsync(MensajeConsulta mensaje, CancellationToken ct = default);
}
