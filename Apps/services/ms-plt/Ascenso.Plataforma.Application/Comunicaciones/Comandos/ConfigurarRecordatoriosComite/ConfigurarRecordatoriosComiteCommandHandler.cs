using Ascenso.Plataforma.Application.Common;
using Ascenso.Plataforma.Application.Comunicaciones.DTOs;
using Ascenso.Plataforma.Application.Interfaces;
using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Comunicaciones.Agregados;
using Ascenso.Plataforma.Domain.Comunicaciones.Enums;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Interfaces;
using FluentValidation;

namespace Ascenso.Plataforma.Application.Comunicaciones.Comandos.ConfigurarRecordatoriosComite;

/// <summary>
/// Crea o actualiza la configuración de días de anticipación de recordatorios del comité para un programa (HU 31.2).
/// </summary>
public sealed class ConfigurarRecordatoriosComiteCommandHandler
{
    private readonly IConfiguracionRecordatorioRepository _configuracionRepository;
    private readonly IValidadorProgramasClient _validadorProgramas;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IUsuarioActual _usuarioActual;
    private readonly IValidator<ConfigurarRecordatoriosComiteCommand> _validator;
    private readonly TimeProvider _timeProvider;

    public ConfigurarRecordatoriosComiteCommandHandler(
        IConfiguracionRecordatorioRepository configuracionRepository,
        IValidadorProgramasClient validadorProgramas,
        IUnitOfWork unitOfWork,
        IUsuarioActual usuarioActual,
        IValidator<ConfigurarRecordatoriosComiteCommand> validator,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(configuracionRepository);
        ArgumentNullException.ThrowIfNull(validadorProgramas);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(usuarioActual);
        ArgumentNullException.ThrowIfNull(validator);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _configuracionRepository = configuracionRepository;
        _validadorProgramas = validadorProgramas;
        _unitOfWork = unitOfWork;
        _usuarioActual = usuarioActual;
        _validator = validator;
        _timeProvider = timeProvider;
    }

    public async Task<ConfiguracionRecordatorioDto> EjecutarAsync(
        ConfigurarRecordatoriosComiteCommand command,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var actorId = _usuarioActual.ObtenerUsuarioIdRequerido();
        await _validator.ValidateAndThrowAsync(command, ct);

        try
        {
            await _validadorProgramas.ValidarExistenciaProgramasAsync([command.ProgramaBecaId], ct);
        }
        catch (ProgramaNoEncontradoException)
        {
            throw new ProgramaNoEncontradoException([command.ProgramaBecaId], estadoHttp: 404);
        }

        var ahoraUtc = _timeProvider.GetUtcNow();
        var activo = command.Activo ?? true;
        var existente = await _configuracionRepository.ObtenerPorProgramaYTipoAsync(
            command.ProgramaBecaId,
            TipoPlazoVencimiento.EvaluacionComite,
            ct);

        if (existente is null)
        {
            existente = ConfiguracionRecordatorio.Crear(
                UuidV7.Nuevo(ahoraUtc),
                command.ProgramaBecaId,
                TipoPlazoVencimiento.EvaluacionComite,
                command.DiasAnticipacion!,
                activo,
                actorId,
                ahoraUtc);

            await _configuracionRepository.AgregarAsync(existente, ct);
        }
        else
        {
            existente.ActualizarDias(command.DiasAnticipacion!, activo, actorId, ahoraUtc);
        }

        await _unitOfWork.GuardarCambiosAsync(ct);
        return ComunicacionesMapeador.Mapear(existente);
    }
}
