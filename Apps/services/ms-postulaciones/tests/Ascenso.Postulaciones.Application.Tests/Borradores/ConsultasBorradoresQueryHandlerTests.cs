using Ascenso.Postulaciones.Application.Borradores.Consultas.ListarMisBorradores;
using Ascenso.Postulaciones.Application.Borradores.Consultas.ObtenerMiBorrador;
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

namespace Ascenso.Postulaciones.Application.Tests.Borradores;

public sealed class ConsultasBorradoresQueryHandlerTests
{
    private static readonly Guid _usuarioId = Guid.Parse("01966000-0000-7000-8000-000000000201");
    private static readonly Guid _universidadId = Guid.Parse("01966000-0000-7000-8000-000000000202");
    private static readonly Guid _carreraId = Guid.Parse("01966000-0000-7000-8000-000000000203");
    private static readonly Guid _periodoId = Guid.Parse("01966000-0000-7000-8000-000000000204");
    private static readonly DateTimeOffset _ahora = new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

    private readonly IUsuarioActual _usuarioActual = Substitute.For<IUsuarioActual>();
    private readonly IPostulanteRepository _postulanteRepository = Substitute.For<IPostulanteRepository>();
    private readonly IBorradorPostulacionRepository _borradorRepository = Substitute.For<IBorradorPostulacionRepository>();
    private readonly IConvocatoriasClient _convocatoriasClient = Substitute.For<IConvocatoriasClient>();

    public ConsultasBorradoresQueryHandlerTests()
    {
        _usuarioActual.EstaAutenticado.Returns(true);
        _usuarioActual.UsuarioId.Returns(_usuarioId);
    }

    [Fact]
    public async Task ListarMisBorradores_Debe_RetornarListaVacia_Cuando_NoTienePerfilRegistrado()
    {
        _postulanteRepository
            .ObtenerPorUsuarioIdAsync(_usuarioId, Arg.Any<CancellationToken>())
            .Returns((Postulante?)null);

        var handler = new ListarMisBorradoresQueryHandler(
            _usuarioActual,
            _postulanteRepository,
            _borradorRepository);

        var resultado = await handler.HandleAsync(new ListarMisBorradoresQuery());

        resultado.Should().BeEmpty();
        await _borradorRepository.DidNotReceiveWithAnyArgs().ListarPorPostulanteAsync(default, default);
    }

    [Fact]
    public async Task ListarMisBorradores_Debe_RetornarSoloBorradoresDelPostulanteAutenticado()
    {
        var postulante = CrearPostulante();
        _postulanteRepository
            .ObtenerPorUsuarioIdAsync(_usuarioId, Arg.Any<CancellationToken>())
            .Returns(postulante);

        var borrador = BorradorPostulacion.Crear(
            postulante.Id,
            Guid.NewGuid(),
            Guid.NewGuid(),
            _periodoId,
            _usuarioId,
            _ahora);

        _borradorRepository
            .ListarPorPostulanteAsync(postulante.Id, Arg.Any<CancellationToken>())
            .Returns([borrador]);

        var handler = new ListarMisBorradoresQueryHandler(
            _usuarioActual,
            _postulanteRepository,
            _borradorRepository);

        var resultado = await handler.HandleAsync(new ListarMisBorradoresQuery());

        resultado.Should().ContainSingle();
        resultado[0].Id.Should().Be(borrador.Id);
        resultado[0].PostulanteId.Should().Be(postulante.Id);
        resultado[0].Estado.Should().Be("EN_PROGRESO");
    }

    [Fact]
    public async Task ObtenerMiBorrador_Debe_RetornarDetalleConDocumentos_Cuando_PerteneceAlPostulante()
    {
        var postulante = CrearPostulante();
        var convocatoriaId = Guid.NewGuid();
        var borrador = BorradorPostulacion.Crear(
            postulante.Id,
            convocatoriaId,
            Guid.NewGuid(),
            _periodoId,
            _usuarioId,
            _ahora);

        _postulanteRepository
            .ObtenerPorUsuarioIdAsync(_usuarioId, Arg.Any<CancellationToken>())
            .Returns(postulante);
        _borradorRepository
            .ObtenerPorIdAsync(borrador.Id, Arg.Any<CancellationToken>())
            .Returns(borrador);
        _convocatoriasClient
            .ObtenerPorIdAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(new ConvocatoriaInformacion(
                convocatoriaId,
                borrador.ProgramaBecaId,
                "CONV-01",
                "Convocatoria 01",
                _periodoId,
                EstadoConvocatoria.Publicada,
                _ahora.AddDays(-1),
                _ahora.AddDays(5),
                _ahora.AddDays(6),
                _ahora.AddDays(7),
                _ahora.AddDays(10),
                true,
                10,
                new CriteriosElegibilidadConvocatoria(15m, 18, 30, 1000m, [], []),
                [
                    new DocumentoRequeridoConvocatoria(
                        Guid.NewGuid(),
                        "CEDULA",
                        "Cédula",
                        null,
                        true,
                        ["application/pdf"],
                        5)
                ],
                _ahora.AddDays(-2),
                _ahora.AddDays(-3),
                _ahora.AddDays(-2)));

        var handler = new ObtenerMiBorradorQueryHandler(
            _usuarioActual,
            _postulanteRepository,
            _borradorRepository,
            _convocatoriasClient,
            new ObtenerMiBorradorQueryValidator());

        var resultado = await handler.HandleAsync(new ObtenerMiBorradorQuery(borrador.Id));

        resultado.Id.Should().Be(borrador.Id);
        resultado.DocumentosRequeridos.Should().ContainSingle();
        resultado.DocumentosRequeridos[0].TipoDocumento.Should().Be("CEDULA");
    }

    [Fact]
    public async Task ObtenerMiBorrador_Debe_RechazarCon404_Cuando_PerteneceAOtroPostulante()
    {
        var postulante = CrearPostulante();
        var borradorAjeno = BorradorPostulacion.Crear(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            _periodoId,
            Guid.NewGuid(),
            _ahora);

        _postulanteRepository
            .ObtenerPorUsuarioIdAsync(_usuarioId, Arg.Any<CancellationToken>())
            .Returns(postulante);
        _borradorRepository
            .ObtenerPorIdAsync(borradorAjeno.Id, Arg.Any<CancellationToken>())
            .Returns(borradorAjeno);

        var handler = new ObtenerMiBorradorQueryHandler(
            _usuarioActual,
            _postulanteRepository,
            _borradorRepository,
            _convocatoriasClient,
            new ObtenerMiBorradorQueryValidator());

        var accion = () => handler.HandleAsync(new ObtenerMiBorradorQuery(borradorAjeno.Id));

        await accion.Should()
            .ThrowAsync<BorradorNoEncontradoException>()
            .Where(ex => ex.Codigo == "BORRADOR_NO_ENCONTRADO" && ex.EstadoHttp == 404);
    }

    [Fact]
    public async Task ObtenerMiBorrador_Debe_RechazarCon404_Cuando_NoExiste()
    {
        var postulante = CrearPostulante();
        _postulanteRepository
            .ObtenerPorUsuarioIdAsync(_usuarioId, Arg.Any<CancellationToken>())
            .Returns(postulante);
        _borradorRepository
            .ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns((BorradorPostulacion?)null);

        var handler = new ObtenerMiBorradorQueryHandler(
            _usuarioActual,
            _postulanteRepository,
            _borradorRepository,
            _convocatoriasClient,
            new ObtenerMiBorradorQueryValidator());

        var accion = () => handler.HandleAsync(new ObtenerMiBorradorQuery(Guid.NewGuid()));

        await accion.Should()
            .ThrowAsync<BorradorNoEncontradoException>()
            .Where(ex => ex.Codigo == "BORRADOR_NO_ENCONTRADO" && ex.EstadoHttp == 404);
    }

    [Fact]
    public async Task ObtenerMiBorrador_Debe_RechazarValidacion_Cuando_BorradorIdEsVacio()
    {
        var handler = new ObtenerMiBorradorQueryHandler(
            _usuarioActual,
            _postulanteRepository,
            _borradorRepository,
            _convocatoriasClient,
            new ObtenerMiBorradorQueryValidator());

        var accion = () => handler.HandleAsync(new ObtenerMiBorradorQuery(Guid.Empty));

        await accion.Should()
            .ThrowAsync<ValidationException>()
            .Where(ex => ex.Errors.Any(e => e.ErrorCode == "BORRADOR_ID_REQUERIDO"));
    }

    private static Postulante CrearPostulante()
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
}
