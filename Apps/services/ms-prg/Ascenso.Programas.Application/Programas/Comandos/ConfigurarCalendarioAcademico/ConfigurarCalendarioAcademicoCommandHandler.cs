using Ascenso.Programas.Application.Convocatorias.Abstracciones;
using Ascenso.Programas.Application.Programas.DTOs;
using Ascenso.Programas.Domain.Excepciones;
using Ascenso.Programas.Domain.Interfaces;
using FluentValidation;

namespace Ascenso.Programas.Application.Programas.Comandos.ConfigurarCalendarioAcademico;

public sealed class ConfigurarCalendarioAcademicoCommandHandler
{
    private readonly IProgramaBecaRepository _programaRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<ConfigurarCalendarioAcademicoCommand> _validador;
    private readonly IRelojConvocatorias _reloj;

    public ConfigurarCalendarioAcademicoCommandHandler(
        IProgramaBecaRepository programaRepository,
        IUnitOfWork unitOfWork,
        IValidator<ConfigurarCalendarioAcademicoCommand> validador,
        IRelojConvocatorias reloj)
    {
        _programaRepository = programaRepository ?? throw new ArgumentNullException(nameof(programaRepository));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _validador = validador ?? throw new ArgumentNullException(nameof(validador));
        _reloj = reloj ?? throw new ArgumentNullException(nameof(reloj));
    }

    public async Task<CalendarioAcademicoConfiguradoDto> HandleAsync(
        ConfigurarCalendarioAcademicoCommand comando,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        await _validador.ValidateAndThrowAsync(comando, cancellationToken);

        var programa = await _programaRepository.ObtenerPorIdAsync(comando.ProgramaBecaId, cancellationToken)
            ?? throw new ProgramaBecaNoEncontradoException(comando.ProgramaBecaId);

        var calendario = programa.ConfigurarCalendarioAcademico(
            comando.PeriodoAcademicoId,
            comando.FechaLimiteReporteAcademico,
            comando.VentanaRenovacionInicio,
            comando.VentanaRenovacionFin,
            comando.Activo,
            comando.UsuarioModificacionId,
            _reloj.Ahora,
            comando.PeriodoSiguienteId);

        await _unitOfWork.GuardarCambiosAsync(cancellationToken);

        return new CalendarioAcademicoConfiguradoDto(
            calendario.Id,
            calendario.ProgramaBecaId,
            calendario.PeriodoAcademicoId,
            calendario.FechaLimiteReporteAcademico,
            calendario.VentanaRenovacionInicio,
            calendario.VentanaRenovacionFin,
            calendario.Activo,
            calendario.PeriodoSiguienteId);
    }
}
