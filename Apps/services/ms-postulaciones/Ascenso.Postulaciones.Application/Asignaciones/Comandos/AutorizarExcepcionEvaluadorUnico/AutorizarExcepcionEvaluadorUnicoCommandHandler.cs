using Ascenso.Postulaciones.Application.Asignaciones.DTOs;
using Ascenso.Postulaciones.Application.Common;
using Ascenso.Postulaciones.Application.Consolidacion.Interfaces;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Domain.Asignaciones.Servicios;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Postulaciones.Application.Asignaciones.Comandos.AutorizarExcepcionEvaluadorUnico;

public sealed class AutorizarExcepcionEvaluadorUnicoCommandHandler
{
    private readonly IUsuarioActual _usuarioActual;
    private readonly IExcepcionEvaluadorUnicoRepository _excepcionRepository;
    private readonly IAsignacionEvaluacionRepository _asignacionRepository;
    private readonly IConsolidadorPostulacionEvaluacion _consolidadorPostulacion;
    private readonly IVerificadorConflictoInteresDecisor _verificadorConflictoInteres;
    private readonly IConsultaContextoConflictoInteresRepository _consultaContextoRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<AutorizarExcepcionEvaluadorUnicoCommand> _validator;
    private readonly TimeProvider _timeProvider;

    [ActivatorUtilitiesConstructor]
    public AutorizarExcepcionEvaluadorUnicoCommandHandler(
        IUsuarioActual usuarioActual,
        IExcepcionEvaluadorUnicoRepository excepcionRepository,
        IAsignacionEvaluacionRepository asignacionRepository,
        IConsolidadorPostulacionEvaluacion consolidadorPostulacion,
        IVerificadorConflictoInteresDecisor verificadorConflictoInteres,
        IConsultaContextoConflictoInteresRepository consultaContextoRepository,
        IUnitOfWork unitOfWork,
        IValidator<AutorizarExcepcionEvaluadorUnicoCommand> validator,
        TimeProvider timeProvider)
    {
        _usuarioActual = usuarioActual ?? throw new ArgumentNullException(nameof(usuarioActual));
        _excepcionRepository = excepcionRepository ?? throw new ArgumentNullException(nameof(excepcionRepository));
        _asignacionRepository = asignacionRepository ?? throw new ArgumentNullException(nameof(asignacionRepository));
        _consolidadorPostulacion = consolidadorPostulacion ?? throw new ArgumentNullException(nameof(consolidadorPostulacion));
        _verificadorConflictoInteres = verificadorConflictoInteres
            ?? throw new ArgumentNullException(nameof(verificadorConflictoInteres));
        _consultaContextoRepository = consultaContextoRepository
            ?? throw new ArgumentNullException(nameof(consultaContextoRepository));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public AutorizarExcepcionEvaluadorUnicoCommandHandler(
        IUsuarioActual usuarioActual,
        IExcepcionEvaluadorUnicoRepository excepcionRepository,
        IAsignacionEvaluacionRepository asignacionRepository,
        IConsolidadorPostulacionEvaluacion consolidadorPostulacion,
        IUnitOfWork unitOfWork,
        IValidator<AutorizarExcepcionEvaluadorUnicoCommand> validator,
        TimeProvider timeProvider)
        : this(
            usuarioActual,
            excepcionRepository,
            asignacionRepository,
            consolidadorPostulacion,
            VerificadorSinConflictoInterno.Instancia,
            ConsultaContextoSinOperacion.Instancia,
            unitOfWork,
            validator,
            timeProvider)
    {
    }

    public async Task<ExcepcionEvaluadorUnicoDto> HandleAsync(
        AutorizarExcepcionEvaluadorUnicoCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var usuarioId = _usuarioActual.ObtenerUsuarioIdRequerido();

        var existente = await _excepcionRepository
            .ObtenerPorPostulacionAsync(command.PostulacionId, cancellationToken);

        var vigentes = await _asignacionRepository
            .ListarVigentesPorPostulacionAsync(command.PostulacionId, cancellationToken);

        var convocatoriaId = vigentes.Count > 0
            ? vigentes[0].ConvocatoriaId
            : await _consultaContextoRepository
                .ObtenerConvocatoriaIdPorPostulacionAsync(command.PostulacionId, cancellationToken);

        if (convocatoriaId.HasValue)
        {
            var tieneConflicto = await _verificadorConflictoInteres.TieneConflictoEnPostulacionesAsync(
                convocatoriaId.Value,
                usuarioId,
                [command.PostulacionId],
                cancellationToken);

            if (tieneConflicto)
            {
                throw new ConflictoInteresDecisorExcepcionEvaluadorUnicoException();
            }
        }

        var autorizacion = ServicioExcepcionEvaluadorUnico.Autorizar(
            command.PostulacionId,
            command.Justificacion,
            vigentes,
            yaAutorizada: existente is not null,
            _timeProvider.GetUtcNow(),
            usuarioId,
            UuidV7.Nuevo());

        await _excepcionRepository.AgregarAsync(autorizacion, cancellationToken);
        await _unitOfWork.GuardarCambiosAsync(cancellationToken);

        await _consolidadorPostulacion.IntentarConsolidarAutomaticamenteAsync(
            command.PostulacionId,
            cancellationToken);

        return autorizacion.ADto();
    }

    private sealed class VerificadorSinConflictoInterno : IVerificadorConflictoInteresDecisor
    {
        public static readonly VerificadorSinConflictoInterno Instancia = new();

        public Task<bool> TieneConflictoEnPostulacionesAsync(
            Guid convocatoriaId,
            Guid usuarioDecisorId,
            IReadOnlyCollection<Guid> postulacionIds,
            CancellationToken cancellationToken = default)
            => Task.FromResult(false);
    }

    private sealed class ConsultaContextoSinOperacion : IConsultaContextoConflictoInteresRepository
    {
        public static readonly ConsultaContextoSinOperacion Instancia = new();

        public Task<Guid?> ObtenerConvocatoriaIdPorPostulacionAsync(
            Guid postulacionId,
            CancellationToken cancellationToken = default)
            => Task.FromResult<Guid?>(null);
    }
}
