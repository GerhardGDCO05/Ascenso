using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Ascenso.Becas.Application.Excepciones;
using Ascenso.Becas.Application.Otorgamiento.Puertos;
using Ascenso.Becas.Domain.Ports;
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
        var payload = JsonSerializer.Serialize(intencion, _json);
        await using var comando = new NpgsqlCommand("""
            INSERT INTO becas.intencion_movimiento_financiero
                (clave_idempotencia, beca_id, payload, creado_en)
            SELECT @clave, @beca, @payload, @creado
            WHERE NOT EXISTS (
                SELECT 1 FROM becas.intencion_aprobacion_renovacion WHERE beca_id = @beca
            )
            ON CONFLICT (clave_idempotencia) DO NOTHING
            """, conexion);
        comando.Parameters.AddWithValue("clave", intencion.Movimiento.ClaveIdempotencia);
        comando.Parameters.AddWithValue("beca", intencion.Movimiento.BecaId);
        comando.Parameters.AddWithValue("payload", NpgsqlDbType.Jsonb, payload);
        comando.Parameters.AddWithValue("creado", intencion.Contexto.Fecha);
        var afectados = await comando.ExecuteNonQueryAsync(cancellationToken);
        if (afectados == 0)
        {
            await using var existente = new NpgsqlCommand("""
                SELECT payload FROM becas.intencion_movimiento_financiero
                WHERE clave_idempotencia = @clave
                """, conexion);
            existente.Parameters.AddWithValue("clave", intencion.Movimiento.ClaveIdempotencia);
            var payloadExistente = (string?)await existente.ExecuteScalarAsync(cancellationToken);
            if (payloadExistente is null)
                throw new ConflictoOperacionException(
                    "La beca tiene una aprobación de renovación pendiente de conciliación.");
            if (!MismaHuella(payloadExistente, payload))
                throw new InvalidOperationException(
                    "La clave de idempotencia ya fue usada con un payload diferente.");
        }
    }

    private static bool MismaHuella(string izquierdo, string derecho)
    {
        try
        {
            var canonicoIzquierdo = Canonizar(JsonNode.Parse(izquierdo));
            var canonicoDerecho = Canonizar(JsonNode.Parse(derecho));
            return JsonNode.DeepEquals(canonicoIzquierdo, canonicoDerecho);
        }
        catch (JsonException)
        {
            return SHA256.HashData(Encoding.UTF8.GetBytes(izquierdo))
                .AsSpan().SequenceEqual(SHA256.HashData(Encoding.UTF8.GetBytes(derecho)));
        }
    }

    private static JsonNode? Canonizar(JsonNode? nodo)
    {
        if (nodo is JsonObject objeto)
        {
            var resultado = new JsonObject();
            foreach (var propiedad in objeto.OrderBy(item => item.Key,
                         StringComparer.Ordinal))
                resultado[propiedad.Key] = Canonizar(propiedad.Value);
            return resultado;
        }
        if (nodo is JsonArray arreglo)
        {
            var resultado = new JsonArray();
            foreach (var elemento in arreglo)
                resultado.Add(Canonizar(elemento));
            return resultado;
        }
        return nodo?.DeepClone();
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

    public async Task<bool> TieneRevocacionAcademicaPendienteAsync(Guid becaId,
        CancellationToken cancellationToken = default)
    {
        await using var conexion = new NpgsqlConnection(_cadenaConexion);
        await conexion.OpenAsync(cancellationToken);
        await using var comando = new NpgsqlCommand("""
            SELECT EXISTS (
                SELECT 1 FROM becas.intento_revocacion_academica
                WHERE beca_id = @beca AND otp_intentado = true
            )
            """, conexion);
        comando.Parameters.AddWithValue("beca", becaId);
        return await comando.ExecuteScalarAsync(cancellationToken) is true;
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

    public async Task MarcarOtpIntentadoAsync(string claveIdempotencia,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(claveIdempotencia);
        await using var conexion = new NpgsqlConnection(_cadenaConexion);
        await conexion.OpenAsync(cancellationToken);
        await using var comando = new NpgsqlCommand("""
            UPDATE becas.intencion_movimiento_financiero
            SET payload = CASE
                WHEN jsonb_typeof(payload->'confirmacionDesembolso') = 'object'
                    THEN jsonb_set(payload, '{confirmacionDesembolso,otpIntentado}', 'true'::jsonb)
                WHEN jsonb_typeof(payload->'revocacion') = 'object'
                    THEN jsonb_set(payload, '{revocacion,otpIntentado}', 'true'::jsonb)
                ELSE payload
            END
            WHERE clave_idempotencia = @clave
                AND (jsonb_typeof(payload->'confirmacionDesembolso') = 'object'
                    OR jsonb_typeof(payload->'revocacion') = 'object')
            """, conexion);
        comando.Parameters.AddWithValue("clave", claveIdempotencia);
        if (await comando.ExecuteNonQueryAsync(cancellationToken) != 1)
            throw new InvalidOperationException(
                "No se encontró una intención OTP pendiente para marcar el intento.");
    }

    public async Task GuardarReciboOtpAsync(string claveIdempotencia,
        ReciboConsumoOtp recibo, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(claveIdempotencia);
        ArgumentNullException.ThrowIfNull(recibo);
        await using var conexion = new NpgsqlConnection(_cadenaConexion);
        await conexion.OpenAsync(cancellationToken);
        await using var comando = new NpgsqlCommand("""
            UPDATE becas.intencion_movimiento_financiero
            SET payload = CASE
                WHEN jsonb_typeof(payload->'confirmacionDesembolso') = 'object'
                    THEN jsonb_set(payload, '{confirmacionDesembolso}',
                        (payload->'confirmacionDesembolso') || jsonb_build_object(
                            'otpIntentado', true,
                            'otpConsumido', true,
                            'recibo', @recibo::jsonb,
                            'huellaVinculacion', @huella::text,
                            'fechaConsumoUtc', @fecha::text))
                WHEN jsonb_typeof(payload->'revocacion') = 'object'
                    THEN jsonb_set(payload, '{revocacion}',
                        (payload->'revocacion') || jsonb_build_object(
                            'otpIntentado', true,
                            'otpConsumido', true,
                            'recibo', @recibo::jsonb,
                            'huellaVinculacion', @huella::text,
                            'fechaConsumoUtc', @fecha::text))
                ELSE payload
            END
            WHERE clave_idempotencia = @clave
                AND (jsonb_typeof(payload->'confirmacionDesembolso') = 'object'
                    OR jsonb_typeof(payload->'revocacion') = 'object')
            """, conexion);
        comando.Parameters.AddWithValue("clave", claveIdempotencia);
        comando.Parameters.AddWithValue("recibo", NpgsqlTypes.NpgsqlDbType.Jsonb,
            JsonSerializer.Serialize(recibo, _json));
        comando.Parameters.AddWithValue("huella", recibo.HuellaVinculacion);
        comando.Parameters.AddWithValue("fecha", recibo.FechaConsumoUtc);
        if (await comando.ExecuteNonQueryAsync(cancellationToken) != 1)
            throw new InvalidOperationException(
                "No se encontró una intención OTP para guardar el recibo de consumo.");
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
                    THEN jsonb_set(payload, '{confirmacionDesembolso,otpConsumido}', 'true'::jsonb, true)
                WHEN jsonb_typeof(payload->'revocacion') = 'object'
                    THEN jsonb_set(payload, '{revocacion,otpConsumido}', 'true'::jsonb, true)
                ELSE payload
            END
            WHERE clave_idempotencia = @clave
                AND (jsonb_typeof(payload->'confirmacionDesembolso') = 'object'
                    OR jsonb_typeof(payload->'revocacion') = 'object')
            """, conexion);
        comando.Parameters.AddWithValue("clave", claveIdempotencia);
        if (await comando.ExecuteNonQueryAsync(cancellationToken) != 1)
            throw new InvalidOperationException(
                "No se encontró una intención OTP para marcar el consumo.");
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
