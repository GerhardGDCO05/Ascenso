using Ascenso.Postulaciones.Application.Common;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Application.Rubricas.DTOs;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using FluentValidation;

namespace Ascenso.Postulaciones.Application.Rubricas.Comandos.ClonarRubrica;

public sealed class ClonarRubricaCommandHandler
{
    private readonly IUsuarioActual _usuarioActual;
    private readonly IRubricaRepository _rubricaRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<ClonarRubricaCommand> _validator;
    private readonly TimeProvider _timeProvider;

    public ClonarRubricaCommandHandler(
        IUsuarioActual usuarioActual,
        IRubricaRepository rubricaRepository,
        IUnitOfWork unitOfWork,
        IValidator<ClonarRubricaCommand> validator,
        TimeProvider timeProvider)
    {
        _usuarioActual = usuarioActual ?? throw new ArgumentNullException(nameof(usuarioActual));
        _rubricaRepository = rubricaRepository ?? throw new ArgumentNullException(nameof(rubricaRepository));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public async Task<RubricaDto> HandleAsync(
        ClonarRubricaCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var usuarioId = _usuarioActual.ObtenerUsuarioIdRequerido();

        var rubricaOrigen = await _rubricaRepository.ObtenerPorIdAsync(
            command.RubricaOrigenId,
            cancellationToken)
            ?? throw new RubricaNoEncontradaException();

        var programaDestinoId = command.ProgramaBecaDestinoId ?? rubricaOrigen.ProgramaBecaId;

        var rubricaClonada = rubricaOrigen.Clonar(
            command.ConvocatoriaDestinoId,
            command.ProgramaBecaDestinoId,
            command.Nombre,
            _timeProvider.GetUtcNow(),
            usuarioId);

        if (await _rubricaRepository.ExistePorProgramaYConvocatoriaAsync(
                programaDestinoId,
                command.ConvocatoriaDestinoId,
                cancellationToken))
        {
            throw new RubricaDuplicadaException();
        }

        await _rubricaRepository.AgregarAsync(rubricaClonada, cancellationToken);
        await _unitOfWork.GuardarCambiosAsync(cancellationToken);

        return rubricaClonada.ADto();
    }
}
