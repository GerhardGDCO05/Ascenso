namespace Ascenso.Auditoria.Application.Consentimientos.Consultas;

/// <summary>
/// Consentimiento del becario tal como lo ve él mismo (HU-33A).
/// </summary>
public sealed record ConsentimientoDto(
    Guid Id,
    Guid BecaId,
    Guid DonanteId,
    string AlcanceConsentimiento,
    DateTimeOffset FechaConsentimiento,
    bool Vigente,
    DateTimeOffset? FechaRevocacion);
