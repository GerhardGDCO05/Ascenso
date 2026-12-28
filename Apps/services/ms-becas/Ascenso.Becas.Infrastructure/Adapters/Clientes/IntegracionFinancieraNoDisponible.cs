using Ascenso.Becas.Application.Excepciones;
using Ascenso.Becas.Application.Otorgamiento.Puertos;
using Ascenso.Becas.Application.Pausas.Puertos;

namespace Ascenso.Becas.Infrastructure.Adapters.Clientes;

public sealed class MovimientoPresupuestoProgramaNoDisponible : IMovimientoPresupuestoPrograma
{
    public Task AsegurarDisponibleAsync(CancellationToken cancellationToken = default)
        => throw new DependenciaNoDisponibleException("MS-PRG: movimientos-presupuesto");

    public Task RegistrarAsync(MovimientoPresupuestoPrograma movimiento,
        CancellationToken cancellationToken = default)
        => throw new DependenciaNoDisponibleException("MS-PRG: movimientos-presupuesto");

    public Task<ResultadoMovimientoPresupuesto?> ConsultarAsync(Guid programaBecaId,
        string claveIdempotencia, CancellationToken cancellationToken = default)
        => throw new DependenciaNoDisponibleException("MS-PRG: movimientos-presupuesto");
}

public sealed class CuentaInstitucionalProgramaNoDisponible : ICuentaInstitucionalPrograma
{
    public Task<string?> ObtenerSnapshotCifradoAsync(Guid programaBecaId,
        Guid periodoAcademicoId, Guid costoMatriculaReferenciaId, CancellationToken cancellationToken = default)
        => throw new DependenciaNoDisponibleException("MS-PRG: cuenta institucional");
}

/// <summary>Doblez de fallo cerrado mientras MS-PRG no confirme la política.</summary>
public sealed class PoliticaPausaProgramaNoDisponible : IConfiguracionPausaPrograma
{
    public Task<ConfiguracionPausaPrograma?> ObtenerAsync(Guid programaBecaId,
        Guid periodoAcademicoId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        throw new DependenciaNoDisponibleException("MS-PRG: política de pausa");
    }
}
