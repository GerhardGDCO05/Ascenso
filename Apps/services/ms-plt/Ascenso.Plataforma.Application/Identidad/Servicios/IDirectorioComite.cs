namespace Ascenso.Plataforma.Application.Identidad.Servicios;

public sealed record PersonaComiteDto(Guid SubjectId, string Nombre, string Usuario, string? Correo, bool EsEvaluador);

public interface IDirectorioComite
{
    Task<IReadOnlyList<PersonaComiteDto>> ConsultarAsync(Guid programaId, string? documento, CancellationToken ct);
}
