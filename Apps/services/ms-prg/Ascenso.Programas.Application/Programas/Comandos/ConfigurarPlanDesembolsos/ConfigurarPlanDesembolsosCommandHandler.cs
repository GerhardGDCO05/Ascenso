using Ascenso.Programas.Application.Convocatorias.Abstracciones;
using Ascenso.Programas.Application.Programas.DTOs;
using Ascenso.Programas.Domain.Enums;
using Ascenso.Programas.Domain.Excepciones;
using Ascenso.Programas.Domain.Interfaces;
using Ascenso.Programas.Domain.Programas.Entidades;
using FluentValidation;

namespace Ascenso.Programas.Application.Programas.Comandos.ConfigurarPlanDesembolsos;

public sealed class ConfigurarPlanDesembolsosCommandHandler
{
    private readonly IProgramaBecaRepository _programaRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<ConfigurarPlanDesembolsosCommand> _validador;
    private readonly IRelojConvocatorias _reloj;

    public ConfigurarPlanDesembolsosCommandHandler(
        IProgramaBecaRepository programaRepository,
        IUnitOfWork unitOfWork,
        IValidator<ConfigurarPlanDesembolsosCommand> validador,
        IRelojConvocatorias reloj)
    {
        _programaRepository = programaRepository ?? throw new ArgumentNullException(nameof(programaRepository));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _validador = validador ?? throw new ArgumentNullException(nameof(validador));
        _reloj = reloj ?? throw new ArgumentNullException(nameof(reloj));
    }

    public async Task<PlanDesembolsoConfiguradoDto> HandleAsync(
        ConfigurarPlanDesembolsosCommand comando,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        await _validador.ValidateAndThrowAsync(comando, cancellationToken);

        var programa = await _programaRepository.ObtenerPorIdAsync(comando.ProgramaBecaId, cancellationToken)
            ?? throw new ProgramaBecaNoEncontradoException(comando.ProgramaBecaId);

        var frecuencia = CodigoEnum.DesdeCodigo<FrecuenciaDesembolso>(comando.Frecuencia);
        var destinatario = CodigoEnum.DesdeCodigo<DestinatarioPago>(comando.Destinatario);
        var definiciones = comando.Cuotas
            .Select(cuota => new DefinicionCuotaPlanDesembolso(
                cuota.NumeroCuota,
                cuota.FechaProgramada,
                cuota.Monto))
            .ToArray();

        var plan = programa.ConfigurarPlanDesembolsos(
            comando.PeriodoAcademicoId,
            frecuencia,
            destinatario,
            comando.FechaInicio,
            comando.FechaFin,
            definiciones,
            comando.Activo,
            comando.UsuarioModificacionId,
            _reloj.Ahora,
            comando.CostoMatriculaReferenciaId,
            comando.RequiereNuevaFirma,
            comando.UrlPlantillaCompromiso);

        await _unitOfWork.GuardarCambiosAsync(cancellationToken);

        var cuotasDto = plan.Cuotas
            .OrderBy(cuota => cuota.NumeroCuota)
            .Select(cuota => new CuotaPlanDesembolsoInternoDto(
                cuota.NumeroCuota,
                cuota.FechaProgramada,
                cuota.Monto))
            .ToArray();

        return new PlanDesembolsoConfiguradoDto(
            plan.Id,
            plan.ProgramaBecaId,
            plan.PeriodoAcademicoId,
            plan.Frecuencia.ACodigo(),
            plan.Destinatario.ACodigo(),
            plan.FechaInicio,
            plan.FechaFin,
            plan.Activo,
            cuotasDto,
            plan.CostoMatriculaReferenciaId,
            plan.RequiereNuevaFirma,
            plan.UrlPlantillaCompromiso);
    }
}
