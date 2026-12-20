namespace Ascenso.Plataforma.Application.Identidad.DTOs;

public sealed record AsignacionRolSolicitudDto(
    string CodigoRol,
    IReadOnlyCollection<Guid>? ProgramaIds = null);

public sealed record AsignacionRolDto(
    Guid Id,
    Guid RolId,
    string CodigoRol,
    string Alcance,
    Guid? ProgramaBecaId,
    DateTimeOffset FechaAsignacionUtc);

public sealed record UsuarioInternoResumenDto(
    Guid Id,
    string Nombres,
    string Apellidos,
    string EmailLogin,
    string TipoUsuario,
    string Estado,
    bool Requiere2FA,
    int Version,
    IReadOnlyList<string> RolesCodigos,
    IReadOnlyList<Guid> ProgramaIds);

public sealed record UsuarioInternoDto(
    Guid Id,
    Guid PersonaId,
    string Nombres,
    string Apellidos,
    string EmailLogin,
    string? TipoDocumento,
    string? NumeroDocumento,
    string? Telefono,
    string TipoUsuario,
    string Estado,
    bool Requiere2FA,
    string? KeycloakSubjectId,
    DateTimeOffset? UltimoAcceso,
    DateTimeOffset? FechaDesactivacionUtc,
    string? MotivoDesactivacion,
    int Version,
    DateTimeOffset FechaCreacion,
    DateTimeOffset FechaUltimaModificacion,
    IReadOnlyList<AsignacionRolDto> Asignaciones,
    IReadOnlyList<Guid> ProgramaIds);

public sealed record ListaPaginadaDto<T>(
    IReadOnlyList<T> Elementos,
    int Pagina,
    int TamanoPagina,
    int TotalRegistros,
    int TotalPaginas);
