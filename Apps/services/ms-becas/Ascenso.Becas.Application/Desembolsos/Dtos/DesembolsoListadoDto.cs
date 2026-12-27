using Ascenso.Becas.Domain.Enums;

namespace Ascenso.Becas.Application.Desembolsos.Dtos;

/// <summary>
/// Proyección resumida de una cuota de desembolso para bandejas transversales paginadas.
/// </summary>
public sealed record DesembolsoListadoDto(
    Guid Id,
    Guid CalendarioId,
    Guid BecaId,
    string CodigoBeca,
    Guid PostulanteEstudianteId,
    string NumeroDocumentoEstudiante,
    Guid ProgramaBecaId,
    string? NombrePrograma,
    Guid PeriodoAcademicoId,
    int NumeroCuota,
    int TotalCuotasCalendario,
    decimal MontoProgramado,
    decimal? MontoEjecutado,
    DateOnly FechaProgramada,
    DateOnly? FechaEjecucionEfectiva,
    string Destinatario,
    string? MetodoPago,
    string? ReferenciaBancaria,
    string? NombreBanco,
    string Estado,
    bool EsVigente,
    Guid? DesembolsoOrigenReintentoId,
    string? ObservacionIncidenciaBancaria,
    Guid? IncidenciaAbiertaId);

/// <summary>
/// Metadatos seguros de una cuenta de pago registrada para una beca.
/// Nunca expone el número de cuenta completo en claro ni el ciphertext AES-GCM.
/// </summary>
public sealed record DatosPagoResumenDto(
    Guid DatosPagoBecarioId,
    Guid BecaId,
    string NombreBanco,
    string CodigoBanco,
    string TipoCuenta,
    string DocumentoTitular,
    string Estado,
    DateTimeOffset FechaRegistro);

/// <summary>
/// Criterios de filtrado y alcance para el listado paginado de desembolsos.
/// </summary>
public sealed record FiltroListadoDesembolsos(
    string? Busqueda,
    EstadoDesembolso? Estado,
    Guid? ProgramaBecaId,
    Guid? PeriodoAcademicoId,
    Guid? BecaId,
    IReadOnlyCollection<Guid>? ProgramasPermitidos,
    int Pagina,
    int TamanoPagina);
