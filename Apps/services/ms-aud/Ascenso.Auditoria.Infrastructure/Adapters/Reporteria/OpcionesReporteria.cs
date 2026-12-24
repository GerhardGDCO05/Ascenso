namespace Ascenso.Auditoria.Infrastructure.Adapters.Reporteria;

/// <summary>
/// Parámetros que aíslan la reportería institucional de las operaciones diarias (HU-34B).
/// Se leen de la sección <c>Reporteria</c> y de <c>ConnectionStrings:AuditoriaReportes</c>.
/// </summary>
public sealed record OpcionesReporteria
{
    /// <summary>
    /// Conexión exclusiva de reportería (por ejemplo, una réplica de solo lectura).
    /// Si no se indica, se usa la conexión principal con un pool propio.
    /// </summary>
    public string? CadenaConexionLectura { get; init; }

    /// <summary>Tiempo máximo de cada consulta del panel en PostgreSQL.</summary>
    public int TiempoMaximoConsultaSegundos { get; init; } = 30;

    /// <summary>Tiempo durante el que se reutiliza un corte ya calculado.</summary>
    public int VigenciaCorteSegundos { get; init; } = 300;

    /// <summary>Cada cuánto se recalcula en segundo plano el corte global.</summary>
    public int IntervaloActualizacionSegundos { get; init; } = 300;

    /// <summary>Consultas de reportería que pueden ejecutarse a la vez.</summary>
    public int ConsultasSimultaneasMaximas { get; init; } = 2;

    /// <summary>Cortes filtrados que se guardan en memoria como máximo.</summary>
    public int MaximoCortesEnMemoria { get; init; } = 256;

    /// <summary>Activa el recálculo periódico del corte global.</summary>
    public bool ActualizacionHabilitada { get; init; } = true;

    /// <summary>
    /// Comprueba que todos los valores numéricos sean positivos.
    /// </summary>
    public void Validar()
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(TiempoMaximoConsultaSegundos);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(VigenciaCorteSegundos);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(IntervaloActualizacionSegundos);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(ConsultasSimultaneasMaximas);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(MaximoCortesEnMemoria);
    }
}
