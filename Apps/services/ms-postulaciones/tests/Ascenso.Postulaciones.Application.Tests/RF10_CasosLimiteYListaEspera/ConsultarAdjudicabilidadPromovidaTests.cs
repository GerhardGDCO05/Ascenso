using Ascenso.Postulaciones.Application.Consolidacion.Consultas.ConsultarAdjudicabilidadPostulacion;
using Ascenso.Postulaciones.Application.Consolidacion.DTOs;
using Ascenso.Postulaciones.Application.Tests.ObjectMothers;
using Ascenso.Postulaciones.Domain.Borradores.Agregados;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.Interfaces.Contratos;
using Ascenso.Postulaciones.Domain.Postulaciones.Agregados;
using Ascenso.Postulaciones.Domain.Postulantes.Agregados;
using Ascenso.Postulaciones.Domain.Postulantes.ObjetosValor;
using FluentAssertions;
using NSubstitute;

namespace Ascenso.Postulaciones.Application.Tests.RF10_CasosLimiteYListaEspera;

// RF-10 (HU 10.2): Consulta ConsultarAdjudicabilidadPostulacionQueryHandler para postulaciones en lista de espera y promovidas.
public sealed class ConsultarAdjudicabilidadPromovidaTests
{
    private static readonly DateTimeOffset _fechaPromocion = new(2026, 11, 27, 13, 0, 0, TimeSpan.Zero);

    private static ConsultarAdjudicabilidadPostulacionQueryHandler CrearSut(
        IResultadoConsolidadoRepository? resultadoRepo = null,
        IEntradaListaEsperaRepository? entradaRepo = null,
        IPostulacionRepository? postulacionRepo = null,
        IPostulanteRepository? postulanteRepo = null)
        => new(
            resultadoRepo ?? Substitute.For<IResultadoConsolidadoRepository>(),
            entradaRepo ?? Substitute.For<IEntradaListaEsperaRepository>(),
            postulacionRepo ?? Substitute.For<IPostulacionRepository>(),
            postulanteRepo ?? Substitute.For<IPostulanteRepository>(),
            new ConsultarAdjudicabilidadPostulacionQueryValidator());

    // HU 10.2 (RF-10): Postulación en LISTA_DE_ESPERA cuya entrada está PROMOVIDA se reporta adjudicable = true.
    [Fact]
    public async Task ConsultarAdjudicabilidad_CuandoListaEsperaFuePromovida_RetornaAdjudicableTrue()
    {
        // Arrange (Stubs de lectura)
        var convocatoriaId = UuidV7.Nuevo();
        var programaBecaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var resultado = ResultadoConsolidadoMother.ConfirmadoConDetalle(
            convocatoriaId,
            postulacionId,
            posicionRanking: 3,
            montoEstimadoBeca: 1200.00m,
            clasificacion: ClasificacionRanking.ListaDeEspera);
        var entrada = EntradaListaEsperaMother.Promovida(
            convocatoriaId,
            programaBecaId,
            postulacionId,
            posicionOrden: 1,
            montoEstimadoBecaSnapshot: 1200.00m,
            fechaPromocion: _fechaPromocion);

        var resultadoRepo = Substitute.For<IResultadoConsolidadoRepository>();
        resultadoRepo.ObtenerPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>()).Returns(resultado);
        var entradaRepo = Substitute.For<IEntradaListaEsperaRepository>();
        entradaRepo.ObtenerPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>()).Returns(entrada);
        var sut = CrearSut(resultadoRepo, entradaRepo);

        // Act
        var dto = await sut.HandleAsync(new ConsultarAdjudicabilidadPostulacionQuery(postulacionId), CancellationToken.None);

        // Assert
        dto.Adjudicable.Should().BeTrue();
        dto.MotivoNoAdjudicable.Should().BeNull();
        dto.PromovidaDeListaEspera.Should().BeTrue();
        dto.EstadoListaEspera.Should().Be("PROMOVIDA");
        dto.PosicionListaEspera.Should().Be(1);
        dto.FechaPromocionListaEspera.Should().Be(_fechaPromocion);
        dto.ProgramaBecaId.Should().Be(programaBecaId);
        dto.EstadoConfirmacionRanking.Should().Be("CONFIRMADO");
        dto.Clasificacion.Should().Be("LISTA_DE_ESPERA");
        dto.PosicionRanking.Should().Be(3);
        dto.MontoEstimadoBeca.Should().Be(1200.00m);
    }

    // HU 10.2 (RF-10): Postulación en LISTA_DE_ESPERA marcada solo ELEGIBLE_POR_VACANTE sigue no adjudicable.
    [Fact]
    public async Task ConsultarAdjudicabilidad_CuandoSoloElegiblePorVacante_RetornaAdjudicableFalse()
    {
        // Arrange (Stubs de lectura)
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var resultado = ResultadoConsolidadoMother.ConfirmadoConDetalle(
            convocatoriaId,
            postulacionId,
            posicionRanking: 3,
            montoEstimadoBeca: 1200.00m,
            clasificacion: ClasificacionRanking.ListaDeEspera);
        var entrada = EntradaListaEsperaMother.ElegiblePorVacante(
            convocatoriaId,
            postulacionId: postulacionId,
            posicionOrden: 1,
            montoEstimadoBecaSnapshot: 1200.00m);

        var resultadoRepo = Substitute.For<IResultadoConsolidadoRepository>();
        resultadoRepo.ObtenerPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>()).Returns(resultado);
        var entradaRepo = Substitute.For<IEntradaListaEsperaRepository>();
        entradaRepo.ObtenerPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>()).Returns(entrada);
        var sut = CrearSut(resultadoRepo, entradaRepo);

        // Act
        var dto = await sut.HandleAsync(new ConsultarAdjudicabilidadPostulacionQuery(postulacionId), CancellationToken.None);

        // Assert
        dto.Adjudicable.Should().BeFalse();
        dto.MotivoNoAdjudicable.Should().Be(RankingMapeador.MotivoFueraDeCupoEnListaDeEspera);
        dto.PromovidaDeListaEspera.Should().BeFalse();
        dto.EstadoListaEspera.Should().Be("ELEGIBLE_POR_VACANTE");
        dto.PosicionListaEspera.Should().Be(1);
        dto.FechaPromocionListaEspera.Should().BeNull();
    }

    // HU 10.2 (RF-10): Postulación DENTRO_DE_CUPO confirmada responde adjudicable sin consultar lista de espera.
    [Fact]
    public async Task ConsultarAdjudicabilidad_CuandoDentroDeCupo_NoConsultaListaEspera()
    {
        // Arrange (Stub de consolidado + Dummy de lista de espera)
        var postulacionId = UuidV7.Nuevo();
        var dentro = ResultadoConsolidadoMother.ConfirmadoConDetalle(
            postulacionId: postulacionId,
            posicionRanking: 1,
            montoEstimadoBeca: 1500.00m,
            clasificacion: ClasificacionRanking.DentroDeCupo);
        var resultadoRepo = Substitute.For<IResultadoConsolidadoRepository>();
        resultadoRepo.ObtenerPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>()).Returns(dentro);
        var entradaRepoDummy = Substitute.For<IEntradaListaEsperaRepository>();
        var sut = CrearSut(resultadoRepo, entradaRepoDummy);

        // Act
        var dto = await sut.HandleAsync(new ConsultarAdjudicabilidadPostulacionQuery(postulacionId), CancellationToken.None);

        // Assert
        dto.Adjudicable.Should().BeTrue();
        dto.PromovidaDeListaEspera.Should().BeFalse();
        entradaRepoDummy.ReceivedCalls().Should().BeEmpty();
    }

    // HU 10.2 (RF-10): Postulación en PROVISIONAL responde no adjudicable sin consultar lista de espera.
    [Fact]
    public async Task ConsultarAdjudicabilidad_CuandoProvisional_RetornaNoConfirmadoSinConsultarListaEspera()
    {
        // Arrange (Stub provisional + Dummy de lista de espera)
        var postulacionId = UuidV7.Nuevo();
        var provisional = ResultadoConsolidadoMother.Provisional(postulacionId: postulacionId);
        var resultadoRepo = Substitute.For<IResultadoConsolidadoRepository>();
        resultadoRepo.ObtenerPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>()).Returns(provisional);
        var entradaRepoDummy = Substitute.For<IEntradaListaEsperaRepository>();
        var sut = CrearSut(resultadoRepo, entradaRepoDummy);

        // Act
        var dto = await sut.HandleAsync(new ConsultarAdjudicabilidadPostulacionQuery(postulacionId), CancellationToken.None);

        // Assert
        dto.Adjudicable.Should().BeFalse();
        dto.MotivoNoAdjudicable.Should().Be(RankingMapeador.MotivoRankingNoConfirmado);
        entradaRepoDummy.ReceivedCalls().Should().BeEmpty();
    }

    // Contrato MS-POS <-> MS-BEC: Promovida de lista de espera ya OTORGADA retorna adjudicable = false con POSTULACION_YA_OTORGADA.
    [Fact]
    public async Task ConsultarAdjudicabilidad_CuandoPromovidaYaFueOtorgada_RetornaNoAdjudicableYaOtorgada()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var programaBecaId = UuidV7.Nuevo();
        var periodoAcademicoId = UuidV7.Nuevo();
        var usuarioId = UuidV7.Nuevo();
        var actorId = UuidV7.Nuevo();
        var docId = UuidV7.Nuevo();

        var postulante = Postulante.Crear(
            personaId: null,
            usuarioId,
            "V-23444555",
            "Carlos",
            "Pérez",
            new DatosContacto("carlos.perez@ascenso.local", "+584145550222"),
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            periodoAcademicoId,
            CondicionAcademicaIngreso.Matriculado,
            aceptaTratamientoDatos: true,
            _fechaPromocion.AddDays(-5),
            fechaNacimiento: new DateOnly(2003, 9, 20));

        var borrador = BorradorPostulacion.Crear(postulante.Id, convocatoriaId, programaBecaId, periodoAcademicoId, usuarioId, _fechaPromocion.AddDays(-2));
        borrador.RegistrarOReemplazarDocumento(docId, "notas.pdf", "application/pdf", 1024, $"borradores/{borrador.Id}/notas.pdf", new string('d', 64), usuarioId, _fechaPromocion.AddDays(-2));
        var postulacion = Postulacion.CrearDesdeBorrador(
            borrador,
            [new DocumentoRequeridoConvocatoria(docId, "NOTAS", "Notas", null, true, ["application/pdf"], 5)],
            usuarioId,
            _fechaPromocion.AddDays(-1));
        postulacion.HabilitarVerificacionDocumental(EstadoElegibilidadAutomatica.Aprobada, actorId, _fechaPromocion.AddHours(-6));
        postulacion.AprobarDocumento(docId, actorId, [docId], _fechaPromocion.AddHours(-5));
        postulacion.Otorgar(actorId, UuidV7.Nuevo(), "otorgar-promovida-1", _fechaPromocion.AddHours(-1));

        var resultado = ResultadoConsolidadoMother.ConfirmadoConDetalle(
            convocatoriaId,
            postulacion.Id,
            posicionRanking: 3,
            montoEstimadoBeca: 1200.00m,
            clasificacion: ClasificacionRanking.ListaDeEspera);
        var entrada = EntradaListaEsperaMother.Promovida(
            convocatoriaId,
            programaBecaId,
            postulacion.Id,
            posicionOrden: 1,
            montoEstimadoBecaSnapshot: 1200.00m,
            fechaPromocion: _fechaPromocion);

        var resultadoRepo = Substitute.For<IResultadoConsolidadoRepository>();
        resultadoRepo.ObtenerPorPostulacionAsync(postulacion.Id, Arg.Any<CancellationToken>()).Returns(resultado);
        var entradaRepo = Substitute.For<IEntradaListaEsperaRepository>();
        entradaRepo.ObtenerPorPostulacionAsync(postulacion.Id, Arg.Any<CancellationToken>()).Returns(entrada);
        var postulacionRepo = Substitute.For<IPostulacionRepository>();
        postulacionRepo.ObtenerPorIdAsync(postulacion.Id, Arg.Any<CancellationToken>()).Returns(postulacion);
        var postulanteRepo = Substitute.For<IPostulanteRepository>();
        postulanteRepo.ObtenerPorIdAsync(postulante.Id, Arg.Any<CancellationToken>()).Returns(postulante);

        var sut = CrearSut(resultadoRepo, entradaRepo, postulacionRepo, postulanteRepo);

        // Act
        var dto = await sut.HandleAsync(new ConsultarAdjudicabilidadPostulacionQuery(postulacion.Id), CancellationToken.None);

        // Assert
        dto.Adjudicable.Should().BeFalse();
        dto.MotivoNoAdjudicable.Should().Be(RankingMapeador.MotivoPostulacionYaOtorgada);
        dto.PromovidaDeListaEspera.Should().BeTrue();
        dto.ProgramaBecaId.Should().Be(programaBecaId);
        dto.PeriodoAcademicoId.Should().Be(periodoAcademicoId);
    }
}
