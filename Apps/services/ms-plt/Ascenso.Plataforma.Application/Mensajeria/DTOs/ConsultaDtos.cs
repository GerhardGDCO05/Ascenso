namespace Ascenso.Plataforma.Application.Mensajeria.DTOs;

public sealed record MensajeConsultaDto(
    Guid Id,
    Guid ConsultaId,
    Guid UsuarioRemitenteId,
    string RolRemitente,
    string Contenido,
    bool Leido,
    DateTimeOffset FechaEnvioUtc,
    DateTimeOffset? FechaLecturaUtc);

public sealed record ConsultaResumenDto(
    Guid Id,
    string TipoReferencia,
    Guid ReferenciaId,
    Guid? PostulacionId,
    Guid? BecaId,
    Guid ProgramaId,
    string Asunto,
    string Estado,
    Guid? CoordinadorAsignadoId,
    DateTimeOffset FechaUltimoMensajeUtc,
    DateTimeOffset FechaCreacionUtc,
    int Version);

public sealed record ConsultaDetalleDto(
    Guid Id,
    Guid UsuarioSolicitanteId,
    string TipoReferencia,
    Guid ReferenciaId,
    Guid? PostulacionId,
    Guid? BecaId,
    Guid ProgramaId,
    string Asunto,
    string Estado,
    Guid? CoordinadorAsignadoId,
    DateTimeOffset FechaUltimoMensajeUtc,
    DateTimeOffset FechaCreacionUtc,
    int Version,
    IReadOnlyList<MensajeConsultaDto> Mensajes);

public sealed record EstadoConsultaActualizadoDto(
    Guid ConsultaId,
    string EstadoAnterior,
    string EstadoActual,
    DateTimeOffset FechaActualizacionUtc,
    int Version);

public sealed record ResultadoSincronizacionMensajesDto(
    Guid ConsultaId,
    string EstadoActual,
    int Version,
    IReadOnlyList<MensajeConsultaDto> Mensajes);

public sealed record ConsultaBandejaEquipoDto(
    Guid Id,
    Guid UsuarioSolicitanteId,
    string? NombreSolicitante,
    string TipoReferencia,
    Guid ReferenciaId,
    Guid? PostulacionId,
    Guid? BecaId,
    Guid ProgramaId,
    string Asunto,
    string Estado,
    Guid? CoordinadorAsignadoId,
    DateTimeOffset FechaUltimoMensajeUtc,
    DateTimeOffset FechaCreacionUtc,
    Guid? UsuarioCierreId,
    DateTimeOffset? FechaCierreUtc,
    bool TieneNotaInternaCierre,
    string UrlEntidadAsociada,
    int Version);

public sealed record ConsultaDetalleEquipoDto(
    Guid Id,
    Guid UsuarioSolicitanteId,
    string? NombreSolicitante,
    string TipoReferencia,
    Guid ReferenciaId,
    Guid? PostulacionId,
    Guid? BecaId,
    Guid ProgramaId,
    string Asunto,
    string Estado,
    Guid? CoordinadorAsignadoId,
    DateTimeOffset FechaUltimoMensajeUtc,
    DateTimeOffset FechaCreacionUtc,
    Guid? UsuarioCierreId,
    DateTimeOffset? FechaCierreUtc,
    string? NotaInternaCierre,
    string UrlEntidadAsociada,
    int Version,
    IReadOnlyList<MensajeConsultaDto> Mensajes);
