using Ascenso.Auditoria.Domain.Reportes.Enums;

namespace Ascenso.Auditoria.Domain.AuditoriaExterna.ObjetosValor;

/// <summary>
/// Hecho monetario de la proyección de reportería que entra al paquete de auditoría:
/// presupuesto asignado, aporte de donante o desembolso confirmado/revertido (HU-36B).
/// </summary>
public sealed record MovimientoFondo(
    Guid EventoOrigenId,
    string MicroservicioOrigen,
    TipoHechoReporte Tipo,
    DateTimeOffset FechaHecho,
    DateTimeOffset FechaRecepcion,
    Guid ProgramaBecaId,
    Guid PeriodoAcademicoId,
    Guid? UniversidadAliadaId,
    Guid? CarreraId,
    Guid? BecaId,
    Guid? DonanteId,
    decimal Monto,
    string Moneda)
{
    public bool EsDesembolso => Tipo is TipoHechoReporte.DesembolsoConfirmado or TipoHechoReporte.DesembolsoRevertido;

    /// <summary>Monto con signo: un desembolso revertido resta.</summary>
    public decimal MontoNeto => Tipo == TipoHechoReporte.DesembolsoRevertido ? -Monto : Monto;
}

/// <summary>
/// Beca activada dentro del alcance del paquete. El postulante se identifica por su UUID
/// interno; el paquete no incluye nombres, cédulas ni datos de contacto.
/// </summary>
public sealed record BecaNomina(
    Guid BecaId,
    Guid? PostulanteEstudianteId,
    Guid ProgramaBecaId,
    Guid PeriodoAcademicoId,
    Guid? UniversidadAliadaId,
    Guid? CarreraId,
    DateTimeOffset FechaActivacion,
    bool Finalizada);

/// <summary>
/// Datos leídos para una plantilla y su fecha de corte.
/// </summary>
public sealed record DatosPaqueteAuditoria(
    IReadOnlyList<MovimientoFondo> Movimientos,
    IReadOnlyList<BecaNomina> Becas);

/// <summary>
/// Totales de una moneda. <see cref="Neto"/> = confirmado − revertido.
/// </summary>
public sealed record TotalesMoneda(
    string Moneda,
    decimal PresupuestoAsignado,
    decimal AportesDonantes,
    decimal DesembolsadoConfirmado,
    decimal DesembolsadoRevertido)
{
    public decimal Neto => DesembolsadoConfirmado - DesembolsadoRevertido;
}

/// <summary>
/// Neto desembolsado a una beca en una moneda, para la nómina de becarios.
/// </summary>
public sealed record NetoBeca(Guid BecaId, string Moneda, decimal Neto);

/// <summary>
/// Resumen del paquete: totales por moneda, conteos y neto por beca. Es la referencia
/// contra la que se comprueban las sumas de los archivos generados.
/// </summary>
public sealed record ResumenPaqueteAuditoria(
    IReadOnlyList<TotalesMoneda> Totales,
    IReadOnlyList<NetoBeca> NetosPorBeca,
    int NumeroMovimientos,
    int NumeroDesembolsos,
    int NumeroBecarios,
    DateTimeOffset FechaCorte)
{
    /// <summary>Neto desembolsado por moneda, ordenado por código de moneda.</summary>
    public IReadOnlyDictionary<string, decimal> NetoPorMoneda()
        => Totales.ToDictionary(t => t.Moneda, t => t.Neto, StringComparer.Ordinal);

    /// <summary>Texto estable para guardar en la constancia, p. ej. <c>USD=1500.00;VES=20.00</c>.</summary>
    public string NetoPorMonedaTexto()
        => string.Join(';', Totales.Select(t => $"{t.Moneda}={t.Neto.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)}"));
}

/// <summary>
/// Sumas obtenidas al volver a leer los archivos generados del paquete.
/// </summary>
public sealed record SumasArchivosPaquete(
    IReadOnlyDictionary<string, decimal> NetoDesembolsosPorMoneda,
    int FilasDesembolsos,
    IReadOnlyDictionary<string, decimal>? NetoNominaPorMoneda);
