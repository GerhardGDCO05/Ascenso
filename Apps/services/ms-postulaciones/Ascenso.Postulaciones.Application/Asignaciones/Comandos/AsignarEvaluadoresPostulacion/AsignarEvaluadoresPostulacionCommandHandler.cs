using Ascenso.Postulaciones.Application.Asignaciones.DTOs;
using Ascenso.Postulaciones.Application.Common;
using Ascenso.Postulaciones.Application.IntegracionEventos;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Domain.Asignaciones.Servicios;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using FluentValidation;

namespace Ascenso.Postulaciones.Application.Asignaciones.Comandos.AsignarEvaluadoresPostulacion;

public sealed class AsignarEvaluadoresPostulacionCommandHandler
{
    private static readonly IReadOnlyDictionary<Guid, int> _cargaVacia =
        new Dictionary<Guid, int>();

    private readonly IUsuarioActual _usuarioActual;
    private readonly IComiteEvaluadorRepository _comiteRepository;
    private readonly IPostulacionRepository _postulacionRepository;
    private readonly IAsignacionEvaluacionRepository _asignacionRepository;
    private readonly IExcepcionEvaluadorUnicoRepository _excepcionRepository;
    private readonly IConflictoInteresRepository _conflictoRepository;
    private readonly IPublicadorEventosComite _publicadorEventosComite;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<AsignarEvaluadoresPostulacionCommand> _validator;
    private readonly TimeProvider _timeProvider;

    public AsignarEvaluadoresPostulacionCommandHandler(
        IUsuarioActual usuarioActual,
        IComiteEvaluadorRepository comiteRepository,
        IPostulacionRepository postulacionRepository,
        IAsignacionEvaluacionRepository asignacionRepository,
        IExcepcionEvaluadorUnicoRepository excepcionRepository,
        IConflictoInteresRepository conflictoRepository,
        IPublicadorEventosComite publicadorEventosComite,
        IUnitOfWork unitOfWork,
        IValidator<AsignarEvaluadoresPostulacionCommand> validator,
        TimeProvider timeProvider)
    {
        _usuarioActual = usuarioActual ?? throw new ArgumentNullException(nameof(usuarioActual));
        _comiteRepository = comiteRepository ?? throw new ArgumentNullException(nameof(comiteRepository));
        _postulacionRepository = postulacionRepository ?? throw new ArgumentNullException(nameof(postulacionRepository));
        _asignacionRepository = asignacionRepository ?? throw new ArgumentNullException(nameof(asignacionRepository));
        _excepcionRepository = excepcionRepository ?? throw new ArgumentNullException(nameof(excepcionRepository));
        _conflictoRepository = conflictoRepository ?? throw new ArgumentNullException(nameof(conflictoRepository));
        _publicadorEventosComite = publicadorEventosComite
            ?? throw new ArgumentNullException(nameof(publicadorEventosComite));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public async Task<AsignacionesPostulacionDto> HandleAsync(
        AsignarEvaluadoresPostulacionCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var usuarioId = _usuarioActual.ObtenerUsuarioIdRequerido();

        var comite = await _comiteRepository
            .ObtenerPorIdAsync(command.ComiteId, cancellationToken)
            ?? throw new ComiteNoEncontradoException();

        var postulacion = await _postulacionRepository
            .ObtenerPorIdAsync(command.PostulacionId, cancellationToken)
            ?? throw new PostulacionNoEncontradaException(
                $"No existe la postulación '{command.PostulacionId}'.");

        if (postulacion.ConvocatoriaId != comite.ConvocatoriaId)
        {
            throw new AsignacionEvaluacionInvalidaException(
                "La postulación no pertenece a la convocatoria del comité evaluador.");
        }

        if (postulacion.Estado != EstadoPostulacion.EnEvaluacion)
        {
            throw new PostulacionNoEnEvaluacionException(
                $"La postulación '{command.PostulacionId}' debe encontrarse en estado EN_EVALUACION para asignar evaluadores.");
        }

        var vigentes = await _asignacionRepository
            .ListarVigentesPorPostulacionAsync(command.PostulacionId, cancellationToken);

        var excepcion = await _excepcionRepository
            .ObtenerPorPostulacionAsync(command.PostulacionId, cancellationToken);

        var usuariosConConflicto = await _conflictoRepository
            .ListarUsuariosConConflictoPorPostulacionAsync(command.PostulacionId, cancellationToken);

        var minimoEvaluadores = excepcion is not null
            ? ServicioAsignacionEvaluadores.MinimoEvaluadoresConExcepcion
            : ServicioAsignacionEvaluadores.MinimoEvaluadoresVigentes;

        var cargaPorMiembro = command.CantidadEvaluadores.HasValue
            ? await _asignacionRepository.ObtenerCargaPorMiembroAsync(comite.Id, cancellationToken)
            : _cargaVacia;

        var ahora = _timeProvider.GetUtcNow();
        var nuevasAsignaciones = ServicioAsignacionEvaluadores.Asignar(
            comite,
            command.PostulacionId,
            command.UsuariosEvaluadoresIds,
            command.CantidadEvaluadores,
            vigentes,
            cargaPorMiembro,
            ahora,
            command.FechaLimiteEvaluacion,
            usuarioId,
            minimoEvaluadores,
            usuariosConConflicto);

        await _asignacionRepository.AgregarRangoAsync(nuevasAsignaciones, cancellationToken);

        var conflictosPendientes = await _conflictoRepository
            .ListarPendientesReemplazoPorPostulacionAsync(command.PostulacionId, cancellationToken);

        if (conflictosPendientes.Count > 0)
        {
            var pendientesOrdenados = conflictosPendientes
                .OrderBy(conflicto => conflicto.FechaDeclaracion)
                .ThenBy(conflicto => conflicto.Id)
                .ToList();

            var cantidadACerrar = Math.Min(pendientesOrdenados.Count, nuevasAsignaciones.Count);
            for (var indice = 0; indice < cantidadACerrar; indice++)
            {
                pendientesOrdenados[indice].MarcarReemplazado(
                    nuevasAsignaciones[indice].Id,
                    ahora,
                    usuarioId);
            }
        }

        await _unitOfWork.GuardarCambiosAsync(cancellationToken);

        var codigoExpediente = EvaluadoresAsignadosAPostulacionPayload.NormalizarCodigoExpediente(
            postulacion.CodigoPostulacion,
            command.PostulacionId);

        var payload = new EvaluadoresAsignadosAPostulacionPayload
        {
            ConvocatoriaId = comite.ConvocatoriaId,
            ProgramaBecaId = comite.ProgramaBecaId,
            NombrePrograma = comite.Nombre,
            FechaLimiteEvaluacion = EvaluadoresAsignadosAPostulacionPayload.ConvertirFechaLimiteCaracas(
                command.FechaLimiteEvaluacion),
            Motivo = conflictosPendientes.Count > 0
                ? EvaluadoresAsignadosAPostulacionPayload.MotivoReasignacionConflicto
                : EvaluadoresAsignadosAPostulacionPayload.MotivoAsignacionInicial,
            Asignaciones = nuevasAsignaciones
                .Select(asignacion => new AsignacionEvaluadorPayload
                {
                    AsignacionEvaluacionId = asignacion.Id,
                    EvaluadorId = asignacion.UsuarioEvaluadorId,
                    CodigoExpediente = codigoExpediente
                })
                .ToArray()
        };

        await _publicadorEventosComite.PublicarEvaluadoresAsignadosAsync(payload, cancellationToken);

        return new AsignacionesPostulacionDto(
            command.PostulacionId,
            nuevasAsignaciones.Select(asignacion => asignacion.ADto()).ToArray());
    }
}
