using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Consolidacion.Servicios;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.ListaEspera.Agregados;
using FluentValidation;

namespace Ascenso.Postulaciones.Application.Postulaciones.Comandos.OtorgarPostulacion;

/// <summary>
/// Caso de uso interno invocado por <c>MS-BEC</c> para transicionar una postulación
/// adjudicable desde <c>EN_EVALUACION</c> hasta <c>OTORGADA</c> con idempotencia sin tabla
/// adicional (RF-15 / Tabla 3.1 / §6.2 B ítem 8).
/// </summary>
public sealed class OtorgarPostulacionCommandHandler
{
    private readonly IPostulacionRepository _postulacionRepository;
    private readonly IResultadoConsolidadoRepository _resultadoConsolidadoRepository;
    private readonly IEntradaListaEsperaRepository _entradaListaEsperaRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IUsuarioActual _usuarioActual;
    private readonly TimeProvider _timeProvider;
    private readonly IValidator<OtorgarPostulacionCommand> _validator;

    public OtorgarPostulacionCommandHandler(
        IPostulacionRepository postulacionRepository,
        IResultadoConsolidadoRepository resultadoConsolidadoRepository,
        IEntradaListaEsperaRepository entradaListaEsperaRepository,
        IUnitOfWork unitOfWork,
        IUsuarioActual usuarioActual,
        TimeProvider timeProvider,
        IValidator<OtorgarPostulacionCommand> validator)
    {
        _postulacionRepository = postulacionRepository
            ?? throw new ArgumentNullException(nameof(postulacionRepository));
        _resultadoConsolidadoRepository = resultadoConsolidadoRepository
            ?? throw new ArgumentNullException(nameof(resultadoConsolidadoRepository));
        _entradaListaEsperaRepository = entradaListaEsperaRepository
            ?? throw new ArgumentNullException(nameof(entradaListaEsperaRepository));
        _unitOfWork = unitOfWork
            ?? throw new ArgumentNullException(nameof(unitOfWork));
        _usuarioActual = usuarioActual
            ?? throw new ArgumentNullException(nameof(usuarioActual));
        _timeProvider = timeProvider
            ?? throw new ArgumentNullException(nameof(timeProvider));
        _validator = validator
            ?? throw new ArgumentNullException(nameof(validator));
    }

    public async Task HandleAsync(
        OtorgarPostulacionCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var postulacion = await _postulacionRepository.ObtenerParaActualizarPorIdAsync(
            command.PostulacionId,
            cancellationToken)
            ?? throw new PostulacionNoEncontradaException();

        var actorId = _usuarioActual.EstaAutenticado && _usuarioActual.UsuarioId != Guid.Empty
            ? _usuarioActual.UsuarioId
            : UsuarioSistema.Id;
        var correlacionId = command.CorrelacionId is { } id && id != Guid.Empty
            ? id
            : postulacion.Id;
        var claveNormalizada = command.ClaveIdempotencia!.Trim();
        var ahora = _timeProvider.GetUtcNow();

        if (postulacion.Estado == EstadoPostulacion.EnEvaluacion)
        {
            var resultado = await _resultadoConsolidadoRepository.ObtenerPorPostulacionAsync(
                postulacion.Id,
                cancellationToken);

            EntradaListaEspera? entradaListaEspera = null;
            if (EvaluadorAdjudicabilidad.RequiereConsultarListaEspera(resultado))
            {
                entradaListaEspera = await _entradaListaEsperaRepository.ObtenerPorPostulacionAsync(
                    postulacion.Id,
                    cancellationToken);
            }

            if (!EvaluadorAdjudicabilidad.EsAdjudicable(resultado, entradaListaEspera))
            {
                throw new PostulacionNoOtorgableException();
            }
        }

        var transiciono = postulacion.Otorgar(
            actorId,
            correlacionId,
            claveNormalizada,
            ahora);

        if (transiciono)
        {
            await _unitOfWork.GuardarCambiosAsync(cancellationToken);
        }
    }
}
