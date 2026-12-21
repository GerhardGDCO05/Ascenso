using Ascenso.Postulaciones.Application.Auditoria.Eventos;
using Ascenso.Postulaciones.Application.Auditoria.Interfaces;
using Ascenso.Postulaciones.Application.Common;
using Ascenso.Postulaciones.Application.ConflictosInteres.DTOs;
using Ascenso.Postulaciones.Application.Consolidacion.Interfaces;
using Ascenso.Postulaciones.Application.IntegracionEventos;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Domain.ConflictosInteres.Agregados;
using Ascenso.Postulaciones.Domain.ConflictosInteres.Servicios;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using FluentValidation;

namespace Ascenso.Postulaciones.Application.ConflictosInteres.Comandos.RegistrarConflictoInteres;

public sealed class RegistrarConflictoInteresCommandHandler
{
    public const string PermisoEvaluacionesCalificar = "evaluaciones:calificar";

    public const string PermisoComitesGestionar = "comites:gestionar";

    private static readonly IReadOnlyDictionary<Guid, int> _cargaVacia =
        new Dictionary<Guid, int>();

    private readonly IUsuarioActual _usuarioActual;
    private readonly IPermisosUsuarioActual _permisosUsuarioActual;
    private readonly IConflictoInteresRepository _conflictoRepository;
    private readonly IConsultaContextoConflictoInteresRepository _consultaContextoRepository;
    private readonly IAsignacionEvaluacionRepository _asignacionRepository;
    private readonly IConsultaAsignacionParaEvaluacionRepository _consultaAsignacionRepository;
    private readonly IEvaluacionRepository _evaluacionRepository;
    private readonly IComiteEvaluadorRepository _comiteRepository;
    private readonly IResultadoConsolidadoRepository _resultadoConsolidadoRepository;
    private readonly IConsolidadorPostulacionEvaluacion _consolidadorPostulacion;
    private readonly IPublicadorAuditoria _publicadorAuditoria;
    private readonly IRegistradorFalloAuditoria _registradorFalloAuditoria;
    private readonly IConsultaCodigoExpedientePostulacion _consultaCodigoExpediente;
    private readonly IPublicadorEventosComite _publicadorEventosComite;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<RegistrarConflictoInteresCommand> _validator;
    private readonly TimeProvider _timeProvider;

    public RegistrarConflictoInteresCommandHandler(
        IUsuarioActual usuarioActual,
        IPermisosUsuarioActual permisosUsuarioActual,
        IConflictoInteresRepository conflictoRepository,
        IConsultaContextoConflictoInteresRepository consultaContextoRepository,
        IAsignacionEvaluacionRepository asignacionRepository,
        IConsultaAsignacionParaEvaluacionRepository consultaAsignacionRepository,
        IEvaluacionRepository evaluacionRepository,
        IComiteEvaluadorRepository comiteRepository,
        IResultadoConsolidadoRepository resultadoConsolidadoRepository,
        IConsolidadorPostulacionEvaluacion consolidadorPostulacion,
        IPublicadorAuditoria publicadorAuditoria,
        IRegistradorFalloAuditoria registradorFalloAuditoria,
        IConsultaCodigoExpedientePostulacion consultaCodigoExpediente,
        IPublicadorEventosComite publicadorEventosComite,
        IUnitOfWork unitOfWork,
        IValidator<RegistrarConflictoInteresCommand> validator,
        TimeProvider timeProvider)
    {
        _usuarioActual = usuarioActual ?? throw new ArgumentNullException(nameof(usuarioActual));
        _permisosUsuarioActual = permisosUsuarioActual ?? throw new ArgumentNullException(nameof(permisosUsuarioActual));
        _conflictoRepository = conflictoRepository ?? throw new ArgumentNullException(nameof(conflictoRepository));
        _consultaContextoRepository = consultaContextoRepository
            ?? throw new ArgumentNullException(nameof(consultaContextoRepository));
        _asignacionRepository = asignacionRepository ?? throw new ArgumentNullException(nameof(asignacionRepository));
        _consultaAsignacionRepository = consultaAsignacionRepository
            ?? throw new ArgumentNullException(nameof(consultaAsignacionRepository));
        _evaluacionRepository = evaluacionRepository ?? throw new ArgumentNullException(nameof(evaluacionRepository));
        _comiteRepository = comiteRepository ?? throw new ArgumentNullException(nameof(comiteRepository));
        _resultadoConsolidadoRepository = resultadoConsolidadoRepository
            ?? throw new ArgumentNullException(nameof(resultadoConsolidadoRepository));
        _consolidadorPostulacion = consolidadorPostulacion
            ?? throw new ArgumentNullException(nameof(consolidadorPostulacion));
        _publicadorAuditoria = publicadorAuditoria ?? throw new ArgumentNullException(nameof(publicadorAuditoria));
        _registradorFalloAuditoria = registradorFalloAuditoria
            ?? throw new ArgumentNullException(nameof(registradorFalloAuditoria));
        _consultaCodigoExpediente = consultaCodigoExpediente
            ?? throw new ArgumentNullException(nameof(consultaCodigoExpediente));
        _publicadorEventosComite = publicadorEventosComite
            ?? throw new ArgumentNullException(nameof(publicadorEventosComite));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public async Task<ConflictoInteresDto> HandleAsync(
        RegistrarConflictoInteresCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var usuarioDeclaranteId = _usuarioActual.ObtenerUsuarioIdRequerido();

        var puedeDeclararComoEvaluador = _permisosUsuarioActual.TienePermiso(PermisoEvaluacionesCalificar);
        var puedeDeclararComoCoordinador = _permisosUsuarioActual.TienePermiso(PermisoComitesGestionar);

        var rolDeclarante = ServicioRegistroConflictoInteres.ResolverRolDeclarante(
            puedeDeclararComoEvaluador,
            puedeDeclararComoCoordinador,
            command.RolDeclaranteSolicitado);

        var convocatoriaId = await _consultaContextoRepository
            .ObtenerConvocatoriaIdPorPostulacionAsync(command.PostulacionId, cancellationToken)
            ?? throw new PostulacionSinContextoEvaluacionException();

        var yaDeclarado = await _conflictoRepository
            .ExisteAsync(usuarioDeclaranteId, command.PostulacionId, cancellationToken);

        if (yaDeclarado)
        {
            throw new ConflictoInteresYaDeclaradoException();
        }

        if (rolDeclarante == RolConflicto.Coordinador)
        {
            var resultadoCoordinador = ServicioRegistroConflictoInteres.RegistrarDeCoordinador(
                command.PostulacionId,
                convocatoriaId,
                usuarioDeclaranteId,
                command.MotivoJustificado,
                command.IpOrigen,
                _timeProvider.GetUtcNow());

            await _conflictoRepository.AgregarAsync(resultadoCoordinador.Conflicto, cancellationToken);
            await _unitOfWork.GuardarCambiosAsync(cancellationToken);

            await PublicarAuditoriaRegistroSinRevertirAsync(resultadoCoordinador.Conflicto, cancellationToken);

            return resultadoCoordinador.Conflicto.ADto();
        }

        var resultadoConsolidado = await _resultadoConsolidadoRepository
            .ObtenerParaActualizarPorPostulacionAsync(command.PostulacionId, cancellationToken);

        if (resultadoConsolidado is not null
            && (resultadoConsolidado.EstadoConfirmacionRanking == EstadoRanking.Confirmado
                || resultadoConsolidado.TieneDecisionCasoLimite))
        {
            throw new ConsolidacionCerradaException();
        }

        var vigentesLectura = await _asignacionRepository
            .ListarVigentesPorPostulacionAsync(command.PostulacionId, cancellationToken);

        var asignacionResumen = vigentesLectura.FirstOrDefault(
            asignacion => asignacion.UsuarioEvaluadorId == usuarioDeclaranteId)
            ?? throw new EvaluadorSinAsignacionVigenteException();

        var asignacionDeclarante = await _consultaAsignacionRepository
            .ObtenerParaActualizarPorIdAsync(asignacionResumen.Id, cancellationToken)
            ?? throw new EvaluadorSinAsignacionVigenteException();

        var vigentesParaDominio = vigentesLectura
            .Select(asignacion => asignacion.Id == asignacionDeclarante.Id ? asignacionDeclarante : asignacion)
            .ToArray();

        var evaluacionDeclarante = await _evaluacionRepository
            .ObtenerParaActualizarPorAsignacionAsync(asignacionDeclarante.Id, cancellationToken);

        var comite = await _comiteRepository
            .ObtenerPorIdAsync(asignacionDeclarante.ComiteEvaluadorId, cancellationToken);

        var cargaPorMiembro = comite is not null && comite.Activo
            ? await _asignacionRepository.ObtenerCargaPorMiembroAsync(comite.Id, cancellationToken)
            : _cargaVacia;

        var usuariosConConflicto = await _conflictoRepository
            .ListarUsuariosConConflictoPorPostulacionAsync(command.PostulacionId, cancellationToken);

        var resultado = ServicioRegistroConflictoInteres.RegistrarDeEvaluador(
            command.PostulacionId,
            convocatoriaId,
            usuarioDeclaranteId,
            command.MotivoJustificado,
            command.IpOrigen,
            comite,
            vigentesParaDominio,
            evaluacionDeclarante,
            cargaPorMiembro,
            usuariosConConflicto,
            _timeProvider.GetUtcNow());

        await _conflictoRepository.AgregarAsync(resultado.Conflicto, cancellationToken);

        if (resultado.AsignacionReemplazo is not null)
        {
            await _asignacionRepository.AgregarRangoAsync([resultado.AsignacionReemplazo], cancellationToken);
        }

        if (resultadoConsolidado is not null)
        {
            _resultadoConsolidadoRepository.Eliminar(resultadoConsolidado);
        }

        try
        {
            await _unitOfWork.GuardarCambiosAsync(cancellationToken);
        }
        catch (AsignacionDuplicadaException) when (resultado.AsignacionReemplazo is not null)
        {
            throw new ExcepcionConflictoConcurrencia(
                "El evaluador seleccionado como reemplazo fue asignado concurrentemente a la postulación. Reintente la operación.");
        }

        await _publicadorEventosComite.PublicarAsignacionDesasignadaPorConflictoAsync(
            new AsignacionEvaluacionDesasignadaPorConflictoPayload
            {
                AsignacionEvaluacionId = asignacionDeclarante.Id,
                EvaluadorId = asignacionDeclarante.UsuarioEvaluadorId
            },
            cancellationToken);

        if (resultado.AsignacionReemplazo is not null && comite is not null)
        {
            var codigoExpediente = EvaluadoresAsignadosAPostulacionPayload.NormalizarCodigoExpediente(
                await _consultaCodigoExpediente.ObtenerCodigoOAlternativoAsync(command.PostulacionId, cancellationToken),
                command.PostulacionId);

            await _publicadorEventosComite.PublicarEvaluadoresAsignadosAsync(
                new EvaluadoresAsignadosAPostulacionPayload
                {
                    ConvocatoriaId = comite.ConvocatoriaId,
                    ProgramaBecaId = comite.ProgramaBecaId,
                    NombrePrograma = comite.Nombre,
                    FechaLimiteEvaluacion = EvaluadoresAsignadosAPostulacionPayload.ConvertirFechaLimiteCaracas(
                        resultado.AsignacionReemplazo.FechaLimiteEvaluacion),
                    Motivo = EvaluadoresAsignadosAPostulacionPayload.MotivoReasignacionConflicto,
                    Asignaciones =
                    [
                        new AsignacionEvaluadorPayload
                        {
                            AsignacionEvaluacionId = resultado.AsignacionReemplazo.Id,
                            EvaluadorId = resultado.AsignacionReemplazo.UsuarioEvaluadorId,
                            CodigoExpediente = codigoExpediente
                        }
                    ]
                },
                cancellationToken);
        }

        if (resultadoConsolidado is not null)
        {
            await _consolidadorPostulacion.IntentarConsolidarAutomaticamenteAsync(
                command.PostulacionId,
                cancellationToken);
        }

        await PublicarAuditoriaRegistroSinRevertirAsync(resultado.Conflicto, cancellationToken);

        return resultado.Conflicto.ADto();
    }

    private async Task PublicarAuditoriaRegistroSinRevertirAsync(
        ConflictoInteres conflicto,
        CancellationToken cancellationToken)
    {
        var evento = new EventoConflictoInteresRegistrado(
            EventoConflictoInteresRegistrado.NombreAccion,
            conflicto.Id,
            conflicto.PostulacionId,
            conflicto.ConvocatoriaId,
            conflicto.UsuarioDeclaranteId,
            conflicto.RolDeclarante.ACodigo(),
            conflicto.MotivoJustificado,
            conflicto.IpOrigen,
            conflicto.EstadoSeguimiento.ACodigo(),
            conflicto.AsignacionReasignadaId,
            conflicto.AsignacionReemplazoId,
            conflicto.FechaDeclaracion);

        try
        {
            await _publicadorAuditoria.PublicarConflictoInteresRegistradoAsync(evento, cancellationToken);
        }
        catch (Exception excepcion) when (excepcion is not OperationCanceledException)
        {
            _registradorFalloAuditoria.RegistrarErrorPublicacion(
                EventoConflictoInteresRegistrado.NombreAccion,
                conflicto.Id,
                excepcion);
        }
    }
}
