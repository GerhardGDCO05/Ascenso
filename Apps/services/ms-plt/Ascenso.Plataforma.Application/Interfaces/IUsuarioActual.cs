namespace Ascenso.Plataforma.Application.Interfaces;

/// <summary>
/// Representa al usuario autenticado que ejecuta una operación de la aplicación.
/// </summary>
public interface IUsuarioActual
{
    bool EstaAutenticado { get; }

    Guid UsuarioId { get; }

    string? SujetoIdentidad => UsuarioId != Guid.Empty ? UsuarioId.ToString() : null;

    IReadOnlyCollection<string> Roles { get; }

    IReadOnlyCollection<string> Permisos { get; }

    IReadOnlyCollection<Guid> ProgramaIds { get; }

    Guid? PostulanteId { get; }

    string? NombreAuditoria => null;

    string? CorreoElectronico => null;
}
