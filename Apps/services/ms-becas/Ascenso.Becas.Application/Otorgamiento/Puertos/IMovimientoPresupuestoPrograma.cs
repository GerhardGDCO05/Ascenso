using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Ascenso.Becas.Application.Excepciones;

namespace Ascenso.Becas.Application.Otorgamiento.Puertos;

public enum TipoMovimientoPresupuestoPrograma
{
    DesembolsoConfirmado = 1,
    Suspension = 2,
    Reanudacion = 3,
    Revocacion = 4
}

public sealed record MovimientoPresupuestoPrograma(
    Guid ProgramaBecaId, Guid BecaId, Guid PeriodoAcademicoId,
    Guid ReferenciaId, TipoMovimientoPresupuestoPrograma Tipo,
    decimal Monto, string ClaveIdempotencia, Guid? ReservaId = null);

/// <summary>
/// Huella canónica exigida por el contrato interno de movimientos de MS-PRG.
/// Se mantiene en Application para que el cliente y la reconciliación validen
/// exactamente el mismo payload sin acoplar el dominio a HTTP.
/// </summary>
public static class HuellaMovimientoPresupuesto
{
    private const string Operacion = "PROGRAMA_MOVIMIENTO_PRESUPUESTO";

    public static string Calcular(MovimientoPresupuestoPrograma movimiento)
    {
        ArgumentNullException.ThrowIfNull(movimiento);

        var canonico = string.Join('|',
            Operacion,
            movimiento.ProgramaBecaId.ToString("D"),
            movimiento.BecaId.ToString("D"),
            movimiento.PeriodoAcademicoId.ToString("D"),
            movimiento.ReferenciaId.ToString("D"),
            Codigo(movimiento.Tipo),
            decimal.Round(movimiento.Monto, 2, MidpointRounding.AwayFromZero)
                .ToString("0.00", CultureInfo.InvariantCulture));

        if (movimiento.ReservaId is Guid reservaId)
            canonico += $"|{reservaId:D}";

        return Convert.ToHexStringLower(
            SHA256.HashData(Encoding.UTF8.GetBytes(canonico)));
    }

    private static string Codigo(TipoMovimientoPresupuestoPrograma tipo)
        => tipo switch
        {
            TipoMovimientoPresupuestoPrograma.DesembolsoConfirmado => "DESEMBOLSO_CONFIRMADO",
            TipoMovimientoPresupuestoPrograma.Suspension => "SUSPENSION",
            TipoMovimientoPresupuestoPrograma.Reanudacion => "REANUDACION",
            TipoMovimientoPresupuestoPrograma.Revocacion => "REVOCACION",
            _ => throw new ArgumentOutOfRangeException(nameof(tipo), tipo,
                "El tipo de movimiento contable no es válido.")
        };
}

public sealed record ResultadoMovimientoPresupuesto(
    Guid MovimientoId,
    Guid ReferenciaId,
    string ClaveIdempotencia,
    string Estado,
    string? HuellaPayload = null,
    Guid? ReservaId = null)
{
    public void ValidarContra(MovimientoPresupuestoPrograma movimiento)
    {
        if (MovimientoId == Guid.Empty
            || ReferenciaId != movimiento.ReferenciaId
            || ReservaId != movimiento.ReservaId
            || !string.Equals(ClaveIdempotencia, movimiento.ClaveIdempotencia,
                StringComparison.Ordinal)
            || !string.Equals(Estado, "REGISTRADO", StringComparison.Ordinal)
            || !string.Equals(HuellaPayload,
                HuellaMovimientoPresupuesto.Calcular(movimiento),
                StringComparison.Ordinal))
            throw new DependenciaNoDisponibleException("MS-PRG",
                new InvalidOperationException(
                    "MS-PRG devolvió un acuse de reconciliación que no coincide con el movimiento."));
    }
}

/// <summary>Movimiento contable síncrono que debe confirmarse antes del commit local.</summary>
public interface IMovimientoPresupuestoPrograma
{
    Task AsegurarDisponibleAsync(CancellationToken cancellationToken = default);

    Task RegistrarAsync(MovimientoPresupuestoPrograma movimiento,
        CancellationToken cancellationToken = default);

    /// <summary>Consulta un ACK previamente aceptado para recuperar una respuesta perdida.</summary>
    Task<ResultadoMovimientoPresupuesto?> ConsultarAsync(Guid programaBecaId,
        string claveIdempotencia, CancellationToken cancellationToken = default);
}
