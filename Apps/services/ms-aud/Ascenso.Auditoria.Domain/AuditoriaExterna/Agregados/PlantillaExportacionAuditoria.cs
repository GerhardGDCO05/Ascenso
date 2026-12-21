using Ascenso.Auditoria.Domain.Comun;
using Ascenso.Auditoria.Domain.Excepciones;
using Ascenso.Auditoria.Domain.Reportes.Enums;

namespace Ascenso.Auditoria.Domain.AuditoriaExterna.Agregados;

/// <summary>
/// Parámetros guardados para generar paquetes de información para entes reguladores o
/// auditorías externas sobre el uso de los fondos (RF-36, HU-36A): periodos, programas,
/// donantes y universidades a incluir, qué contenidos lleva el paquete y el formato del
/// resumen. Una lista vacía de programas, donantes o universidades significa "todos".
/// </summary>
public sealed class PlantillaExportacionAuditoria : AggregateRoot
{
    public const int LongitudMaximaNombre = 120;
    public const int MaximoElementosPorFiltro = 100;

    // Constructor requerido por EF Core.
    private PlantillaExportacionAuditoria()
    {
        NombrePlantilla = string.Empty;
        PeriodosAcademicosIds = [];
        ProgramasIds = [];
        DonantesIds = [];
        UniversidadesIds = [];
    }

    private PlantillaExportacionAuditoria(Guid id, DateTimeOffset fecha, Guid usuarioId)
        : base(id, fecha, usuarioId)
    {
        NombrePlantilla = string.Empty;
        PeriodosAcademicosIds = [];
        ProgramasIds = [];
        DonantesIds = [];
        UniversidadesIds = [];
        Activa = true;
    }

    public string NombrePlantilla { get; private set; }

    public Guid[] PeriodosAcademicosIds { get; private set; }

    public Guid[] ProgramasIds { get; private set; }

    public Guid[] DonantesIds { get; private set; }

    public Guid[] UniversidadesIds { get; private set; }

    public bool IncluirResumenFondosDesembolsados { get; private set; }

    public bool IncluirNominasBecarios { get; private set; }

    public bool IncluirRespaldosContables { get; private set; }

    /// <summary>Formato del resumen legible (PDF o Excel); los datos siempre van también en CSV.</summary>
    public FormatoExportacion FormatoPreferido { get; private set; }

    public bool Activa { get; private set; }

    public static PlantillaExportacionAuditoria Crear(ParametrosExportacion parametros, Guid usuarioId, DateTimeOffset fecha)
    {
        ArgumentNullException.ThrowIfNull(parametros);

        var momento = Truncar(fecha.ToUniversalTime());
        var plantilla = new PlantillaExportacionAuditoria(UuidV7.Nuevo(momento), momento, usuarioId);
        plantilla.Aplicar(parametros);
        return plantilla;
    }

    public void Actualizar(ParametrosExportacion parametros, Guid usuarioId, DateTimeOffset fecha)
    {
        ArgumentNullException.ThrowIfNull(parametros);
        ExigirActiva();

        Aplicar(parametros);
        ActualizarAuditoria(usuarioId, Truncar(fecha.ToUniversalTime()));
    }

    /// <summary>
    /// Retira la plantilla. Se conserva para la trazabilidad de los paquetes ya generados.
    /// </summary>
    public void Desactivar(Guid usuarioId, DateTimeOffset fecha)
    {
        ExigirActiva();

        Activa = false;
        ActualizarAuditoria(usuarioId, Truncar(fecha.ToUniversalTime()));
    }

    public void ExigirActiva()
    {
        if (!Activa)
        {
            throw new PlantillaExportacionInactivaException(Id);
        }
    }

    private void Aplicar(ParametrosExportacion parametros)
    {
        var nombre = parametros.NombrePlantilla?.Trim();
        Exigir(!string.IsNullOrWhiteSpace(nombre), "nombrePlantilla", "es obligatorio");
        Exigir(nombre!.Length <= LongitudMaximaNombre, "nombrePlantilla", $"no puede superar {LongitudMaximaNombre} caracteres");

        var periodos = Normalizar(parametros.PeriodosAcademicosIds, "periodosAcademicosIds");
        Exigir(periodos.Length > 0, "periodosAcademicosIds", "debe incluir al menos un periodo académico");
        Exigir(
            parametros.IncluirResumenFondosDesembolsados || parametros.IncluirNominasBecarios || parametros.IncluirRespaldosContables,
            "contenido",
            "debe incluir al menos el resumen de fondos, la nómina de becarios o los respaldos contables");
        Exigir(Enum.IsDefined(parametros.FormatoPreferido), "formatoPreferido", "debe ser PDF o XLSX");

        NombrePlantilla = nombre;
        PeriodosAcademicosIds = periodos;
        ProgramasIds = Normalizar(parametros.ProgramasIds, "programasIds");
        DonantesIds = Normalizar(parametros.DonantesIds, "donantesIds");
        UniversidadesIds = Normalizar(parametros.UniversidadesIds, "universidadesIds");
        IncluirResumenFondosDesembolsados = parametros.IncluirResumenFondosDesembolsados;
        IncluirNominasBecarios = parametros.IncluirNominasBecarios;
        IncluirRespaldosContables = parametros.IncluirRespaldosContables;
        FormatoPreferido = parametros.FormatoPreferido;
    }

    private static Guid[] Normalizar(IEnumerable<Guid>? ids, string campo)
    {
        var lista = (ids ?? []).ToList();
        Exigir(lista.TrueForAll(id => id != Guid.Empty), campo, "no puede contener identificadores vacíos");
        var distintos = lista.Distinct().Order().ToArray();
        Exigir(distintos.Length <= MaximoElementosPorFiltro, campo, $"no puede tener más de {MaximoElementosPorFiltro} elementos");
        return distintos;
    }

    private static void Exigir(bool condicion, string campo, string motivo)
    {
        if (!condicion)
        {
            throw new PlantillaExportacionInvalidaException(campo, motivo);
        }
    }

    private static DateTimeOffset Truncar(DateTimeOffset fecha)
        => fecha.AddTicks(-(fecha.Ticks % TimeSpan.TicksPerMicrosecond));
}

/// <summary>
/// Parámetros de una exportación para auditoría externa.
/// </summary>
public sealed record ParametrosExportacion(
    string? NombrePlantilla,
    IReadOnlyList<Guid>? PeriodosAcademicosIds,
    IReadOnlyList<Guid>? ProgramasIds,
    IReadOnlyList<Guid>? DonantesIds,
    IReadOnlyList<Guid>? UniversidadesIds,
    bool IncluirResumenFondosDesembolsados,
    bool IncluirNominasBecarios,
    bool IncluirRespaldosContables,
    FormatoExportacion FormatoPreferido);
