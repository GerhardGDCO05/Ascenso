using Ascenso.Becas.Application.SeguimientoAcademico.Puertos;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using NpgsqlTypes;

namespace Ascenso.Becas.Infrastructure.Adapters.Persistence.Repositorios;

/// <summary>Persiste el intento sin el código OTP y fuera de la transacción de beca.</summary>
public sealed class IntentoRevocacionAcademicaStore : IIntentoRevocacionAcademicaStore
{
    private readonly BecasDbContext _contexto;
    private readonly string _cadenaConexion;

    public IntentoRevocacionAcademicaStore(BecasDbContext contexto)
    {
        _contexto = contexto ?? throw new ArgumentNullException(nameof(contexto));
        _cadenaConexion = contexto.Database.GetConnectionString()
            ?? throw new InvalidOperationException("Falta la conexión de MS-BECA.");
    }

    public async Task<bool> ReservarAsync(Guid reporteId, Guid becaId,
        Guid autorizacionOtpId, Guid usuarioId, string huellaPayloadOtp,
        string huellaVinculacionOtp, Domain.Otorgamiento.ValueObjects.ContextoOperacion contexto,
        CancellationToken cancellationToken = default)
    {
        Validar(reporteId, autorizacionOtpId);
        if (becaId == Guid.Empty || usuarioId == Guid.Empty
            || contexto.UsuarioAutorId != usuarioId
            || contexto.AutorizacionOtpId != autorizacionOtpId)
            throw new ArgumentException("La beca y el contexto OTP deben ser válidos.");
        ValidarHuella(huellaPayloadOtp, nameof(huellaPayloadOtp));
        ValidarHuella(huellaVinculacionOtp, nameof(huellaVinculacionOtp));
        await using var conexion = new NpgsqlConnection(_cadenaConexion);
        await conexion.OpenAsync(cancellationToken);
        await using var comando = new NpgsqlCommand("""
            INSERT INTO becas.intento_revocacion_academica
                (reporte_id, beca_id, autorizacion_otp_id, usuario_id,
                 clave_idempotencia, huella_payload, huella_vinculacion,
                 otp_intentado, recibo_consumo_id, fecha_consumo_utc,
                 correlacion_id, creado_en)
            VALUES (@reporte, @beca, @autorizacion, @usuario, @clave,
                    @huella_payload, @huella_vinculacion, false, null, null,
                    @correlacion, @creado)
            ON CONFLICT (reporte_id) DO NOTHING
            """, conexion);
        comando.Parameters.AddWithValue("reporte", reporteId);
        comando.Parameters.AddWithValue("beca", becaId);
        comando.Parameters.AddWithValue("autorizacion", autorizacionOtpId);
        comando.Parameters.AddWithValue("usuario", usuarioId);
        comando.Parameters.AddWithValue("clave", Clave(autorizacionOtpId));
        comando.Parameters.AddWithValue("huella_payload", huellaPayloadOtp);
        comando.Parameters.AddWithValue("huella_vinculacion", huellaVinculacionOtp);
        comando.Parameters.AddWithValue("correlacion", contexto.CorrelacionId);
        comando.Parameters.AddWithValue("creado", contexto.Fecha);
        return await comando.ExecuteNonQueryAsync(cancellationToken) == 1;
    }

    public async Task<IntentoRevocacionAcademica?> ObtenerAsync(Guid reporteId,
        CancellationToken cancellationToken = default)
    {
        if (reporteId == Guid.Empty)
            throw new ArgumentException("El reporte es obligatorio.", nameof(reporteId));
        await using var conexion = new NpgsqlConnection(_cadenaConexion);
        await conexion.OpenAsync(cancellationToken);
        await using var comando = new NpgsqlCommand("""
            SELECT reporte_id, beca_id, autorizacion_otp_id, usuario_id,
                   huella_payload, huella_vinculacion, clave_idempotencia,
                   correlacion_id, creado_en, otp_intentado,
                   recibo_consumo_id, fecha_consumo_utc
            FROM becas.intento_revocacion_academica
            WHERE reporte_id = @reporte
            """, conexion);
        comando.Parameters.AddWithValue("reporte", reporteId);
        await using var lector = await comando.ExecuteReaderAsync(cancellationToken);
        if (!await lector.ReadAsync(cancellationToken))
            return null;
        var reciboId = lector.IsDBNull(10) ? (Guid?)null : lector.GetGuid(10);
        var fechaConsumo = lector.IsDBNull(11)
            ? (DateTimeOffset?)null
            : lector.GetFieldValue<DateTimeOffset>(11);
        var authorizationId = lector.GetGuid(2);
        var huellaVinculacion = lector.GetString(5);
        var clave = lector.GetString(6);
        var recibo = reciboId is { } id && fechaConsumo is { } fecha
            ? new Domain.Ports.ReciboConsumoOtp(id, authorizationId,
                clave, huellaVinculacion, fecha)
            : null;
        return new IntentoRevocacionAcademica(
            lector.GetGuid(0), lector.GetGuid(1), authorizationId,
            lector.GetGuid(3), lector.GetString(4), huellaVinculacion,
            clave, lector.GetGuid(7), lector.GetFieldValue<DateTimeOffset>(8),
            lector.GetBoolean(9), recibo);
    }

    public async Task<IReadOnlyList<Guid>> ListarPendientesAsync(int limite,
        Guid? despuesDe = null, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limite);
        await using var conexion = new NpgsqlConnection(_cadenaConexion);
        await conexion.OpenAsync(cancellationToken);
        await using var comando = new NpgsqlCommand("""
            SELECT reporte_id
            FROM becas.intento_revocacion_academica
            WHERE otp_intentado = true AND (@despues IS NULL OR reporte_id > @despues)
            ORDER BY reporte_id
            LIMIT @limite
            """, conexion);
        comando.Parameters.AddWithValue("limite", limite);
        comando.Parameters.AddWithValue("despues", NpgsqlDbType.Uuid,
            despuesDe is null ? DBNull.Value : despuesDe.Value);
        await using var lector = await comando.ExecuteReaderAsync(cancellationToken);
        var pendientes = new List<Guid>();
        while (await lector.ReadAsync(cancellationToken))
            pendientes.Add(lector.GetGuid(0));
        return pendientes;
    }

    public async Task MarcarOtpIntentadoAsync(Guid reporteId,
        CancellationToken cancellationToken = default)
    {
        if (reporteId == Guid.Empty)
            throw new ArgumentException("El reporte es obligatorio.", nameof(reporteId));
        await using var conexion = new NpgsqlConnection(_cadenaConexion);
        await conexion.OpenAsync(cancellationToken);
        await using var comando = new NpgsqlCommand("""
            UPDATE becas.intento_revocacion_academica
            SET otp_intentado = true
            WHERE reporte_id = @reporte
            """, conexion);
        comando.Parameters.AddWithValue("reporte", reporteId);
        if (await comando.ExecuteNonQueryAsync(cancellationToken) != 1)
            throw new InvalidOperationException("No se encontró el intento de revocación académica.");
    }

    public async Task ActualizarVinculacionOtpAsync(Guid reporteId,
        string huellaPayloadOtp, string huellaVinculacionOtp,
        CancellationToken cancellationToken = default)
    {
        if (reporteId == Guid.Empty)
            throw new ArgumentException("El reporte es obligatorio.", nameof(reporteId));
        ValidarHuella(huellaPayloadOtp, nameof(huellaPayloadOtp));
        ValidarHuella(huellaVinculacionOtp, nameof(huellaVinculacionOtp));
        await using var conexion = new NpgsqlConnection(_cadenaConexion);
        await conexion.OpenAsync(cancellationToken);
        await using var comando = new NpgsqlCommand("""
            UPDATE becas.intento_revocacion_academica
            SET huella_payload = @huella_payload,
                huella_vinculacion = @huella_vinculacion
            WHERE reporte_id = @reporte
                AND huella_payload = repeat('0', 64)
                AND huella_vinculacion = repeat('0', 64)
            """, conexion);
        comando.Parameters.AddWithValue("huella_payload", huellaPayloadOtp);
        comando.Parameters.AddWithValue("huella_vinculacion", huellaVinculacionOtp);
        comando.Parameters.AddWithValue("reporte", reporteId);
        await comando.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task GuardarReciboOtpAsync(Guid reporteId,
        Domain.Ports.ReciboConsumoOtp recibo,
        CancellationToken cancellationToken = default)
    {
        if (reporteId == Guid.Empty)
            throw new ArgumentException("El reporte es obligatorio.", nameof(reporteId));
        ArgumentNullException.ThrowIfNull(recibo);
        await using var conexion = new NpgsqlConnection(_cadenaConexion);
        await conexion.OpenAsync(cancellationToken);
        await using var comando = new NpgsqlCommand("""
            UPDATE becas.intento_revocacion_academica
            SET otp_intentado = true,
                recibo_consumo_id = @recibo,
                fecha_consumo_utc = @fecha
            WHERE reporte_id = @reporte
                AND autorizacion_otp_id = @autorizacion
                AND clave_idempotencia = @clave
                AND huella_vinculacion = @huella
            """, conexion);
        comando.Parameters.AddWithValue("reporte", reporteId);
        comando.Parameters.AddWithValue("autorizacion", recibo.AutorizacionOtpId);
        comando.Parameters.AddWithValue("clave", recibo.ClaveIdempotencia);
        comando.Parameters.AddWithValue("huella", recibo.HuellaVinculacion);
        comando.Parameters.AddWithValue("recibo", recibo.ReciboConsumoId);
        comando.Parameters.AddWithValue("fecha", recibo.FechaConsumoUtc);
        if (await comando.ExecuteNonQueryAsync(cancellationToken) != 1)
            throw new InvalidOperationException(
                "El recibo OTP no coincide con el intento de revocación académica.");
    }

    public async Task LiberarTrasRechazoAsync(Guid reporteId, Guid autorizacionOtpId,
        CancellationToken cancellationToken = default)
    {
        Validar(reporteId, autorizacionOtpId);
        await using var conexion = new NpgsqlConnection(_cadenaConexion);
        await conexion.OpenAsync(cancellationToken);
        await using var comando = new NpgsqlCommand("""
            DELETE FROM becas.intento_revocacion_academica
            WHERE reporte_id = @reporte AND autorizacion_otp_id = @autorizacion
            """, conexion);
        comando.Parameters.AddWithValue("reporte", reporteId);
        comando.Parameters.AddWithValue("autorizacion", autorizacionOtpId);
        await comando.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task EliminarEnTransaccionAsync(Guid reporteId, Guid autorizacionOtpId,
        CancellationToken cancellationToken = default)
    {
        Validar(reporteId, autorizacionOtpId);
        if (_contexto.Database.CurrentTransaction is null)
            throw new InvalidOperationException(
                "El intento debe eliminarse junto con la revocación local.");
        var eliminadas = await _contexto.Database.ExecuteSqlInterpolatedAsync(
            $"DELETE FROM becas.intento_revocacion_academica WHERE reporte_id = {reporteId} AND autorizacion_otp_id = {autorizacionOtpId}",
            cancellationToken);
        if (eliminadas != 1)
            throw new InvalidOperationException("Falta el intento OTP de la revocación académica.");
    }

    private static string Clave(Guid autorizacionOtpId)
        => $"otp-{autorizacionOtpId:N}";

    private static void ValidarHuella(string huella, string parametro)
    {
        if (huella.Length != 64 || huella.Any(caracter => !Uri.IsHexDigit(caracter)))
            throw new ArgumentException("La huella OTP debe ser SHA-256 hexadecimal.", parametro);
    }

    private static void Validar(Guid reporteId, Guid autorizacionOtpId)
    {
        if (reporteId == Guid.Empty || autorizacionOtpId == Guid.Empty)
            throw new ArgumentException("El reporte y la autorización OTP son obligatorios.");
    }
}
