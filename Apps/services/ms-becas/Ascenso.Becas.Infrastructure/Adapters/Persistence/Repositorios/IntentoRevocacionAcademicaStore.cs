using Ascenso.Becas.Application.SeguimientoAcademico.Puertos;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Ascenso.Becas.Infrastructure.Adapters.Persistence.Repositorios;

/// <summary>Persiste el intento en una conexión independiente de la transacción de la beca.</summary>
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
        Guid autorizacionOtpId, Guid usuarioId,
        CancellationToken cancellationToken = default)
    {
        Validar(reporteId, autorizacionOtpId);
        if (becaId == Guid.Empty || usuarioId == Guid.Empty)
            throw new ArgumentException("La beca y el usuario son obligatorios.");
        await using var conexion = new NpgsqlConnection(_cadenaConexion);
        await conexion.OpenAsync(cancellationToken);
        await using var comando = new NpgsqlCommand("""
            INSERT INTO becas.intento_revocacion_academica
                (reporte_id, beca_id, autorizacion_otp_id, usuario_id, creado_en)
            VALUES (@reporte, @beca, @autorizacion, @usuario, @creado)
            ON CONFLICT (reporte_id) DO NOTHING
            """, conexion);
        comando.Parameters.AddWithValue("reporte", reporteId);
        comando.Parameters.AddWithValue("beca", becaId);
        comando.Parameters.AddWithValue("autorizacion", autorizacionOtpId);
        comando.Parameters.AddWithValue("usuario", usuarioId);
        comando.Parameters.AddWithValue("creado", DateTimeOffset.UtcNow);
        return await comando.ExecuteNonQueryAsync(cancellationToken) == 1;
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

    private static void Validar(Guid reporteId, Guid autorizacionOtpId)
    {
        if (reporteId == Guid.Empty || autorizacionOtpId == Guid.Empty)
            throw new ArgumentException("El reporte y la autorización OTP son obligatorios.");
    }
}
