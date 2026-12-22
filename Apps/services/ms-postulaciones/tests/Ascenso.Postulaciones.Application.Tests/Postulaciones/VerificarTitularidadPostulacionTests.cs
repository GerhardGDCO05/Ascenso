using Ascenso.Postulaciones.Application.Postulaciones.Consultas.VerificarTitularidadPostulacion;
using Ascenso.Postulaciones.Domain.Borradores.Agregados;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.Interfaces.Contratos;
using Ascenso.Postulaciones.Domain.Postulaciones.Agregados;
using Ascenso.Postulaciones.Domain.Postulantes.Agregados;
using Ascenso.Postulaciones.Domain.Postulantes.ObjetosValor;
using FluentAssertions;
using NSubstitute;

namespace Ascenso.Postulaciones.Application.Tests.Postulaciones;

public sealed class VerificarTitularidadPostulacionTests
{
    private static readonly DateTimeOffset _ahoraUtc = new(2026, 12, 21, 14, 0, 0, TimeSpan.Zero);

    private readonly IPostulacionRepository _postulacionRepository = Substitute.For<IPostulacionRepository>();
    private readonly IPostulanteRepository _postulanteRepository = Substitute.For<IPostulanteRepository>();
    private readonly VerificarTitularidadPostulacionQueryHandler _handler;

    public VerificarTitularidadPostulacionTests()
    {
        _handler = new VerificarTitularidadPostulacionQueryHandler(
            _postulacionRepository,
            _postulanteRepository,
            new VerificarTitularidadPostulacionQueryValidator());
    }

    [Fact]
    public async Task HandleAsync_CuandoPostulacionNoExiste_RetornaExisteFalse()
    {
        var postulacionId = Guid.NewGuid();
        var usuarioId = Guid.NewGuid();
        _postulacionRepository.ObtenerPorIdAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns((Postulacion?)null);

        var resultado = await _handler.HandleAsync(
            new VerificarTitularidadPostulacionQuery(postulacionId, usuarioId));

        resultado.Existe.Should().BeFalse();
        resultado.EsTitular.Should().BeFalse();
        resultado.ProgramaId.Should().Be(Guid.Empty);
    }

    [Fact]
    public async Task HandleAsync_CuandoUsuarioEsTitular_RetornaTrueYProgramaId()
    {
        var usuarioId = Guid.NewGuid();
        var programaId = Guid.NewGuid();
        var postulante = CrearPostulante(usuarioId);
        var postulacion = CrearPostulacion(postulante.Id, programaId, usuarioId);

        _postulacionRepository.ObtenerPorIdAsync(postulacion.Id, Arg.Any<CancellationToken>())
            .Returns(postulacion);
        _postulanteRepository.ObtenerPorIdAsync(postulante.Id, Arg.Any<CancellationToken>())
            .Returns(postulante);

        var resultado = await _handler.HandleAsync(
            new VerificarTitularidadPostulacionQuery(postulacion.Id, usuarioId));

        resultado.Existe.Should().BeTrue();
        resultado.EsTitular.Should().BeTrue();
        resultado.ProgramaId.Should().Be(programaId);
    }

    [Fact]
    public async Task HandleAsync_CuandoPostulanteIdCoincide_RetornaTrueYProgramaId()
    {
        var usuarioId = Guid.NewGuid();
        var otroUsuarioId = Guid.NewGuid();
        var programaId = Guid.NewGuid();
        var postulante = CrearPostulante(usuarioId);
        var postulacion = CrearPostulacion(postulante.Id, programaId, usuarioId);

        _postulacionRepository.ObtenerPorIdAsync(postulacion.Id, Arg.Any<CancellationToken>())
            .Returns(postulacion);
        _postulanteRepository.ObtenerPorIdAsync(postulante.Id, Arg.Any<CancellationToken>())
            .Returns(postulante);

        var resultado = await _handler.HandleAsync(
            new VerificarTitularidadPostulacionQuery(postulacion.Id, otroUsuarioId, postulante.Id));

        resultado.Existe.Should().BeTrue();
        resultado.EsTitular.Should().BeTrue();
        resultado.ProgramaId.Should().Be(programaId);
    }

    [Fact]
    public async Task HandleAsync_CuandoEsTercero_RetornaEsTitularFalseYOcultaProgramaId()
    {
        var usuarioTitularId = Guid.NewGuid();
        var usuarioTerceroId = Guid.NewGuid();
        var programaId = Guid.NewGuid();
        var postulante = CrearPostulante(usuarioTitularId);
        var postulacion = CrearPostulacion(postulante.Id, programaId, usuarioTitularId);

        _postulacionRepository.ObtenerPorIdAsync(postulacion.Id, Arg.Any<CancellationToken>())
            .Returns(postulacion);
        _postulanteRepository.ObtenerPorIdAsync(postulante.Id, Arg.Any<CancellationToken>())
            .Returns(postulante);

        var resultado = await _handler.HandleAsync(
            new VerificarTitularidadPostulacionQuery(postulacion.Id, usuarioTerceroId));

        resultado.Existe.Should().BeTrue();
        resultado.EsTitular.Should().BeFalse();
        resultado.ProgramaId.Should().Be(Guid.Empty);
    }

    [Fact]
    public async Task HandleAsync_CuandoQueryEsInvalida_LanzaValidationException()
    {
        var accion = async () => await _handler.HandleAsync(
            new VerificarTitularidadPostulacionQuery(Guid.Empty, Guid.NewGuid()));

        await accion.Should().ThrowAsync<FluentValidation.ValidationException>();
    }

    private static Postulante CrearPostulante(Guid usuarioId)
        => Postulante.Crear(
            personaId: null,
            usuarioId,
            "V-20123456",
            "Ana",
            "Pérez",
            new DatosContacto("ana@ascenso.local", "+584121112233"),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            CondicionAcademicaIngreso.Matriculado,
            aceptaTratamientoDatos: true,
            _ahoraUtc,
            fechaNacimiento: new DateOnly(2004, 5, 10));

    private static Postulacion CrearPostulacion(Guid postulanteId, Guid programaId, Guid usuarioId)
    {
        var convocatoriaId = Guid.NewGuid();
        var periodoId = Guid.NewGuid();
        var borrador = BorradorPostulacion.Crear(
            postulanteId,
            convocatoriaId,
            programaId,
            periodoId,
            usuarioId,
            _ahoraUtc.AddHours(-2));

        var docId = Guid.NewGuid();
        borrador.RegistrarOReemplazarDocumento(
            docId,
            "notas.pdf",
            "application/pdf",
            1024,
            $"gs://ascenso/borradores/{docId:N}.pdf",
            new string('a', 64),
            usuarioId,
            _ahoraUtc.AddHours(-1));

        IReadOnlyCollection<DocumentoRequeridoConvocatoria> requisitos =
        [
            new DocumentoRequeridoConvocatoria(
                docId,
                "NOTAS",
                "Notas",
                "Constancia",
                true,
                ["application/pdf"],
                5)
        ];

        return Postulacion.CrearDesdeBorrador(borrador, requisitos, usuarioId, _ahoraUtc);
    }
}
