using Ascenso.Auditoria.Domain.AuditoriaExterna.ObjetosValor;
using Ascenso.Auditoria.Domain.Excepciones;

namespace Ascenso.Auditoria.Domain.AuditoriaExterna.Servicios;

/// <summary>
/// Calcula el resumen del paquete de auditoría y comprueba que las sumas de los archivos
/// generados coincidan con él antes de entregarlo (HU-36B).
/// </summary>
public static class ConsolidadorPaqueteAuditoria
{
    public static ResumenPaqueteAuditoria Resumir(DatosPaqueteAuditoria datos, DateTimeOffset fechaCorte)
    {
        ArgumentNullException.ThrowIfNull(datos);

        var totales = datos.Movimientos
            .GroupBy(m => m.Moneda, StringComparer.Ordinal)
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => new TotalesMoneda(
                g.Key,
                g.Where(m => m.Tipo == Reportes.Enums.TipoHechoReporte.PresupuestoAsignado).Sum(m => m.Monto),
                g.Where(m => m.Tipo == Reportes.Enums.TipoHechoReporte.FondoDonanteAsignado).Sum(m => m.Monto),
                g.Where(m => m.Tipo == Reportes.Enums.TipoHechoReporte.DesembolsoConfirmado).Sum(m => m.Monto),
                g.Where(m => m.Tipo == Reportes.Enums.TipoHechoReporte.DesembolsoRevertido).Sum(m => m.Monto)))
            .ToList();

        var netosPorBeca = datos.Movimientos
            .Where(m => m.EsDesembolso && m.BecaId is not null)
            .GroupBy(m => (BecaId: m.BecaId!.Value, m.Moneda))
            .OrderBy(g => g.Key.BecaId)
            .ThenBy(g => g.Key.Moneda, StringComparer.Ordinal)
            .Select(g => new NetoBeca(g.Key.BecaId, g.Key.Moneda, g.Sum(m => m.MontoNeto)))
            .ToList();

        return new ResumenPaqueteAuditoria(
            totales,
            netosPorBeca,
            datos.Movimientos.Count,
            datos.Movimientos.Count(m => m.EsDesembolso),
            datos.Becas.Select(b => b.BecaId).Distinct().Count(),
            fechaCorte);
    }

    /// <summary>
    /// Exige que el detalle de desembolsos sume exactamente el neto del resumen en cada
    /// moneda, con el mismo número de filas, y que la nómina (si se incluyó) no reparta
    /// más de lo desembolsado. Si algo no cuadra el paquete no se entrega.
    /// </summary>
    public static void ExigirSumasCuadradas(ResumenPaqueteAuditoria resumen, SumasArchivosPaquete sumas)
    {
        ArgumentNullException.ThrowIfNull(resumen);
        ArgumentNullException.ThrowIfNull(sumas);

        var esperado = resumen.NetoPorMoneda();
        if (sumas.FilasDesembolsos != resumen.NumeroDesembolsos)
        {
            throw new SumatoriaDesembolsosNoCuadraException(
                $"el detalle tiene {sumas.FilasDesembolsos} desembolsos y el resumen {resumen.NumeroDesembolsos}");
        }

        foreach (var moneda in esperado.Keys.Union(sumas.NetoDesembolsosPorMoneda.Keys, StringComparer.Ordinal))
        {
            var enResumen = esperado.GetValueOrDefault(moneda);
            var enDetalle = sumas.NetoDesembolsosPorMoneda.GetValueOrDefault(moneda);
            if (enResumen != enDetalle)
            {
                throw new SumatoriaDesembolsosNoCuadraException(
                    $"en {moneda} el detalle suma {enDetalle} y el resumen {enResumen}");
            }
        }

        if (sumas.NetoNominaPorMoneda is null)
        {
            return;
        }

        var nominaEsperada = resumen.NetosPorBeca
            .GroupBy(n => n.Moneda, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Sum(n => n.Neto), StringComparer.Ordinal);
        foreach (var moneda in nominaEsperada.Keys.Union(sumas.NetoNominaPorMoneda.Keys, StringComparer.Ordinal))
        {
            var enNomina = sumas.NetoNominaPorMoneda.GetValueOrDefault(moneda);
            if (enNomina != nominaEsperada.GetValueOrDefault(moneda) || enNomina > esperado.GetValueOrDefault(moneda))
            {
                throw new SumatoriaDesembolsosNoCuadraException(
                    $"en {moneda} la nómina suma {enNomina} y no coincide con los desembolsos por beca");
            }
        }
    }
}
