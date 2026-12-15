using Ascenso.Postulaciones.Application.Auditoria.Eventos;
using Ascenso.Postulaciones.Application.Auditoria.Interfaces;
using Ascenso.Postulaciones.Application.Common;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Application.Postulaciones.DTOs;
using Ascenso.Postulaciones.Domain.Borradores.Servicios;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.Interfaces.Contratos;
using Ascenso.Postulaciones.Domain.Postulaciones.Agregados;
using Ascenso.Postulaciones.Domain.Postulaciones.Eventos;
using Ascenso.Postulaciones.Domain.Postulaciones.Servicios;
using FluentValidation;

namespace Ascenso.Postulaciones.Application.Postulaciones.Comandos.EnviarPostulacion;

public sealed class EnviarPostulacionCommandHandler
{
    private readonly IUsuarioActual _usuarioActual;
    private readonly IPostulanteRepository _postulanteRepository;
    private readonly IBorradorPostulacionRepository _borradorRepository;
    private readonly IPostulacionRepository _postulacionRepository;
    private readonly IConvocatoriasClient _convocatoriasClient;
    private readonly IProgramasClient _programasClient;
    private readonly IBecasActivasClient _becasActivasClient;
    private readonly ICatalogoAcademicoClient _catalogoAcademicoClient;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IPublicadorAuditoria _publicadorAuditoria;
    private readonly IRegistradorFalloAuditoria _registradorFalloAuditoria;
    private readonly IPublicadorEventosPostulacion _publicadorEventos;
    private readonly TimeProvider _timeProvider;
    private readonly IValidator<EnviarPostulacionCommand> _validator;

    public EnviarPostulacionCommandHandler(
        IUsuarioActual usuarioActual,
        IPostulanteRepository postulanteRepository,
        IBorradorPostulacionRepository borradorRepository,
        IPostulacionRepository postulacionRepository,
        IConvocatoriasClient convocatoriasClient,
        IProgramasClient programasClient,
        IBecasActivasClient becasActivasClient,
        ICatalogoAcademicoClient catalogoAcademicoClient,
        IUnitOfWork unitOfWork,
        IPublicadorAuditoria publicadorAuditoria,
        IRegistradorFalloAuditoria registradorFalloAuditoria,
        IPublicadorEventosPostulacion publicadorEventos,
        TimeProvider timeProvider,
        IValidator<EnviarPostulacionCommand> validator)
    {
        _usuarioActual = usuarioActual ?? throw new ArgumentNullException(nameof(usuarioActual));
        _postulanteRepository = postulanteRepository ?? throw new ArgumentNullException(nameof(postulanteRepository));
        _borradorRepository = borradorRepository ?? throw new ArgumentNullException(nameof(borradorRepository));
        _postulacionRepository = postulacionRepository ?? throw new ArgumentNullException(nameof(postulacionRepository));
        _convocatoriasClient = convocatoriasClient ?? throw new ArgumentNullException(nameof(convocatoriasClient));
        _programasClient = programasClient ?? throw new ArgumentNullException(nameof(programasClient));
        _becasActivasClient = becasActivasClient ?? throw new ArgumentNullException(nameof(becasActivasClient));
        _catalogoAcademicoClient = catalogoAcademicoClient ?? throw new ArgumentNullException(nameof(catalogoAcademicoClient));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _publicadorAuditoria = publicadorAuditoria ?? throw new ArgumentNullException(nameof(publicadorAuditoria));
        _registradorFalloAuditoria = registradorFalloAuditoria ?? throw new ArgumentNullException(nameof(registradorFalloAuditoria));
        _publicadorEventos = publicadorEventos ?? throw new ArgumentNullException(nameof(publicadorEventos));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
    }

    public async Task<PostulacionDto> HandleAsync(
        EnviarPostulacionCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var usuarioId = _usuarioActual.ObtenerUsuarioIdRequerido();

        var postulante = await _postulanteRepository.ObtenerPorUsuarioIdAsync(usuarioId, cancellationToken)
            ?? throw new PerfilIncompletoException(
                "Debe completar el registro de datos personales y académicos antes de enviar una postulación.");

        var borrador = await _borradorRepository.ObtenerParaActualizarPorIdAsync(
            command.BorradorId,
            cancellationToken);

        if (borrador is null || borrador.PostulanteId != postulante.Id)
        {
            throw new BorradorNoEncontradoException();
        }

        borrador.AsegurarEnProgreso();

        if (postulante.EstadoPerfil != EstadoPerfil.Completo)
        {
            throw new PerfilIncompletoException(
                "Debe completar la sección socioeconómica y grupo familiar de su perfil antes de enviar su postulación.");
        }

        var ahora = _timeProvider.GetUtcNow();

        var convocatoria = await _convocatoriasClient.ObtenerPorIdAsync(
            borrador.ConvocatoriaId,
            cancellationToken);

        if (convocatoria is null || !convocatoria.EsVisibleParaPostulantes())
        {
            throw new ConvocatoriaNoEncontradaException();
        }

        if (!convocatoria.EstaAbiertaEn(ahora))
        {
            throw new ConvocatoriaCerradaException(
                "La convocatoria se encuentra cerrada o fuera de su ventana de recepción.");
        }

        var (politicaPrograma, becasActivas) = await ObtenerYValidarNoDobleBeneficioAsync(
            postulante.Id,
            convocatoria.ProgramaBecaId,
            convocatoria.PeriodoAcademicoId,
            cancellationToken);

        var universidad = await _catalogoAcademicoClient.ObtenerUniversidadAsync(
            postulante.UniversidadAliadaId,
            cancellationToken)
            ?? throw new DependenciaNoDisponibleException(
                "No se encontró la configuración de la universidad aliada en MS-PRG.");

        var existente = await _postulacionRepository.ObtenerPorPostulanteYConvocatoriaAsync(
            postulante.Id,
            convocatoria.Id,
            cancellationToken);

        if (existente is not null)
        {
            throw new PostulacionDuplicadaException();
        }

        var postulacion = Postulacion.CrearDesdeBorrador(
            borrador,
            convocatoria.DocumentosRequeridos,
            usuarioId,
            ahora);

        var verificacion = MotorElegibilidadBasica.Evaluar(
            postulacion.Id,
            postulante,
            convocatoria,
            universidad,
            politicaPrograma,
            becasActivas,
            UsuarioSistema.Id,
            ahora);

        postulacion.AplicarVerificacionElegibilidad(
            verificacion,
            convocatoria.RequiereRevisionDocumentalPrevia,
            UsuarioSistema.Id,
            ahora);

        borrador.MarcarComoEnviado(usuarioId, ahora);

        await _postulacionRepository.AgregarAsync(postulacion, cancellationToken);
        await _unitOfWork.GuardarCambiosAsync(cancellationToken);

        await PublicarTrazabilidadYEventoAsync(postulacion, usuarioId, ahora, cancellationToken);

        return postulacion.ADto(ahora);
    }

    private async Task<(ProgramaBecaPolitica PoliticaPrograma, IReadOnlyList<BecaActivaInformacion> BecasActivas)>
        ObtenerYValidarNoDobleBeneficioAsync(
            Guid postulanteId,
            Guid programaBecaId,
            Guid periodoAcademicoId,
            CancellationToken cancellationToken)
    {
        var politicaPrograma = await _programasClient.ObtenerPoliticaPorIdAsync(
            programaBecaId,
            cancellationToken)
            ?? throw new DependenciaNoDisponibleException(
                "No se encontró la configuración del programa de becas en MS-PRG.");

        var becasActivas = await _becasActivasClient.ConsultarActivasAsync(
            postulanteId,
            periodoAcademicoId,
            cancellationToken);

        ValidadorNoDobleBeneficio.Validar(politicaPrograma, periodoAcademicoId, becasActivas);

        return (politicaPrograma, becasActivas);
    }

    private async Task PublicarTrazabilidadYEventoAsync(
        Postulacion postulacion,
        Guid usuarioId,
        DateTimeOffset ahora,
        CancellationToken cancellationToken)
    {
        try
        {
            await _publicadorAuditoria.PublicarPostulacionRecibidaAsync(
                new EventoAuditoriaPostulacionRecibida(
                    EventoAuditoriaPostulacionRecibida.NombreAccion,
                    postulacion.Id,
                    postulacion.CodigoPostulacion,
                    postulacion.BorradorPostulacionId,
                    postulacion.PostulanteId,
                    postulacion.ConvocatoriaId,
                    usuarioId,
                    postulacion.Documentos.Count,
                    postulacion.FechaEnvio),
                cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _registradorFalloAuditoria.RegistrarErrorPublicacion(
                EventoAuditoriaPostulacionRecibida.NombreAccion,
                postulacion.Id,
                ex);
        }

        try
        {
            var codigosIncumplidos = postulacion.UltimaVerificacionElegibilidad?.ReglasEvaluadas
                .Where(r => r.EsExcluyente && !r.Cumple)
                .Select(r => r.Codigo.ACodigo())
                .ToArray() ?? [];

            var detalleAuditoria = codigosIncumplidos.Length > 0
                ? $"REGLAS_INCUMPLIDAS:{string.Join(",", codigosIncumplidos)}"
                : "ELEGIBLE";

            await _publicadorAuditoria.PublicarRevisionDocumentalAsync(
                new EventoAuditoriaRevisionDocumental(
                    EventoAuditoriaRevisionDocumental.AccionElegibilidadDictaminada,
                    postulacion.Id,
                    postulacion.CodigoPostulacion,
                    DocumentoRequeridoId: null,
                    postulacion.ConvocatoriaId,
                    UsuarioSistema.Id,
                    postulacion.Estado.ACodigo(),
                    detalleAuditoria,
                    FechaLimiteCorreccionUtc: null,
                    ahora.ToUniversalTime()),
                cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _registradorFalloAuditoria.RegistrarErrorPublicacion(
                EventoAuditoriaRevisionDocumental.AccionElegibilidadDictaminada,
                postulacion.Id,
                ex);
        }

        var eventoRecibida = postulacion.EventosDominio
            .OfType<PostulacionRecibidaEvento>()
            .FirstOrDefault();

        if (eventoRecibida is not null)
        {
            try
            {
                await _publicadorEventos.PublicarPostulacionRecibidaAsync(
                    eventoRecibida,
                    cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _registradorFalloAuditoria.RegistrarErrorPublicacion(
                    nameof(PostulacionRecibidaEvento),
                    postulacion.Id,
                    ex);
            }
        }

        var eventoNoElegible = postulacion.EventosDominio
            .OfType<PostulacionDictaminadaNoElegibleEvento>()
            .FirstOrDefault();

        if (eventoNoElegible is not null)
        {
            try
            {
                await _publicadorEventos.PublicarPostulacionDictaminadaNoElegibleAsync(
                    eventoNoElegible,
                    cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _registradorFalloAuditoria.RegistrarErrorPublicacion(
                    nameof(PostulacionDictaminadaNoElegibleEvento),
                    postulacion.Id,
                    ex);
            }
        }

        var eventoElegibleEvaluacion = postulacion.EventosDominio
            .OfType<PostulacionElegibleParaEvaluacionEvento>()
            .FirstOrDefault();

        if (eventoElegibleEvaluacion is not null)
        {
            try
            {
                await _publicadorEventos.PublicarPostulacionElegibleParaEvaluacionAsync(
                    eventoElegibleEvaluacion,
                    cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _registradorFalloAuditoria.RegistrarErrorPublicacion(
                    nameof(PostulacionElegibleParaEvaluacionEvento),
                    postulacion.Id,
                    ex);
            }
        }
    }
}
