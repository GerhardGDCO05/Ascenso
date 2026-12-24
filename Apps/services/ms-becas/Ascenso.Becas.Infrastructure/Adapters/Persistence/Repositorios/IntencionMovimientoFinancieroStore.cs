using System.Text.Json;
using Ascenso.Becas.Application.Otorgamiento.Puertos;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using NpgsqlTypes;

namespace Ascenso.Becas.Infrastructure.Adapters.Persistence.Repositorios;

/// <summary>La intención sobrevive a un rollback local y se elimina en el commit de la Beca.</summary>
public sealed class IntencionMovimientoFinancieroStore : IIntencionMovimientoFinancieroStore
{
    private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web);
    private readonly BecasDbContext _contexto;
    private readonly string _cadenaConexion;

    public IntencionMovimientoFinancieroStore(BecasDbContext contexto)
    {
        _contexto = contexto ?? throw new ArgumentNullException(nameof(contexto));
        _cadenaConexion = contexto.Database.GetConnectionString()
            ?? throw new InvalidOperationException("Falta la conexión de MS-BECA.");
    }

    public async Task GuardarAsync(IntencionMovimientoFinanciero intencion,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(intencion);
        var transiciones = (intencion.Suspension is not null ? 1 : 0)
            + (intencion.Reanudacion is not null ? 1 : 0)
            + (intencion.EvaluacionPausa is not null ? 1 : 0)
            + (intencion.ReactivacionPausa is not null ? 1 : 0)
            + (intencion.ConsecuenciaAcademica is not null ? 1 : 0)
            + (intencion.ConfirmacionDesembolso is not null ? 1 : 0)
            + (intencion.Revocacion is not null ? 1 : 0);
        if (intencion.Movimiento.ClaveIdempotencia.Length == 0 || transiciones != 1)
            throw new ArgumentException("La intención requiere una transición identificable.", nameof(intencion));
        await using var conexion = new NpgsqlConnection(_cadenaConexion);
        await conexion.OpenAsync(cancellationToken);
        await using var comando = new NpgsqlCommand("""
            INSERT INTO becas.intencion_movimiento_financiero
                (clave_idempotencia, beca_id, payload, creado_en)
            VALUES (@clave, @beca, @payload, @creado)
            ON CONFLICT (clave_idempotencia) DO NOTHING
            """, conexion);
        comando.Parameters.AddWithValue("clave", intencion.Movimiento.ClaveIdempotencia);
        comando.Parameters.AddWithValue("beca", intencion.Movimiento.BecaId);
        comando.Parameters.AddWithValue("payload", NpgsqlDbType.Jsonb,
            JsonSerializer.Serialize(intencion, _json));
        comando.Parameters.AddWithValue("creado", intencion.Contexto.Fecha);
        await comando.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<IntencionMovimientoFinanciero?> ObtenerAsync(string claveIdempotencia,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(claveIdempotencia);
        await using var conexion = new NpgsqlConnection(_cadenaConexion);
        await conexion.OpenAsync(cancellationToken);
        await using var comando = new NpgsqlCommand("""
            SELECT payload FROM becas.intencion_movimiento_financiero
            WHERE clave_idempotencia = @clave
            """, conexion);
        comando.Parameters.AddWithValue("clave", claveIdempotencia);
        var payload = (string?)await comando.ExecuteScalarAsync(cancellationToken);
        return payload is null
            ? null
            : JsonSerializer.Deserialize<IntencionMovimientoFinanciero>(payload, _json);
    }

    public async Task<IReadOnlyList<IntencionMovimientoFinanciero>> ObtenerPorBecaAsync(
        Guid becaId, CancellationToken cancellationToken = default)
    {
        if (becaId == Guid.Empty)
            throw new ArgumentException("La beca es obligatoria.", nameof(becaId));
        await using var conexion = new NpgsqlConnection(_cadenaConexion);
        await conexion.OpenAsync(cancellationToken);
        await using var comando = new NpgsqlCommand("""
            SELECT payload FROM becas.intencion_movimiento_financiero
            WHERE beca_id = @beca
            ORDER BY clave_idempotencia
            """, conexion);
        comando.Parameters.AddWithValue("beca", becaId);
        await using var lector = await comando.ExecuteReaderAsync(cancellationToken);
        var intenciones = new List<IntencionMovimientoFinanciero>();
        while (await lector.ReadAsync(cancellationToken))
        {
            var payload = lector.GetString(0);
            var intencion = JsonSerializer.Deserialize<IntencionMovimientoFinanciero>(payload, _json);
            if (intencion is not null)
                intenciones.Add(intencion);
        }

        return intenciones;
    }

    public async Task<IReadOnlyList<string>> ListarPendientesAsync(int limite,
        string? despuesDe = null, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limite);
        await using var conexion = new NpgsqlConnection(_cadenaConexion);
        await conexion.OpenAsync(cancellationToken);
        await using var comando = new NpgsqlCommand("""
            SELECT clave_idempotencia FROM becas.intencion_movimiento_financiero
            WHERE @despues IS NULL OR clave_idempotencia > @despues
            ORDER BY clave_idempotencia LIMIT @limite
            """, conexion);
        comando.Parameters.AddWithValue("limite", limite);
        comando.Parameters.AddWithValue("despues", NpgsqlDbType.Text,
            despuesDe is null ? DBNull.Value : despuesDe);
        await using var lector = await comando.ExecuteReaderAsync(cancellationToken);
        var claves = new List<string>();
        while (await lector.ReadAsync(cancellationToken))
            claves.Add(lector.GetString(0));
        return claves;
    }

    public async Task MarcarOtpConsumidoAsync(string claveIdempotencia,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(claveIdempotencia);
        await using var conexion = new NpgsqlConnection(_cadenaConexion);
        await conexion.OpenAsync(cancellationToken);
        await using var comando = new NpgsqlCommand("""
            UPDATE becas.intencion_movimiento_financiero
            SET payload = CASE
                WHEN jsonb_typeof(payload->'confirmacionDesembolso') = 'object'
                    THEN jsonb_set(payload, '{confirmacionDesembolso,otpConsumido}', 'true'::jsonb)
                WHEN jsonb_typeof(payload->'revocacion') = 'object'
                    THEN jsonb_set(payload, '{revocacion,otpConsumido}', 'true'::jsonb)
                ELSE payload
            END
            WHERE clave_idempotencia = @clave
                AND (jsonb_typeof(payload->'confirmacionDesembolso') = 'object'
                    OR jsonb_typeof(payload->'revocacion') = 'object')
            """, conexion);
        comando.Parameters.AddWithValue("clave", claveIdempotencia);
        if (await comando.ExecuteNonQueryAsync(cancellationToken) != 1)
            throw new InvalidOperationException(
                "No se encontró una intención OTP pendiente para marcar como consumida.");
    }

    public async Task EliminarAsync(string claveIdempotencia,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(claveIdempotencia);
        await using var conexion = new NpgsqlConnection(_cadenaConexion);
        await conexion.OpenAsync(cancellationToken);
        await using var comando = new NpgsqlCommand("""
            DELETE FROM becas.intencion_movimiento_financiero
            WHERE clave_idempotencia = @clave
            """, conexion);
        comando.Parameters.AddWithValue("clave", claveIdempotencia);
        await comando.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task EliminarEnTransaccionAsync(string claveIdempotencia,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(claveIdempotencia);
        if (_contexto.Database.CurrentTransaction is null)
            throw new InvalidOperationException("La intención debe eliminarse junto con la transición local.");
        await _contexto.Database.ExecuteSqlInterpolatedAsync(
            $"DELETE FROM becas.intencion_movimiento_financiero WHERE clave_idempotencia = {claveIdempotencia}",
            cancellationToken);
    }
}
