using Ascenso.Plataforma.Domain.Identidad.Enums;

namespace Ascenso.Plataforma.Application.Identidad.Consultas.ListarUsuariosInternos;

public sealed record ListarUsuariosInternosQuery(
    EstadoUsuario? Estado = null,
    string? CodigoRol = null,
    Guid? ProgramaId = null,
    int Pagina = 1,
    int TamanoPagina = 20);
