using Ascenso.Postulaciones.Application.Borradores.DTOs;
using Ascenso.Postulaciones.Application.Common;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Domain.Borradores.Agregados;
using Ascenso.Postulaciones.Domain.Borradores.Servicios;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using FluentValidation;

namespace Ascenso.Postulaciones.Application.Borradores.Comandos.IniciarORetomarBorrador;

public sealed class IniciarORetomarBorradorCommandHandler
{
    private readonly IUsuarioActual _usuarioActual;
    private readonly IPostulanteRepository _postulanteRepository;
    private readonly IBorradorPostulacionRepository _borradorRepository;
    private readonly IConvocatoriasClient _convocatoriasClient;
    private readonly IProgramasClient _programasClient;
    private readonly IBecasActivasClient _becasActivasClient;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<IniciarORetomarBorradorCommand> _validator;
    private readonly TimeProvider _timeProvider;

    public IniciarORetomarBorradorCommandHandler(
        IUsuarioActual usuarioActual,
        IPostulanteRepository postulanteRepository,
        IBorradorPostulacionRepository borradorRepository,
        IConvocatoriasClient convocatoriasClient,
        IProgramasClient programasClient,
        IBecasActivasClient becasActivasClient,
        IUnitOfWork unitOfWork,
        IValidator<IniciarORetomarBorradorCommand> validator,
        TimeProvider timeProvider)
    {
        _usuarioActual = usuarioActual ?? throw new ArgumentNullException(nameof(usuarioActual));
        _postulanteRepository = postulanteRepository ?? throw new ArgumentNullException(nameof(postulanteRepository));
        _borradorRepository = borradorRepository ?? throw new ArgumentNullException(nameof(borradorRepository));
        _convocatoriasClient = convocatoriasClient ?? throw new ArgumentNullException(nameof(convocatoriasClient));
        _programasClient = programasClient ?? throw new ArgumentNullException(nameof(programasClient));
        _becasActivasClient = becasActivasClient ?? throw new ArgumentNullException(nameof(becasActivasClient));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public async Task<ResultadoInicioBorradorDto> HandleAsync(
        IniciarORetomarBorradorCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var usuarioId = _usuarioActual.ObtenerUsuarioIdRequerido();

        var postulante = await _postulanteRepository.ObtenerPorUsuarioIdAsync(usuarioId, cancellationToken);
        if (postulante is null)
        {
            throw new PerfilIncompletoException(
                "Debe completar el registro de datos personales y académicos antes de iniciar una postulación.");
        }

        if (postulante.EstadoPerfil != EstadoPerfil.Completo)
        {
            throw new PerfilIncompletoException(
                "Debe completar la sección socioeconómica y grupo familiar de su perfil antes de iniciar una postulación.");
        }

        var ahora = _timeProvider.GetUtcNow();

        var convocatoria = await _convocatoriasClient.ObtenerPorIdAsync(
            command.ConvocatoriaId,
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

        var existente = await _borradorRepository.ObtenerPorPostulanteYConvocatoriaAsync(
            postulante.Id,
            convocatoria.Id,
            cancellationToken);

        if (existente is not null)
        {
            if (existente.FueEnviado())
            {
                throw new PostulacionDuplicadaException();
            }

            if (existente.EstaEnProgreso())
            {
                await ValidarNoDobleBeneficioAsync(
                    postulante.Id,
                    convocatoria.ProgramaBecaId,
                    convocatoria.PeriodoAcademicoId,
                    cancellationToken);

                return new ResultadoInicioBorradorDto(
                    existente.ADto(convocatoria.DocumentosRequeridos),
                    EsNuevo: false);
            }

            if (existente.FueDescartado())
            {
                await ValidarNoDobleBeneficioAsync(
                    postulante.Id,
                    convocatoria.ProgramaBecaId,
                    convocatoria.PeriodoAcademicoId,
                    cancellationToken);

                var borradorParaReactivar = await _borradorRepository
                    .ObtenerParaActualizarPorIdAsync(existente.Id, cancellationToken)
                    ?? existente;

                borradorParaReactivar.Reactivar(usuarioId, ahora);
                await _unitOfWork.GuardarCambiosAsync(cancellationToken);

                return new ResultadoInicioBorradorDto(
                    borradorParaReactivar.ADto(convocatoria.DocumentosRequeridos),
                    EsNuevo: true);
            }
        }

        await ValidarNoDobleBeneficioAsync(
            postulante.Id,
            convocatoria.ProgramaBecaId,
            convocatoria.PeriodoAcademicoId,
            cancellationToken);

        var borrador = BorradorPostulacion.Crear(
            postulante.Id,
            convocatoria.Id,
            convocatoria.ProgramaBecaId,
            convocatoria.PeriodoAcademicoId,
            usuarioId,
            ahora);

        await _borradorRepository.AgregarAsync(borrador, cancellationToken);

        try
        {
            await _unitOfWork.GuardarCambiosAsync(cancellationToken);
            return new ResultadoInicioBorradorDto(
                borrador.ADto(convocatoria.DocumentosRequeridos),
                EsNuevo: true);
        }
        catch (ExcepcionConflictoConcurrencia ex)
            when (string.Equals(
                ex.Codigo,
                ExcepcionConflictoConcurrencia.CodigoRestriccionUnicidad,
                StringComparison.Ordinal))
        {
            var concurrente = await _borradorRepository.ObtenerPorPostulanteYConvocatoriaAsync(
                postulante.Id,
                convocatoria.Id,
                cancellationToken);

            if (concurrente is null)
            {
                throw;
            }

            if (concurrente.FueEnviado())
            {
                throw new PostulacionDuplicadaException();
            }

            if (concurrente.FueDescartado())
            {
                var borradorParaReactivar = await _borradorRepository
                    .ObtenerParaActualizarPorIdAsync(concurrente.Id, cancellationToken)
                    ?? concurrente;

                borradorParaReactivar.Reactivar(usuarioId, ahora);
                await _unitOfWork.GuardarCambiosAsync(cancellationToken);

                return new ResultadoInicioBorradorDto(
                    borradorParaReactivar.ADto(convocatoria.DocumentosRequeridos),
                    EsNuevo: true);
            }

            return new ResultadoInicioBorradorDto(
                concurrente.ADto(convocatoria.DocumentosRequeridos),
                EsNuevo: false);
        }
    }

    private async Task ValidarNoDobleBeneficioAsync(
        Guid postulanteId,
        Guid programaBecaId,
        Guid periodoAcademicoId,
        CancellationToken cancellationToken)
    {
        var politicaPrograma = await _programasClient.ObtenerPoliticaPorIdAsync(
            programaBecaId,
            cancellationToken)
            ?? throw new DependenciaNoDisponibleException(
                "No se encontró la configuración del programa de becas.");

        var becasActivas = await _becasActivasClient.ConsultarActivasAsync(
            postulanteId,
            periodoAcademicoId,
            cancellationToken);

        ValidadorNoDobleBeneficio.Validar(politicaPrograma, periodoAcademicoId, becasActivas);
    }
}
