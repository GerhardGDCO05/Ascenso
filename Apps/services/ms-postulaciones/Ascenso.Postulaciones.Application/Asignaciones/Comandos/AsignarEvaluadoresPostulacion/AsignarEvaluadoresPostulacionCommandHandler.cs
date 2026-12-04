using Ascenso.Postulaciones.Application.Asignaciones.DTOs;
using Ascenso.Postulaciones.Application.Common;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Domain.Asignaciones.Servicios;
using Ascenso.Postulaciones.Domain.ConflictosInteres.Agregados;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.Interfaces.Contratos;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Postulaciones.Application.Asignaciones.Comandos.AsignarEvaluadoresPostulacion;

public sealed class AsignarEvaluadoresPostulacionCommandHandler
{
    private static readonly IReadOnlyDictionary<Guid, int> _cargaVacia =
        new Dictionary<Guid, int>();

    private readonly IUsuarioActual _usuarioActual;
    private readonly IComiteEvaluadorRepository _comiteRepository;
    private readonly IAsignacionEvaluacionRepository _asignacionRepository;
    private readonly IExcepcionEvaluadorUnicoRepository _excepcionRepository;
    private readonly IConflictoInteresRepository _conflictoRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<AsignarEvaluadoresPostulacionCommand> _validator;
    private readonly TimeProvider _timeProvider;

    [ActivatorUtilitiesConstructor]
    public AsignarEvaluadoresPostulacionCommandHandler(
        IUsuarioActual usuarioActual,
        IComiteEvaluadorRepository comiteRepository,
        IAsignacionEvaluacionRepository asignacionRepository,
        IExcepcionEvaluadorUnicoRepository excepcionRepository,
        IConflictoInteresRepository conflictoRepository,
        IUnitOfWork unitOfWork,
        IValidator<AsignarEvaluadoresPostulacionCommand> validator,
        TimeProvider timeProvider)
    {
        _usuarioActual = usuarioActual ?? throw new ArgumentNullException(nameof(usuarioActual));
        _comiteRepository = comiteRepository ?? throw new ArgumentNullException(nameof(comiteRepository));
        _asignacionRepository = asignacionRepository ?? throw new ArgumentNullException(nameof(asignacionRepository));
        _excepcionRepository = excepcionRepository ?? throw new ArgumentNullException(nameof(excepcionRepository));
        _conflictoRepository = conflictoRepository ?? throw new ArgumentNullException(nameof(conflictoRepository));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public AsignarEvaluadoresPostulacionCommandHandler(
        IUsuarioActual usuarioActual,
        IComiteEvaluadorRepository comiteRepository,
        IAsignacionEvaluacionRepository asignacionRepository,
        IExcepcionEvaluadorUnicoRepository excepcionRepository,
        IUnitOfWork unitOfWork,
        IValidator<AsignarEvaluadoresPostulacionCommand> validator,
        TimeProvider timeProvider)
        : this(
            usuarioActual,
            comiteRepository,
            asignacionRepository,
            excepcionRepository,
            ConflictoInteresRepositoryVacioInterno.Instancia,
            unitOfWork,
            validator,
            timeProvider)
    {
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

        return new AsignacionesPostulacionDto(
            command.PostulacionId,
            nuevasAsignaciones.Select(asignacion => asignacion.ADto()).ToArray());
    }

    private sealed class ConflictoInteresRepositoryVacioInterno : IConflictoInteresRepository
    {
        public static readonly ConflictoInteresRepositoryVacioInterno Instancia = new();

        public Task AgregarAsync(ConflictoInteres conflicto, CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public Task<ConflictoInteres?> ObtenerPorIdAsync(Guid id, CancellationToken cancellationToken = default)
            => Task.FromResult<ConflictoInteres?>(null);

        public Task<ConflictoInteres?> ObtenerParaActualizarPorIdAsync(Guid id, CancellationToken cancellationToken = default)
            => Task.FromResult<ConflictoInteres?>(null);

        public Task<bool> ExisteAsync(Guid usuarioDeclaranteId, Guid postulacionId, CancellationToken cancellationToken = default)
            => Task.FromResult(false);

        public Task<IReadOnlyList<ConflictoInteres>> ListarPorPostulacionAsync(Guid postulacionId, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<ConflictoInteres>>([]);

        public Task<IReadOnlyList<Guid>> ListarUsuariosConConflictoPorPostulacionAsync(Guid postulacionId, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<Guid>>([]);

        public Task<IReadOnlyList<ConflictoInteres>> ListarPendientesReemplazoPorPostulacionAsync(Guid postulacionId, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<ConflictoInteres>>([]);

        public Task<PaginaResultado<ConflictoInteres>> ListarPaginadoAsync(
            Guid? convocatoriaId,
            EstadoSeguimientoConflictoInteres? estadoSeguimiento,
            int pagina,
            int tamano,
            CancellationToken cancellationToken = default)
            => Task.FromResult(new PaginaResultado<ConflictoInteres>([], 0));
    }
}
