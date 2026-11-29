using Ascenso.Postulaciones.Application.Auditoria.Eventos;
using Ascenso.Postulaciones.Application.Auditoria.Interfaces;
using Ascenso.Postulaciones.Application.Common;
using Ascenso.Postulaciones.Application.ConflictosInteres.DTOs;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Domain.ConflictosInteres.Agregados;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using FluentValidation;

namespace Ascenso.Postulaciones.Application.ConflictosInteres.Comandos.AsignarDelegadoConflictoInteres;

public sealed class AsignarDelegadoConflictoInteresCommandHandler
{
    private readonly IUsuarioActual _usuarioActual;
    private readonly IConflictoInteresRepository _conflictoRepository;
    private readonly IVerificadorConflictoInteresDecisor _verificadorConflictoInteres;
    private readonly IPublicadorAuditoria _publicadorAuditoria;
    private readonly IRegistradorFalloAuditoria _registradorFalloAuditoria;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<AsignarDelegadoConflictoInteresCommand> _validator;
    private readonly TimeProvider _timeProvider;

    public AsignarDelegadoConflictoInteresCommandHandler(
        IUsuarioActual usuarioActual,
        IConflictoInteresRepository conflictoRepository,
        IVerificadorConflictoInteresDecisor verificadorConflictoInteres,
        IPublicadorAuditoria publicadorAuditoria,
        IRegistradorFalloAuditoria registradorFalloAuditoria,
        IUnitOfWork unitOfWork,
        IValidator<AsignarDelegadoConflictoInteresCommand> validator,
        TimeProvider timeProvider)
    {
        _usuarioActual = usuarioActual ?? throw new ArgumentNullException(nameof(usuarioActual));
        _conflictoRepository = conflictoRepository ?? throw new ArgumentNullException(nameof(conflictoRepository));
        _verificadorConflictoInteres = verificadorConflictoInteres
            ?? throw new ArgumentNullException(nameof(verificadorConflictoInteres));
        _publicadorAuditoria = publicadorAuditoria ?? throw new ArgumentNullException(nameof(publicadorAuditoria));
        _registradorFalloAuditoria = registradorFalloAuditoria
            ?? throw new ArgumentNullException(nameof(registradorFalloAuditoria));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public async Task<ConflictoInteresDto> HandleAsync(
        AsignarDelegadoConflictoInteresCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var usuarioActorId = _usuarioActual.ObtenerUsuarioIdRequerido();

        var conflicto = await _conflictoRepository
            .ObtenerParaActualizarPorIdAsync(command.ConflictoInteresId, cancellationToken);

        if (conflicto is null || conflicto.PostulacionId != command.PostulacionId)
        {
            throw new ConflictoInteresNoEncontradoException();
        }

        if (conflicto.UsuarioDeclaranteId == usuarioActorId
            || await _verificadorConflictoInteres.TieneConflictoEnPostulacionesAsync(
                conflicto.ConvocatoriaId,
                usuarioActorId,
                [conflicto.PostulacionId],
                cancellationToken))
        {
            throw new ConflictoInteresDecisorDelegacionException();
        }

        var delegadoTieneConflicto = await _conflictoRepository
            .ExisteAsync(command.UsuarioDelegadoId, conflicto.PostulacionId, cancellationToken);

        var ahora = _timeProvider.GetUtcNow();
        conflicto.AsignarDelegado(
            command.UsuarioDelegadoId,
            command.TipoDelegado,
            ahora,
            usuarioActorId,
            delegadoTieneConflicto);

        await _unitOfWork.GuardarCambiosAsync(cancellationToken);

        var ipOrigenActor = string.IsNullOrWhiteSpace(command.IpOrigen)
            ? null
            : command.IpOrigen.Trim();

        await PublicarAuditoriaDelegacionSinRevertirAsync(
            conflicto,
            usuarioActorId,
            ipOrigenActor,
            cancellationToken);

        return conflicto.ADto();
    }

    private async Task PublicarAuditoriaDelegacionSinRevertirAsync(
        ConflictoInteres conflicto,
        Guid usuarioActorId,
        string? ipOrigenActor,
        CancellationToken cancellationToken)
    {
        var evento = new EventoDelegadoConflictoAsignado(
            EventoDelegadoConflictoAsignado.NombreAccion,
            conflicto.Id,
            conflicto.PostulacionId,
            conflicto.ConvocatoriaId,
            usuarioActorId,
            conflicto.RolDeclarante.ACodigo(),
            conflicto.MotivoJustificado,
            ipOrigenActor,
            conflicto.EstadoSeguimiento.ACodigo(),
            conflicto.UsuarioReemplazoDelegadoId!.Value,
            conflicto.TipoDelegado!.Value.ACodigo(),
            conflicto.FechaDelegacion!.Value);

        try
        {
            await _publicadorAuditoria.PublicarDelegadoConflictoAsignadoAsync(evento, cancellationToken);
        }
        catch (Exception excepcion) when (excepcion is not OperationCanceledException)
        {
            _registradorFalloAuditoria.RegistrarErrorPublicacion(
                EventoDelegadoConflictoAsignado.NombreAccion,
                conflicto.Id,
                excepcion);
        }
    }
}
