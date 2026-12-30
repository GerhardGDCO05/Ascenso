using System.Text.Json;
using Ascenso.Becas.Application.Renovacion.Puertos;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using NpgsqlTypes;

namespace Ascenso.Becas.Infrastructure.Adapters.Persistence.Repositorios;

/// <summary>Escritura independiente y borrado atómico con el resultado local.</summary>
public sealed class IntencionAprobacionRenovacionStore : IIntencionAprobacionRenovacionStore
{
    private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web);
    private readonly BecasDbContext _contexto;
    private readonly string _cadenaConexion;

    public IntencionAprobacionRenovacionStore(BecasDbContext contexto)
    {
        _contexto = contexto ?? throw new ArgumentNullException(nameof(contexto));
        _cadenaConexion = contexto.Database.GetConnectionString()
            ?? throw new InvalidOperationException("Falta la conexión de MS-BECA.");
    }

    public async Task GuardarAsync(IntencionAprobacionRenovacion intencion,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(intencion);
        await using var conexion = new NpgsqlConnection(_cadenaConexion);
        await conexion.OpenAsync(cancellationToken);
        await using var comando = new NpgsqlCommand("""
            INSERT INTO becas.intencion_aprobacion_renovacion
                (solicitud_id, beca_id, payload, creado_en)
            VALUES (@solicitud, @beca, @payload, @creado)
            ON CONFLICT (solicitud_id) DO NOTHING
            """, conexion);
        comando.Parameters.AddWithValue("solicitud", intencion.SolicitudId);
        comando.Parameters.AddWithValue("beca", intencion.BecaId);
        comando.Parameters.AddWithValue("payload", NpgsqlDbType.Jsonb,
            JsonSerializer.Serialize(intencion, _json));
        comando.Parameters.AddWithValue("creado", DateTimeOffset.UtcNow);
        if (await comando.ExecuteNonQueryAsync(cancellationToken) == 0)
            throw new InvalidOperationException(
                "La renovación ya tiene una aprobación pendiente.");
    }

    public async Task<IntencionAprobacionRenovacion?> ObtenerAsync(Guid solicitudId,
        CancellationToken cancellationToken = default)
    {
        if (solicitudId == Guid.Empty)
            throw new ArgumentException("La solicitud es obligatoria.", nameof(solicitudId));
        await using var conexion = new NpgsqlConnection(_cadenaConexion);
        await conexion.OpenAsync(cancellationToken);
        await using var comando = new NpgsqlCommand("""
            SELECT payload, reserva_id, reserva_confirmada, reserva_activada
            FROM becas.intencion_aprobacion_renovacion
            WHERE solicitud_id = @solicitud
            """, conexion);
        comando.Parameters.AddWithValue("solicitud", solicitudId);
        await using var lector = await comando.ExecuteReaderAsync(cancellationToken);
        if (!await lector.ReadAsync(cancellationToken))
            return null;
        var intencion = JsonSerializer.Deserialize<IntencionAprobacionRenovacion>(
            lector.GetString(0), _json)
            ?? throw new InvalidOperationException("La intención de renovación no es legible.");
        return intencion with
        {
            ReservaId = lector.IsDBNull(1) ? null : lector.GetGuid(1),
            ReservaConfirmada = lector.GetBoolean(2),
            ReservaActivada = lector.GetBoolean(3)
        };
    }

    public Task RegistrarReservaAsync(Guid solicitudId, Guid reservaId,
        CancellationToken cancellationToken = default)
        => ActualizarFaseAsync("""
            UPDATE becas.intencion_aprobacion_renovacion
            SET reserva_id = @reserva
            WHERE solicitud_id = @solicitud
                AND (reserva_id IS NULL OR reserva_id = @reserva)
            """, solicitudId, reservaId, cancellationToken);

    public Task RegistrarConfirmacionAsync(Guid solicitudId,
        CancellationToken cancellationToken = default)
        => ActualizarFaseAsync("""
            UPDATE becas.intencion_aprobacion_renovacion
            SET reserva_confirmada = true
            WHERE solicitud_id = @solicitud AND reserva_id IS NOT NULL
            """, solicitudId, null, cancellationToken);

    public Task RegistrarActivacionAsync(Guid solicitudId,
        CancellationToken cancellationToken = default)
        => ActualizarFaseAsync("""
            UPDATE becas.intencion_aprobacion_renovacion
            SET reserva_activada = true
            WHERE solicitud_id = @solicitud AND reserva_confirmada
            """, solicitudId, null, cancellationToken);

    private async Task ActualizarFaseAsync(string sql, Guid solicitudId,
        Guid? reservaId, CancellationToken cancellationToken)
    {
        await using var conexion = new NpgsqlConnection(_cadenaConexion);
        await conexion.OpenAsync(cancellationToken);
        await using var comando = new NpgsqlCommand(sql, conexion);
        comando.Parameters.AddWithValue("solicitud", solicitudId);
        if (reservaId is Guid id)
            comando.Parameters.AddWithValue("reserva", id);
        if (await comando.ExecuteNonQueryAsync(cancellationToken) != 1)
            throw new InvalidOperationException(
                "No se pudo registrar la fase de la reserva de renovación.");
    }

    public async Task<IReadOnlyList<Guid>> ListarPendientesAsync(int limite,
        Guid? despuesDe = null, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limite);
        await using var conexion = new NpgsqlConnection(_cadenaConexion);
        await conexion.OpenAsync(cancellationToken);
        await using var comando = new NpgsqlCommand("""
            SELECT solicitud_id FROM becas.intencion_aprobacion_renovacion
            WHERE @despues IS NULL OR solicitud_id > @despues
            ORDER BY solicitud_id LIMIT @limite
            """, conexion);
        comando.Parameters.AddWithValue("limite", limite);
        comando.Parameters.AddWithValue("despues", NpgsqlDbType.Uuid,
            despuesDe is null ? DBNull.Value : despuesDe.Value);
        await using var lector = await comando.ExecuteReaderAsync(cancellationToken);
        var ids = new List<Guid>();
        while (await lector.ReadAsync(cancellationToken))
            ids.Add(lector.GetGuid(0));
        return ids;
    }

    // Conexión propia como GuardarAsync. La transacción de la API se revierte al devolver 409/422.
    public Task DescartarReservaRechazadaAsync(Guid solicitudId,
        CancellationToken cancellationToken = default)
        => ActualizarFaseAsync("""
            DELETE FROM becas.intencion_aprobacion_renovacion
            WHERE solicitud_id = @solicitud AND reserva_id IS NULL
                AND NOT reserva_confirmada AND NOT reserva_activada
            """, solicitudId, null, cancellationToken);

    public async Task EliminarEnTransaccionAsync(Guid solicitudId,
        CancellationToken cancellationToken = default)
    {
        if (_contexto.Database.CurrentTransaction is null)
            throw new InvalidOperationException(
                "La intención debe borrarse con la aprobación local.");
        await _contexto.Database.ExecuteSqlInterpolatedAsync(
            $"DELETE FROM becas.intencion_aprobacion_renovacion WHERE solicitud_id = {solicitudId}",
            cancellationToken);
    }
}
