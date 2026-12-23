using Ascenso.Auditoria.Domain.Comun;

namespace Ascenso.Auditoria.Domain.Historial.Agregados;

/// <summary>
/// Constancia append-only de una consulta administrativa al historial de una persona
/// (HU-28B): quién consultó, con qué roles, cuándo y qué filtros usó.
/// </summary>
public sealed class RegistroAccesoConsulta : EntidadInmutable
{
    public const string RecursoHistorialBecario = "HISTORIAL_BECARIO";
    public const int LongitudMaximaRoles = 200;
    public const int LongitudMaximaFiltros = 500;

    // Constructor requerido por EF Core.
    private RegistroAccesoConsulta()
    {
        Recurso = string.Empty;
        RolesConsultor = string.Empty;
        Filtros = string.Empty;
    }

    private RegistroAccesoConsulta(
        Guid id,
        DateTimeOffset fecha,
        Guid consultorId,
        string recurso,
        string rolesConsultor,
        Guid? postulanteConsultadoId,
        string filtros)
        : base(id, fecha, consultorId, id)
    {
        Recurso = recurso;
        RolesConsultor = rolesConsultor;
        PostulanteConsultadoId = postulanteConsultadoId;
        Filtros = filtros;
    }

    public string Recurso { get; }

    public string RolesConsultor { get; }

    public Guid? PostulanteConsultadoId { get; }

    public string Filtros { get; }

    public static RegistroAccesoConsulta Registrar(
        Guid consultorId,
        IEnumerable<string> roles,
        Guid? postulanteConsultadoId,
        string filtros,
        DateTimeOffset fecha)
    {
        ArgumentNullException.ThrowIfNull(roles);

        var fechaUtc = fecha.ToUniversalTime();
        var rolesTexto = string.Join(',', roles.Where(rol => !string.IsNullOrWhiteSpace(rol)).Select(rol => rol.Trim()).Order());

        return new RegistroAccesoConsulta(
            UuidV7.Nuevo(fechaUtc),
            fechaUtc.AddTicks(-(fechaUtc.Ticks % TimeSpan.TicksPerMicrosecond)),
            consultorId,
            RecursoHistorialBecario,
            Recortar(rolesTexto, LongitudMaximaRoles),
            postulanteConsultadoId,
            Recortar(filtros ?? string.Empty, LongitudMaximaFiltros));
    }

    private static string Recortar(string valor, int longitudMaxima)
        => valor.Length <= longitudMaxima ? valor : valor[..longitudMaxima];
}
