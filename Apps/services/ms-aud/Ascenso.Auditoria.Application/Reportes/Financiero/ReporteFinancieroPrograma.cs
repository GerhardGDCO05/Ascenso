using System.Security.Cryptography;
using Ascenso.Auditoria.Domain.Reportes.Financiero;

namespace Ascenso.Auditoria.Application.Reportes.Financiero;

public sealed record ReporteFinancieroPrograma(CorteFinanciero Corte, decimal LiberadoRevocadas);

public interface IRegistroFinanciero
{
    Task RegistrarAsync(CorteFinanciero corte, CancellationToken cancelacion);
    Task<ReporteFinancieroPrograma?> ConsultarAsync(Guid programaId, CancellationToken cancelacion);
    Task GuardarExportacionAsync(ExportacionFinanciera exportacion, CancellationToken cancelacion);
}

public interface IGeneradorFinanciero
{
    byte[] Generar(ReporteFinancieroPrograma reporte);
}

public sealed class ReporteFinancieroHandler(IRegistroFinanciero registro, IGeneradorFinanciero generador, TimeProvider reloj)
{
    public Task ProyectarAsync(CorteFinanciero corte, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(corte);
        corte.Validar();
        return registro.RegistrarAsync(corte, cancelacion);
    }

    public Task<ReporteFinancieroPrograma?> ConsultarAsync(Guid programaId, CancellationToken cancelacion)
        => registro.ConsultarAsync(programaId, cancelacion);

    public async Task<byte[]?> ExportarAsync(Guid programaId, Guid usuarioId, CancellationToken cancelacion)
    {
        if (usuarioId == Guid.Empty)
        {
            throw new ArgumentException("La exportación requiere un autor.", nameof(usuarioId));
        }

        var reporte = await ConsultarAsync(programaId, cancelacion).ConfigureAwait(false);
        if (reporte is null)
        {
            return null;
        }

        var contenido = generador.Generar(reporte);
        var ahora = reloj.GetUtcNow();
        var exportacion = new ExportacionFinanciera(Guid.CreateVersion7(ahora), reporte.Corte.EventoId,
            usuarioId, ahora, Convert.ToHexString(SHA256.HashData(contenido)));
        await registro.GuardarExportacionAsync(exportacion, cancelacion).ConfigureAwait(false);
        return contenido;
    }
}
