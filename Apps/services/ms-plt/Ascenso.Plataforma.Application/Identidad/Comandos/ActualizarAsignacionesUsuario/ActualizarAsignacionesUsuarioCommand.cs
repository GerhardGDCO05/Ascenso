using Ascenso.Plataforma.Application.Identidad.DTOs;

namespace Ascenso.Plataforma.Application.Identidad.Comandos.ActualizarAsignacionesUsuario;

public sealed record ActualizarAsignacionesUsuarioCommand(
    Guid UsuarioId,
    bool Solicitar2FA,
    IReadOnlyCollection<AsignacionRolSolicitudDto> Asignaciones,
    int? VersionEsperada = null);
