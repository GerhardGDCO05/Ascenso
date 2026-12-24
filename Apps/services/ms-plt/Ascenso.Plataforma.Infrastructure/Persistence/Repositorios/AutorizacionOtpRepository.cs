using Ascenso.Plataforma.Domain.Interfaces;
using Ascenso.Plataforma.Domain.SeguridadOtp.Agregados;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Plataforma.Infrastructure.Persistence.Repositorios;

internal sealed class AutorizacionOtpRepository : IAutorizacionOtpRepository
{
    private readonly PlataformaDbContext _dbContext;

    public AutorizacionOtpRepository(PlataformaDbContext dbContext)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        _dbContext = dbContext;
    }

    public async Task<AutorizacionOTP?> ObtenerPorIdConBloqueoAsync(
        Guid autorizacionOtpId,
        CancellationToken ct = default)
    {
        if (autorizacionOtpId == Guid.Empty)
        {
            return null;
        }

        // Guardrail PostgreSQL: ejecutar .ToListAsync(ct) directamente sobre FromSqlInterpolated con FOR UPDATE
        // sin encadenar .Where() ni .OrderBy() para evitar subconsultas que rompan el bloqueo pesimista.
        var filas = await _dbContext.AutorizacionesOtp
            .FromSqlInterpolated($"SELECT * FROM plataforma.autorizaciones_otp WHERE id = {autorizacionOtpId} FOR UPDATE")
            .ToListAsync(ct);

        return filas.SingleOrDefault();
    }

    public Task<AutorizacionOTP?> ObtenerPorClaveIdempotenciaAsync(
        string claveIdempotencia,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(claveIdempotencia))
        {
            return Task.FromResult<AutorizacionOTP?>(null);
        }

        var claveNormalizada = claveIdempotencia.Trim();

        return _dbContext.AutorizacionesOtp
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.ClaveIdempotencia == claveNormalizada, ct);
    }

    public Task<AutorizacionOTP?> ObtenerPorIdSoloLecturaAsync(
        Guid autorizacionOtpId,
        CancellationToken ct = default)
    {
        if (autorizacionOtpId == Guid.Empty)
        {
            return Task.FromResult<AutorizacionOTP?>(null);
        }

        return _dbContext.AutorizacionesOtp
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == autorizacionOtpId, ct);
    }

    public Task<bool> ExisteBloqueoVigenteUsuarioAsync(
        Guid usuarioId,
        DateTimeOffset ahoraUtc,
        CancellationToken ct = default)
    {
        if (usuarioId == Guid.Empty)
        {
            return Task.FromResult(false);
        }

        var instanteUtc = ahoraUtc.ToUniversalTime();

        return _dbContext.AutorizacionesOtp
            .AsNoTracking()
            .AnyAsync(
                a => a.UsuarioId == usuarioId
                    && a.BloqueadoHasta != null
                    && a.BloqueadoHasta > instanteUtc,
                ct);
    }

    public async Task AgregarAsync(
        AutorizacionOTP autorizacion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(autorizacion);
        await _dbContext.AutorizacionesOtp.AddAsync(autorizacion, ct);
    }
}
