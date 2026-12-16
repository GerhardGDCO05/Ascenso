using Ascenso.Plataforma.Application.Identidad.DTOs;
using Ascenso.Plataforma.Domain.Identidad.Enums;

namespace Ascenso.Plataforma.Application.Identidad.Comandos.RegistrarUsuarioInterno;

public sealed record RegistrarUsuarioInternoCommand(
    string Nombres,
    string Apellidos,
    string Email,
    TipoUsuario TipoUsuario,
    bool Solicitar2FA,
    IReadOnlyCollection<AsignacionRolSolicitudDto> Asignaciones,
    string? TipoDocumento = null,
    string? NumeroDocumento = null,
    string? Telefono = null);
