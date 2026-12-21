using Ascenso.Auditoria.Application.AuditoriaExterna.Consultas;
using Ascenso.Auditoria.Domain.AuditoriaExterna.Agregados;
using Ascenso.Auditoria.Domain.Excepciones;
using Ascenso.Auditoria.Domain.Interfaces;

namespace Ascenso.Auditoria.Application.AuditoriaExterna.Comandos;

/// <summary>
/// Crea una plantilla de exportación para auditoría externa (HU-36A).
/// </summary>
public sealed record CrearPlantillaExportacionCommand(ParametrosExportacion Parametros, Guid UsuarioId);

/// <summary>
/// Reemplaza los parámetros de una plantilla activa (HU-36A).
/// </summary>
public sealed record ActualizarPlantillaExportacionCommand(Guid PlantillaId, ParametrosExportacion Parametros, Guid UsuarioId);

/// <summary>
/// Desactiva una plantilla; se conserva para la trazabilidad (HU-36A).
/// </summary>
public sealed record DesactivarPlantillaExportacionCommand(Guid PlantillaId, Guid UsuarioId);

/// <summary>
/// Comandos de las plantillas de exportación. El nombre de una plantilla activa es único.
/// </summary>
public sealed class PlantillasExportacionCommandHandler
{
    private readonly IPlantillaExportacionRepository _repositorio;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public PlantillasExportacionCommandHandler(
        IPlantillaExportacionRepository repositorio,
        IUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _repositorio = repositorio ?? throw new ArgumentNullException(nameof(repositorio));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public async Task<PlantillaExportacionDto> HandleAsync(CrearPlantillaExportacionCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var plantilla = PlantillaExportacionAuditoria.Crear(command.Parametros, command.UsuarioId, _timeProvider.GetUtcNow());

        await _unitOfWork.EjecutarEnTransaccionAsync(
            async token =>
            {
                await ExigirNombreLibreAsync(plantilla.NombrePlantilla, null, token);
                await _repositorio.AgregarAsync(plantilla, token);
            },
            cancellationToken);

        return PlantillaExportacionDto.Desde(plantilla);
    }

    public async Task<PlantillaExportacionDto> HandleAsync(ActualizarPlantillaExportacionCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        PlantillaExportacionAuditoria? plantilla = null;
        await _unitOfWork.EjecutarEnTransaccionAsync(
            async token =>
            {
                plantilla = await ObtenerAsync(command.PlantillaId, token);
                plantilla.Actualizar(command.Parametros, command.UsuarioId, _timeProvider.GetUtcNow());
                await ExigirNombreLibreAsync(plantilla.NombrePlantilla, plantilla.Id, token);
            },
            cancellationToken);

        return PlantillaExportacionDto.Desde(plantilla!);
    }

    public Task HandleAsync(DesactivarPlantillaExportacionCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        return _unitOfWork.EjecutarEnTransaccionAsync(
            async token =>
            {
                var plantilla = await ObtenerAsync(command.PlantillaId, token);
                plantilla.Desactivar(command.UsuarioId, _timeProvider.GetUtcNow());
            },
            cancellationToken);
    }

    private async Task<PlantillaExportacionAuditoria> ObtenerAsync(Guid id, CancellationToken cancellationToken)
        => await _repositorio.ObtenerPorIdAsync(id, cancellationToken)
            ?? throw new PlantillaExportacionNoEncontradaException(id);

    private async Task ExigirNombreLibreAsync(string nombre, Guid? excluirId, CancellationToken cancellationToken)
    {
        if (await _repositorio.ExisteActivaConNombreAsync(nombre, excluirId, cancellationToken))
        {
            throw new PlantillaExportacionDuplicadaException(nombre);
        }
    }
}
