namespace Ascenso.Plataforma.Application.Interfaces;

/// <summary>
/// Representa al usuario autenticado que ejecuta una operación de la aplicación.
/// </summary>
public interface IUsuarioActual
{
    bool EstaAutenticado { get; }

    Guid UsuarioId { get; }

    IReadOnlyCollection<string> Roles { get; }

    Guid? PostulanteId { get; }
}
