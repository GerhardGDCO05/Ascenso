using System.Text.Json;
using Ascenso.Programas.Application.Convocatorias.Abstracciones;
using Ascenso.Programas.Application.Programas.Abstracciones;
using Ascenso.Programas.Domain.Excepciones;
using Ascenso.Programas.Infrastructure.Persistence.Configuraciones;
using Ascenso.Programas.Infrastructure.Persistence.Entidades;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Ascenso.Programas.Infrastructure.Persistence;

/// <summary>
/// Implementación EF Core / PostgreSQL de idempotencia transaccional por <c>Idempotency-Key</c>.
/// </summary>
public sealed class IdempotenciaOperacionStore : IIdempotenciaOperacionStore
{
    private static readonly JsonSerializerOptions _opcionesJson = new(JsonSerializerDefaults.Web);

    private readonly ProgramasDbContext _contexto;
    private readonly IRelojConvocatorias _reloj;

    public IdempotenciaOperacionStore(
        ProgramasDbContext contexto,
        IRelojConvocatorias reloj)
    {
        _contexto = contexto ?? throw new ArgumentNullException(nameof(contexto));
        _reloj = reloj ?? throw new ArgumentNullException(nameof(reloj));
    }

    public async Task<ResultadoIdempotente<TResponse>> EjecutarAsync<TResponse>(
        string claveIdempotencia,
        string operacion,
        string huellaPayload,
        int estadoHttpExito,
        Func<CancellationToken, Task<TResponse>> ejecutarOperacionAsync,
        CancellationToken cancellationToken = default)
        where TResponse : class
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(claveIdempotencia);
        ArgumentException.ThrowIfNullOrWhiteSpace(operacion);
        ArgumentException.ThrowIfNullOrWhiteSpace(huellaPayload);
        ArgumentNullException.ThrowIfNull(ejecutarOperacionAsync);

        var claveNormalizada = claveIdempotencia.Trim();
        var operacionNormalizada = operacion.Trim();

        var existente = await BuscarRegistroAsync(claveNormalizada, operacionNormalizada, cancellationToken);
        if (existente is not null)
        {
            return ConstruirReintento<TResponse>(existente, claveNormalizada, operacionNormalizada, huellaPayload);
        }

        await using var transaccion = _contexto.Database.CurrentTransaction is null
            ? await _contexto.Database.BeginTransactionAsync(cancellationToken)
            : null;

        try
        {
            var respuesta = await ejecutarOperacionAsync(cancellationToken);
            var respuestaJson = JsonSerializer.Serialize(respuesta, _opcionesJson);
            var registro = RegistroIdempotencia.Crear(
                claveNormalizada,
                operacionNormalizada,
                huellaPayload,
                estadoHttpExito,
                respuestaJson,
                _reloj.Ahora);

            await _contexto.RegistrosIdempotencia.AddAsync(registro, cancellationToken);
            await _contexto.SaveChangesAsync(cancellationToken);

            if (transaccion is not null)
            {
                await transaccion.CommitAsync(cancellationToken);
            }

            return new ResultadoIdempotente<TResponse>(respuesta, estadoHttpExito, EsReintento: false);
        }
        catch (DbUpdateException ex) when (EsViolacionUnicaIdempotencia(ex))
        {
            if (transaccion is not null)
            {
                await transaccion.RollbackAsync(cancellationToken);
            }

            _contexto.ChangeTracker.Clear();

            var comprometido = await BuscarRegistroAsync(claveNormalizada, operacionNormalizada, cancellationToken);
            if (comprometido is null)
            {
                throw;
            }

            return ConstruirReintento<TResponse>(comprometido, claveNormalizada, operacionNormalizada, huellaPayload);
        }
    }

    public async Task<RegistroIdempotenciaLectura<TResponse>?> ObtenerAsync<TResponse>(
        string claveIdempotencia,
        string operacion,
        CancellationToken cancellationToken = default)
        where TResponse : class
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(claveIdempotencia);
        ArgumentException.ThrowIfNullOrWhiteSpace(operacion);

        var claveNormalizada = claveIdempotencia.Trim();
        var operacionNormalizada = operacion.Trim();

        var existente = await BuscarRegistroAsync(claveNormalizada, operacionNormalizada, cancellationToken);
        if (existente is null)
        {
            return null;
        }

        var respuesta = JsonSerializer.Deserialize<TResponse>(existente.RespuestaJson, _opcionesJson)
            ?? throw new InvalidOperationException(
                $"No fue posible deserializar la respuesta idempotente para '{operacionNormalizada}'.");

        return new RegistroIdempotenciaLectura<TResponse>(
            respuesta,
            existente.HuellaPayload,
            existente.EstadoHttp,
            existente.FechaCreacion);
    }

    private Task<RegistroIdempotencia?> BuscarRegistroAsync(
        string clave,
        string operacion,
        CancellationToken cancellationToken)
        => _contexto.RegistrosIdempotencia
            .AsNoTracking()
            .SingleOrDefaultAsync(
                registro => registro.ClaveIdempotencia == clave && registro.Operacion == operacion,
                cancellationToken);

    private static ResultadoIdempotente<TResponse> ConstruirReintento<TResponse>(
        RegistroIdempotencia registro,
        string clave,
        string operacion,
        string huellaPayload)
        where TResponse : class
    {
        if (!string.Equals(registro.HuellaPayload, huellaPayload, StringComparison.Ordinal))
        {
            throw new IdempotencyKeyConflictoException(clave, operacion);
        }

        var respuesta = JsonSerializer.Deserialize<TResponse>(registro.RespuestaJson, _opcionesJson)
            ?? throw new InvalidOperationException(
                $"No fue posible deserializar la respuesta idempotente para '{operacion}'.");

        return new ResultadoIdempotente<TResponse>(respuesta, 200, EsReintento: true);
    }

    private static bool EsViolacionUnicaIdempotencia(DbUpdateException excepcion)
        => excepcion.InnerException is PostgresException pg
            && pg.SqlState == PostgresErrorCodes.UniqueViolation
            && string.Equals(
                pg.ConstraintName,
                RegistroIdempotenciaConfiguracion.IndiceUnicoClaveOperacion,
                StringComparison.OrdinalIgnoreCase);
}
