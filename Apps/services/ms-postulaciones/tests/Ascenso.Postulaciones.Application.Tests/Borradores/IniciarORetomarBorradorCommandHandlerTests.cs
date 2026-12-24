using Ascenso.Postulaciones.Application.Borradores.Comandos.IniciarORetomarBorrador;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Domain.Borradores.Agregados;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.Interfaces.Contratos;
using Ascenso.Postulaciones.Domain.Postulantes.Agregados;
using Ascenso.Postulaciones.Domain.Postulantes.ObjetosValor;
using FluentAssertions;
using FluentValidation;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Ascenso.Postulaciones.Application.Tests.Borradores;

public sealed class IniciarORetomarBorradorCommandHandlerTests
{
    private static readonly Guid _usuarioId = Guid.Parse("01966000-0000-7000-8000-000000000101");
    private static readonly Guid _convocatoriaId = Guid.Parse("01966000-0000-7000-8000-000000000102");
    private static readonly Guid _programaId = Guid.Parse("01966000-0000-7000-8000-000000000103");
    private static readonly Guid _periodoId = Guid.Parse("01966000-0000-7000-8000-000000000104");
    private static readonly Guid _universidadId = Guid.Parse("01966000-0000-7000-8000-000000000105");
    private static readonly Guid _carreraId = Guid.Parse("01966000-0000-7000-8000-000000000106");
    private static readonly DateTimeOffset _ahora = new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

    private readonly IUsuarioActual _usuarioActual = Substitute.For<IUsuarioActual>();
    private readonly IPostulanteRepository _postulanteRepository = Substitute.For<IPostulanteRepository>();
    private readonly IBorradorPostulacionRepository _borradorRepository = Substitute.For<IBorradorPostulacionRepository>();
    private readonly IConvocatoriasClient _convocatoriasClient = Substitute.For<IConvocatoriasClient>();
    private readonly IProgramasClient _programasClient = Substitute.For<IProgramasClient>();
    private readonly IBecasActivasClient _becasActivasClient = Substitute.For<IBecasActivasClient>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly IniciarORetomarBorradorCommandHandler _handler;

    public IniciarORetomarBorradorCommandHandlerTests()
    {
        _usuarioActual.EstaAutenticado.Returns(true);
        _usuarioActual.UsuarioId.Returns(_usuarioId);

        _handler = new IniciarORetomarBorradorCommandHandler(
            _usuarioActual,
            _postulanteRepository,
            _borradorRepository,
            _convocatoriasClient,
            _programasClient,
            _becasActivasClient,
            _unitOfWork,
            new IniciarORetomarBorradorCommandValidator(),
            new RelojFijo(_ahora));
    }

    [Fact]
    public async Task Debe_CrearNuevoBorrador_Cuando_CumpleTodasLasValidaciones()
    {
        var postulante = CrearPostulanteCompleto();
        ConfigurarFlujoExitoso(postulante);

        var resultado = await _handler.HandleAsync(new IniciarORetomarBorradorCommand(_convocatoriaId));

        resultado.EsNuevo.Should().BeTrue();
        resultado.Borrador.PostulanteId.Should().Be(postulante.Id);
        resultado.Borrador.ConvocatoriaId.Should().Be(_convocatoriaId);
        resultado.Borrador.ProgramaBecaId.Should().Be(_programaId);
        resultado.Borrador.PeriodoAcademicoId.Should().Be(_periodoId);
        resultado.Borrador.Estado.Should().Be("EN_PROGRESO");
        resultado.Borrador.DocumentosRequeridos.Should().ContainSingle();

        await _borradorRepository.Received(1)
            .AgregarAsync(Arg.Any<BorradorPostulacion>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1)
            .GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Debe_RetomarBorradorExistente_Cuando_YaExisteEnProgreso()
    {
        var postulante = CrearPostulanteCompleto();
        ConfigurarFlujoExitoso(postulante);

        var borradorExistente = BorradorPostulacion.Crear(
            postulante.Id,
            _convocatoriaId,
            _programaId,
            _periodoId,
            _usuarioId,
            _ahora.AddHours(-2));

        _borradorRepository
            .ObtenerPorPostulanteYConvocatoriaAsync(postulante.Id, _convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(borradorExistente);

        var resultado = await _handler.HandleAsync(new IniciarORetomarBorradorCommand(_convocatoriaId));

        resultado.EsNuevo.Should().BeFalse();
        resultado.Borrador.Id.Should().Be(borradorExistente.Id);

        await _borradorRepository.DidNotReceiveWithAnyArgs().AgregarAsync(default!, default);
        await _unitOfWork.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    [Fact]
    public async Task Debe_RechazarCon422PerfilIncompleto_Cuando_NoTienePerfilRegistrado()
    {
        _postulanteRepository
            .ObtenerPorUsuarioIdAsync(_usuarioId, Arg.Any<CancellationToken>())
            .Returns((Postulante?)null);

        var accion = () => _handler.HandleAsync(new IniciarORetomarBorradorCommand(_convocatoriaId));

        await accion.Should()
            .ThrowAsync<PerfilIncompletoException>()
            .Where(ex => ex.Codigo == "PERFIL_INCOMPLETO" && ex.EstadoHttp == 422);
    }

    [Fact]
    public async Task Debe_RechazarCon422PerfilIncompleto_Cuando_PerfilEstaIncompleto()
    {
        var postulanteIncompleto = CrearPostulanteIncompleto();
        _postulanteRepository
            .ObtenerPorUsuarioIdAsync(_usuarioId, Arg.Any<CancellationToken>())
            .Returns(postulanteIncompleto);

        var accion = () => _handler.HandleAsync(new IniciarORetomarBorradorCommand(_convocatoriaId));

        await accion.Should()
            .ThrowAsync<PerfilIncompletoException>()
            .Where(ex => ex.Codigo == "PERFIL_INCOMPLETO" && ex.EstadoHttp == 422);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(EstadoConvocatoria.Borrador)]
    [InlineData(EstadoConvocatoria.Cancelada)]
    public async Task Debe_RechazarCon404ConvocatoriaNoEncontrada_Cuando_NoExisteONoEsVisible(EstadoConvocatoria? estado)
    {
        var postulante = CrearPostulanteCompleto();
        _postulanteRepository
            .ObtenerPorUsuarioIdAsync(_usuarioId, Arg.Any<CancellationToken>())
            .Returns(postulante);

        var convocatoria = estado is null ? null : CrearConvocatoria(estado: estado.Value);
        _convocatoriasClient
            .ObtenerPorIdAsync(_convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(convocatoria);

        var accion = () => _handler.HandleAsync(new IniciarORetomarBorradorCommand(_convocatoriaId));

        await accion.Should()
            .ThrowAsync<ConvocatoriaNoEncontradaException>()
            .Where(ex => ex.Codigo == "CONVOCATORIA_NO_ENCONTRADA" && ex.EstadoHttp == 404);
    }

    [Fact]
    public async Task Debe_RechazarCon422ConvocatoriaCerrada_Cuando_EstadoEsCerrada()
    {
        var postulante = CrearPostulanteCompleto();
        _postulanteRepository
            .ObtenerPorUsuarioIdAsync(_usuarioId, Arg.Any<CancellationToken>())
            .Returns(postulante);

        _convocatoriasClient
            .ObtenerPorIdAsync(_convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(CrearConvocatoria(estado: EstadoConvocatoria.Cerrada));

        var accion = () => _handler.HandleAsync(new IniciarORetomarBorradorCommand(_convocatoriaId));

        await accion.Should()
            .ThrowAsync<ConvocatoriaCerradaException>()
            .Where(ex => ex.Codigo == "CONVOCATORIA_CERRADA" && ex.EstadoHttp == 422);
    }

    [Fact]
    public async Task Debe_RechazarCon422ConvocatoriaCerrada_Cuando_SuperoFechaCierre()
    {
        var postulante = CrearPostulanteCompleto();
        _postulanteRepository
            .ObtenerPorUsuarioIdAsync(_usuarioId, Arg.Any<CancellationToken>())
            .Returns(postulante);

        _convocatoriasClient
            .ObtenerPorIdAsync(_convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(CrearConvocatoria(
                apertura: _ahora.AddDays(-10),
                cierre: _ahora.AddSeconds(-1)));

        var accion = () => _handler.HandleAsync(new IniciarORetomarBorradorCommand(_convocatoriaId));

        await accion.Should()
            .ThrowAsync<ConvocatoriaCerradaException>()
            .Where(ex => ex.Codigo == "CONVOCATORIA_CERRADA" && ex.EstadoHttp == 422);
    }

    [Fact]
    public async Task Debe_RechazarCon422DobleBeneficio_Cuando_TieneBecaTotalActivaYProgramaEsTotal()
    {
        var postulante = CrearPostulanteCompleto();
        ConfigurarFlujoExitoso(
            postulante,
            politica: new ProgramaBecaPolitica(_programaId, ModalidadCobertura.Total, false),
            becasActivas:
            [
                new BecaActivaInformacion(
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    "ACTIVA",
                    ModalidadCobertura.Total,
                    false)
            ]);

        var accion = () => _handler.HandleAsync(new IniciarORetomarBorradorCommand(_convocatoriaId));

        await accion.Should()
            .ThrowAsync<DobleBeneficioException>()
            .Where(ex => ex.Codigo == "DOBLE_BENEFICIO" && ex.EstadoHttp == 422);
    }

    [Fact]
    public async Task Debe_RechazarCon422DobleBeneficio_Cuando_TieneBecaMismoPeriodoSinAcumulacion()
    {
        var postulante = CrearPostulanteCompleto();
        ConfigurarFlujoExitoso(
            postulante,
            politica: new ProgramaBecaPolitica(_programaId, ModalidadCobertura.Parcial, false),
            becasActivas:
            [
                new BecaActivaInformacion(
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    _periodoId,
                    "ACTIVA",
                    ModalidadCobertura.Parcial,
                    true)
            ]);

        var accion = () => _handler.HandleAsync(new IniciarORetomarBorradorCommand(_convocatoriaId));

        await accion.Should()
            .ThrowAsync<DobleBeneficioException>()
            .Where(ex => ex.Codigo == "DOBLE_BENEFICIO" && ex.EstadoHttp == 422);
    }

    [Fact]
    public async Task Debe_PermitirCreacion_Cuando_AmbosProgramasPermitenAcumulacion()
    {
        var postulante = CrearPostulanteCompleto();
        ConfigurarFlujoExitoso(
            postulante,
            politica: new ProgramaBecaPolitica(_programaId, ModalidadCobertura.Parcial, true),
            becasActivas:
            [
                new BecaActivaInformacion(
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    _periodoId,
                    "ACTIVA",
                    ModalidadCobertura.Parcial,
                    true)
            ]);

        var resultado = await _handler.HandleAsync(new IniciarORetomarBorradorCommand(_convocatoriaId));

        resultado.EsNuevo.Should().BeTrue();
    }

    [Fact]
    public async Task Debe_RechazarCon409PostulacionDuplicada_Cuando_BorradorYaFueEnviado()
    {
        var postulante = CrearPostulanteCompleto();
        ConfigurarFlujoExitoso(postulante);

        var borradorEnviado = BorradorPostulacion.Crear(
            postulante.Id,
            _convocatoriaId,
            _programaId,
            _periodoId,
            _usuarioId,
            _ahora.AddDays(-1));
        borradorEnviado.MarcarComoEnviado(_usuarioId, _ahora.AddHours(-1));

        _borradorRepository
            .ObtenerPorPostulanteYConvocatoriaAsync(postulante.Id, _convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(borradorEnviado);

        var accion = () => _handler.HandleAsync(new IniciarORetomarBorradorCommand(_convocatoriaId));

        await accion.Should()
            .ThrowAsync<PostulacionDuplicadaException>()
            .Where(ex => ex.Codigo == "POSTULACION_DUPLICADA" && ex.EstadoHttp == 409);
    }

    [Fact]
    public async Task Debe_RetornarBorradorExistenteComoNoNuevo_Cuando_OcurreCarreraConcurrente()
    {
        var postulante = CrearPostulanteCompleto();
        ConfigurarFlujoExitoso(postulante);

        var borradorConcurrente = BorradorPostulacion.Crear(
            postulante.Id,
            _convocatoriaId,
            _programaId,
            _periodoId,
            _usuarioId,
            _ahora);

        _borradorRepository
            .ObtenerPorPostulanteYConvocatoriaAsync(postulante.Id, _convocatoriaId, Arg.Any<CancellationToken>())
            .Returns((BorradorPostulacion?)null, borradorConcurrente);

        _unitOfWork
            .GuardarCambiosAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(new ExcepcionConflictoConcurrencia(
                "Duplicado.",
                ExcepcionConflictoConcurrencia.CodigoRestriccionUnicidad));

        var resultado = await _handler.HandleAsync(new IniciarORetomarBorradorCommand(_convocatoriaId));

        resultado.EsNuevo.Should().BeFalse();
        resultado.Borrador.Id.Should().Be(borradorConcurrente.Id);
    }

    [Fact]
    public async Task Debe_ReactivarBorradorDescartado_Cuando_OcurreCarreraConcurrente()
    {
        var postulante = CrearPostulanteCompleto();
        ConfigurarFlujoExitoso(postulante);

        var borradorDescartado = BorradorPostulacion.Crear(
            postulante.Id,
            _convocatoriaId,
            _programaId,
            _periodoId,
            _usuarioId,
            _ahora.AddDays(-2));
        borradorDescartado.Descartar(_usuarioId, _ahora.AddDays(-1));

        _borradorRepository
            .ObtenerPorPostulanteYConvocatoriaAsync(postulante.Id, _convocatoriaId, Arg.Any<CancellationToken>())
            .Returns((BorradorPostulacion?)null, borradorDescartado);
        _borradorRepository
            .ObtenerParaActualizarPorIdAsync(borradorDescartado.Id, Arg.Any<CancellationToken>())
            .Returns(borradorDescartado);

        var llamadasGuardar = 0;
        _unitOfWork
            .GuardarCambiosAsync(Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                llamadasGuardar++;
                if (llamadasGuardar == 1)
                {
                    throw new ExcepcionConflictoConcurrencia(
                        "Duplicado.",
                        ExcepcionConflictoConcurrencia.CodigoRestriccionUnicidad);
                }

                return Task.FromResult(1);
            });

        var resultado = await _handler.HandleAsync(new IniciarORetomarBorradorCommand(_convocatoriaId));

        resultado.EsNuevo.Should().BeTrue();
        resultado.Borrador.Id.Should().Be(borradorDescartado.Id);
        resultado.Borrador.Estado.Should().Be("EN_PROGRESO");
        await _unitOfWork.Received(2).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Debe_RechazarValidacion_Cuando_ConvocatoriaIdEsVacio()
    {
        var accion = () => _handler.HandleAsync(new IniciarORetomarBorradorCommand(Guid.Empty));

        await accion.Should()
            .ThrowAsync<ValidationException>()
            .Where(ex => ex.Errors.Any(e => e.ErrorCode == "CONVOCATORIA_ID_REQUERIDO"));
    }

    [Fact]
    public async Task Debe_PermitirEnBordeExacto235959UtcMenos4_YRechazarAlSegundoSiguiente()
    {
        var apertura = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.FromHours(-4));
        var cierre = new DateTimeOffset(2026, 12, 20, 23, 59, 59, TimeSpan.FromHours(-4));
        var postulante = CrearPostulanteCompleto();

        ConfigurarFlujoExitoso(postulante);
        _convocatoriasClient
            .ObtenerPorIdAsync(_convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(CrearConvocatoria(apertura: apertura, cierre: cierre));

        var handlerEnBorde = new IniciarORetomarBorradorCommandHandler(
            _usuarioActual,
            _postulanteRepository,
            _borradorRepository,
            _convocatoriasClient,
            _programasClient,
            _becasActivasClient,
            _unitOfWork,
            new IniciarORetomarBorradorCommandValidator(),
            new RelojFijo(cierre));

        var resultado = await handlerEnBorde.HandleAsync(new IniciarORetomarBorradorCommand(_convocatoriaId));
        resultado.EsNuevo.Should().BeTrue();

        var handlerDespuesDelBorde = new IniciarORetomarBorradorCommandHandler(
            _usuarioActual,
            _postulanteRepository,
            _borradorRepository,
            _convocatoriasClient,
            _programasClient,
            _becasActivasClient,
            _unitOfWork,
            new IniciarORetomarBorradorCommandValidator(),
            new RelojFijo(cierre.AddSeconds(1)));

        var accionVencida = () => handlerDespuesDelBorde.HandleAsync(new IniciarORetomarBorradorCommand(_convocatoriaId));

        await accionVencida.Should()
            .ThrowAsync<ConvocatoriaCerradaException>()
            .Where(ex => ex.Codigo == "CONVOCATORIA_CERRADA" && ex.EstadoHttp == 422);
    }

    [Fact]
    public async Task Debe_PriorizarPerfilIncompletoSobreConvocatoriaCerrada_SinConsultarServiciosExternos()
    {
        var postulanteIncompleto = CrearPostulanteIncompleto();
        _postulanteRepository
            .ObtenerPorUsuarioIdAsync(_usuarioId, Arg.Any<CancellationToken>())
            .Returns(postulanteIncompleto);
        _convocatoriasClient
            .ObtenerPorIdAsync(_convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(CrearConvocatoria(estado: EstadoConvocatoria.Cerrada));

        var accion = () => _handler.HandleAsync(new IniciarORetomarBorradorCommand(_convocatoriaId));

        await accion.Should()
            .ThrowAsync<PerfilIncompletoException>()
            .Where(ex => ex.Codigo == "PERFIL_INCOMPLETO" && ex.EstadoHttp == 422);

        await _convocatoriasClient.DidNotReceiveWithAnyArgs().ObtenerPorIdAsync(default, default);
        await _becasActivasClient.DidNotReceiveWithAnyArgs().ConsultarActivasAsync(default, default, default);
    }

    [Fact]
    public async Task Debe_PriorizarConvocatoriaCerradaSobreDobleBeneficio_SinConsultarProgramasNiBecas()
    {
        var postulante = CrearPostulanteCompleto();
        _postulanteRepository
            .ObtenerPorUsuarioIdAsync(_usuarioId, Arg.Any<CancellationToken>())
            .Returns(postulante);
        _convocatoriasClient
            .ObtenerPorIdAsync(_convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(CrearConvocatoria(estado: EstadoConvocatoria.Cerrada));

        var accion = () => _handler.HandleAsync(new IniciarORetomarBorradorCommand(_convocatoriaId));

        await accion.Should()
            .ThrowAsync<ConvocatoriaCerradaException>()
            .Where(ex => ex.Codigo == "CONVOCATORIA_CERRADA" && ex.EstadoHttp == 422);

        await _programasClient.DidNotReceiveWithAnyArgs().ObtenerPoliticaPorIdAsync(default, default);
        await _becasActivasClient.DidNotReceiveWithAnyArgs().ConsultarActivasAsync(default, default, default);
    }

    private void ConfigurarFlujoExitoso(
        Postulante postulante,
        ProgramaBecaPolitica? politica = null,
        IReadOnlyList<BecaActivaInformacion>? becasActivas = null)
    {
        _postulanteRepository
            .ObtenerPorUsuarioIdAsync(_usuarioId, Arg.Any<CancellationToken>())
            .Returns(postulante);

        _convocatoriasClient
            .ObtenerPorIdAsync(_convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(CrearConvocatoria());

        _borradorRepository
            .ObtenerPorPostulanteYConvocatoriaAsync(postulante.Id, _convocatoriaId, Arg.Any<CancellationToken>())
            .Returns((BorradorPostulacion?)null);

        _programasClient
            .ObtenerPoliticaPorIdAsync(_programaId, Arg.Any<CancellationToken>())
            .Returns(politica ?? new ProgramaBecaPolitica(_programaId, ModalidadCobertura.Parcial, false));

        _becasActivasClient
            .ConsultarActivasAsync(postulante.Id, _periodoId, Arg.Any<CancellationToken>())
            .Returns(becasActivas ?? Array.Empty<BecaActivaInformacion>());
    }

    private static Postulante CrearPostulanteIncompleto()
        => Postulante.Crear(
            personaId: null,
            _usuarioId,
            "12345678",
            "Ana",
            "Pérez Gómez",
            new DatosContacto("ana.perez@example.com", "+51 999 888 777"),
            _universidadId,
            _carreraId,
            _periodoId,
            CondicionAcademicaIngreso.Admitido,
            aceptaTratamientoDatos: true,
            _ahora.AddDays(-5));

    private static Postulante CrearPostulanteCompleto()
    {
        var postulante = CrearPostulanteIncompleto();
        postulante.RegistrarPerfilSocioeconomico(
            EstadoCivil.Soltero,
            17.5m,
            false,
            Ocupacion.Estudiante,
            0m,
            [],
            _usuarioId,
            _ahora.AddDays(-4));
        return postulante;
    }

    private static ConvocatoriaInformacion CrearConvocatoria(
        EstadoConvocatoria estado = EstadoConvocatoria.Publicada,
        DateTimeOffset? apertura = null,
        DateTimeOffset? cierre = null)
    {
        var fechaApertura = apertura ?? _ahora.AddDays(-5);
        var fechaCierre = cierre ?? _ahora.AddDays(5);

        return new ConvocatoriaInformacion(
            _convocatoriaId,
            _programaId,
            "CONV-2026-01",
            "Beca Excelencia 2026",
            _periodoId,
            estado,
            fechaApertura,
            fechaCierre,
            fechaCierre.AddDays(1),
            fechaCierre.AddDays(2),
            fechaCierre.AddDays(8),
            true,
            20,
            new CriteriosElegibilidadConvocatoria(15m, 18, 30, 1000m, [_universidadId], [_carreraId]),
            [
                new DocumentoRequeridoConvocatoria(
                    Guid.NewGuid(),
                    "CERTIFICADO_NOTAS",
                    "Certificado de Notas",
                    "Vigente",
                    true,
                    ["application/pdf"],
                    5)
            ],
            fechaApertura.AddDays(-1),
            fechaApertura.AddDays(-2),
            fechaApertura.AddDays(-1));
    }

    private sealed class RelojFijo(DateTimeOffset ahora) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => ahora;
    }
}
