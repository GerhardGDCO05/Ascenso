using Ascenso.Programas.Application.Convocatorias.Abstracciones;
using Ascenso.Programas.Application.Convocatorias.DTOs;
using Ascenso.Programas.Application.Convocatorias.Servicios;
using Ascenso.Programas.Domain.Enums;
using Ascenso.Programas.Domain.Excepciones;
using Ascenso.Programas.Domain.Interfaces;
using FluentValidation;

namespace Ascenso.Programas.Application.Convocatorias.Comandos.EditarDocumentoRequerido;

public sealed class EditarDocumentoRequeridoCommandHandler
{
    private readonly IConvocatoriaRepository _convocatoriaRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IRelojConvocatorias _reloj;
    private readonly IValidator<EditarDocumentoRequeridoCommand> _validator;

    public EditarDocumentoRequeridoCommandHandler(
        IConvocatoriaRepository convocatoriaRepository,
        IUnitOfWork unitOfWork,
        IRelojConvocatorias reloj,
        IValidator<EditarDocumentoRequeridoCommand> validator)
    {
        _convocatoriaRepository = convocatoriaRepository ?? throw new ArgumentNullException(nameof(convocatoriaRepository));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _reloj = reloj ?? throw new ArgumentNullException(nameof(reloj));
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
    }

    public async Task<DocumentoRequeridoDto> HandleAsync(
        EditarDocumentoRequeridoCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var convocatoria = await _convocatoriaRepository.ObtenerPorIdAsync(command.ConvocatoriaId, cancellationToken)
            ?? throw new ConvocatoriaNoEncontradaException(command.ConvocatoriaId);

        VerificadorAlcancePrograma.AsegurarAcceso(
            convocatoria.ProgramaBecaId,
            command.EsAccesoGlobal,
            command.ProgramasAutorizados);

        if (command.VersionEsperada.HasValue && convocatoria.Version != command.VersionEsperada.Value)
        {
            throw new ExcepcionConflictoConcurrencia();
        }

        if (convocatoria.Estado != EstadoConvocatoria.Borrador)
        {
            throw new ConvocatoriaNoEditableException(convocatoria.Id, convocatoria.Estado);
        }

        var documento = convocatoria.EditarDocumento(
            command.DocumentoId,
            command.TipoDocumento,
            command.Nombre,
            command.Descripcion,
            command.Obligatorio,
            command.TiposMimePermitidos,
            command.TamanioMaximoMb,
            command.UsuarioModificacionId,
            _reloj.Ahora);

        _convocatoriaRepository.Actualizar(convocatoria);
        await _unitOfWork.GuardarCambiosAsync(cancellationToken);

        return ConvocatoriaMapeador.ADto(documento);
    }
}
