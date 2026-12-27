using Ascenso.Postulaciones.Application.Consolidacion.Consultas.ConsultarAdjudicabilidadPostulacion;
using Ascenso.Postulaciones.Application.Consolidacion.DTOs;
using Ascenso.Postulaciones.Application.Tests.ObjectMothers;
using Ascenso.Postulaciones.Domain.Borradores.Agregados;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Consolidacion.Agregados;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.Interfaces.Contratos;
using Ascenso.Postulaciones.Domain.ListaEspera.Agregados;
using Ascenso.Postulaciones.Domain.Postulaciones.Agregados;
using Ascenso.Postulaciones.Domain.Postulantes.Agregados;
using Ascenso.Postulaciones.Domain.Postulantes.ObjetosValor;
using FluentAssertions;
using FluentValidation;
using NSubstitute;

namespace Ascenso.Postulaciones.Application.Tests.RF09_Consolidacion;

// RF-09 (HU 9.2): Caso de uso ConsultarAdjudicabilidadPostulacionQueryHandler — compuerta de adjudicabilidad para MS-BEC.
public sealed class ConsultarAdjudicabilidadPostulacionQueryHandlerTests
{
    private static readonly DateTimeOffset _fechaBase =
        new(2026, 11, 26, 10, 0, 0, TimeSpan.Zero);

    private static ConsultarAdjudicabilidadPostulacionQueryHandler CrearSut(
        IResultadoConsolidadoRepository? resultadoRepo = null,
        IEntradaListaEsperaRepository? listaEsperaRepo = null,
        IPostulacionRepository? postulacionRepo = null,
        IPostulanteRepository? postulanteRepo = null)
        => new(
            resultadoRepo ?? Substitute.For<IResultadoConsolidadoRepository>(),
            listaEsperaRepo ?? Substitute.For<IEntradaListaEsperaRepository>(),
            postulacionRepo ?? Substitute.For<IPostulacionRepository>(),
            postulanteRepo ?? Substitute.For<IPostulanteRepository>(),
            new ConsultarAdjudicabilidadPostulacionQueryValidator());

    private static (Postulante Postulante, Postulacion Postulacion) CrearPostulanteYPostulacion(
        Guid convocatoriaId,
        Guid programaBecaId,
        Guid periodoAcademicoId,
        Guid universidadAliadaId,
        Guid carreraId,
        bool otorgada = false,
        bool retirada = false,
        string nombres = "Elena",
        string apellidos = "Martínez",
        string numeroDocumento = "V-24555111")
    {
        var usuarioId = UuidV7.Nuevo(_fechaBase);
        var actorId = UuidV7.Nuevo(_fechaBase);
        var documentoId = UuidV7.Nuevo(_fechaBase);
        var postulante = Postulante.Crear(
            personaId: null,
            usuarioId,
            numeroDocumento,
            nombres,
            apellidos,
            new DatosContacto("postulante.adjudicable@ascenso.local", "+584125550111"),
            universidadAliadaId,
            carreraId,
            periodoAcademicoId,
            CondicionAcademicaIngreso.Matriculado,
            aceptaTratamientoDatos: true,
            _fechaBase.AddDays(-5),
            fechaNacimiento: new DateOnly(2004, 5, 10));

        var borrador = BorradorPostulacion.Crear(
            postulante.Id,
            convocatoriaId,
            programaBecaId,
            periodoAcademicoId,
            usuarioId,
            _fechaBase.AddDays(-2));
        borrador.RegistrarOReemplazarDocumento(
            documentoId,
            "notas.pdf",
            "application/pdf",
            1024,
            $"borradores/{borrador.Id}/notas.pdf",
            new string('c', 64),
            usuarioId,
            _fechaBase.AddDays(-2));

        DocumentoRequeridoConvocatoria[] requisitos =
        [
            new DocumentoRequeridoConvocatoria(
                documentoId,
                "NOTAS",
                "Constancia de notas",
                null,
                Obligatorio: true,
                ["application/pdf"],
                5)
        ];

        var postulacion = Postulacion.CrearDesdeBorrador(borrador, requisitos, usuarioId, _fechaBase.AddDays(-1));
        if (retirada)
        {
            postulacion.RetirarVoluntariamente(usuarioId, _fechaBase.AddHours(-12));
            return (postulante, postulacion);
        }

        postulacion.HabilitarVerificacionDocumental(
            EstadoElegibilidadAutomatica.Aprobada,
            actorId,
            _fechaBase.AddHours(-12));
        postulacion.AprobarDocumento(
            documentoId,
            actorId,
            [documentoId],
            _fechaBase.AddHours(-10));

        if (otorgada)
        {
            postulacion.Otorgar(actorId, UuidV7.Nuevo(_fechaBase), "otorgar-oferta-1", _fechaBase.AddHours(-1));
        }

        return (postulante, postulacion);
    }

    // HU 9.2 (RF-09): PostulacionId vacío falla validación con RANKING_INVALIDO sin invocar repositorios.
    [Fact]
    public async Task ConsultarAdjudicabilidad_ConPostulacionIdVacio_LanzaValidacionConCodigoRankingInvalido()
    {
        // Arrange (Dummies de repositorios)
        var resultadoRepo = Substitute.For<IResultadoConsolidadoRepository>();
        var listaEsperaRepo = Substitute.For<IEntradaListaEsperaRepository>();
        var postulacionRepo = Substitute.For<IPostulacionRepository>();
        var postulanteRepo = Substitute.For<IPostulanteRepository>();
        var sut = CrearSut(resultadoRepo, listaEsperaRepo, postulacionRepo, postulanteRepo);

        // Act
        var accion = () => sut.HandleAsync(new ConsultarAdjudicabilidadPostulacionQuery(Guid.Empty));

        // Assert
        var ex = await accion.Should().ThrowAsync<ValidationException>();
        ex.Which.Errors.Should().OnlyContain(e => e.ErrorCode == RankingInvalidoException.CodigoError);
        resultadoRepo.ReceivedCalls().Should().BeEmpty();
        listaEsperaRepo.ReceivedCalls().Should().BeEmpty();
        postulacionRepo.ReceivedCalls().Should().BeEmpty();
        postulanteRepo.ReceivedCalls().Should().BeEmpty();
    }

    // HU 9.2 (RF-09 / INT-2): Resultado CONFIRMADO y DENTRO_DE_CUPO en EN_EVALUACION retorna Adjudicable=true y los 7 campos requeridos por MS-BEC.
    [Fact]
    public async Task ConsultarAdjudicabilidad_ConfirmadoDentroDeCupo_RetornaAdjudicableTrueYCamposCompletosParaMsBecas()
    {
        // Arrange (Stubs resultadoRepo, postulacionRepo y postulanteRepo + Dummy listaEsperaRepo)
        using var cts = new CancellationTokenSource();
        var convocatoriaId = UuidV7.Nuevo(_fechaBase);
        var programaBecaId = UuidV7.Nuevo(_fechaBase);
        var periodoAcademicoId = UuidV7.Nuevo(_fechaBase);
        var universidadAliadaId = UuidV7.Nuevo(_fechaBase);
        var carreraId = UuidV7.Nuevo(_fechaBase);
        var (postulante, postulacion) = CrearPostulanteYPostulacion(
            convocatoriaId,
            programaBecaId,
            periodoAcademicoId,
            universidadAliadaId,
            carreraId,
            nombres: "Mariana",
            apellidos: "Salazar",
            numeroDocumento: "V-28456123");
        var fechaConf = _fechaBase.AddHours(2);
        var resultado = ResultadoConsolidadoMother.ConfirmadoConDetalle(
            convocatoriaId,
            postulacion.Id,
            puntajeConsolidado: 94.00m,
            posicionRanking: 1,
            montoEstimadoBeca: 1500.00m,
            clasificacion: ClasificacionRanking.DentroDeCupo,
            fechaConfirmacion: fechaConf);

        var resultadoRepo = Substitute.For<IResultadoConsolidadoRepository>();
        resultadoRepo.ObtenerPorPostulacionAsync(postulacion.Id, cts.Token).Returns(resultado);
        var postulacionRepo = Substitute.For<IPostulacionRepository>();
        postulacionRepo.ObtenerPorIdAsync(postulacion.Id, cts.Token).Returns(postulacion);
        var postulanteRepo = Substitute.For<IPostulanteRepository>();
        postulanteRepo.ObtenerPorIdAsync(postulante.Id, cts.Token).Returns(postulante);
        var listaEsperaRepo = Substitute.For<IEntradaListaEsperaRepository>();

        var sut = CrearSut(resultadoRepo, listaEsperaRepo, postulacionRepo, postulanteRepo);

        // Act
        var dto = await sut.HandleAsync(new ConsultarAdjudicabilidadPostulacionQuery(postulacion.Id), cts.Token);

        // Assert
        dto.PostulacionId.Should().Be(postulacion.Id);
        dto.ConvocatoriaOrigenId.Should().Be(convocatoriaId);
        dto.Adjudicable.Should().BeTrue();
        dto.MotivoNoAdjudicable.Should().BeNull();
        dto.EstadoConfirmacionRanking.Should().Be("CONFIRMADO");
        dto.Clasificacion.Should().Be("DENTRO_DE_CUPO");
        dto.PosicionRanking.Should().Be(1);
        dto.MontoEstimadoBeca.Should().Be(1500.00m);
        dto.FechaConfirmacionRanking.Should().Be(fechaConf);
        dto.ProgramaBecaId.Should().Be(programaBecaId);
        dto.PeriodoAcademicoId.Should().Be(periodoAcademicoId);
        dto.UniversidadAliadaId.Should().Be(universidadAliadaId);
        dto.CarreraId.Should().Be(carreraId);
        dto.PostulanteEstudianteId.Should().Be(postulante.Id);
        dto.NombreEstudiante.Should().Be("Mariana Salazar");
        dto.NumeroDocumentoEstudiante.Should().Be("V-28456123");
        listaEsperaRepo.ReceivedCalls().Should().BeEmpty();
    }

    // HU 9.2 (RF-09): Resultado PROVISIONAL retorna Adjudicable=false con motivo RANKING_NO_CONFIRMADO y conserva los datos de postulación/estudiante.
    [Fact]
    public async Task ConsultarAdjudicabilidad_EnEstadoProvisional_RetornaNoAdjudicableConMotivoRankingNoConfirmado()
    {
        // Arrange (Stubs resultado provisional, postulación y postulante + Dummy listaEsperaRepo)
        var convocatoriaId = UuidV7.Nuevo(_fechaBase);
        var programaBecaId = UuidV7.Nuevo(_fechaBase);
        var periodoAcademicoId = UuidV7.Nuevo(_fechaBase);
        var universidadAliadaId = UuidV7.Nuevo(_fechaBase);
        var carreraId = UuidV7.Nuevo(_fechaBase);
        var (postulante, postulacion) = CrearPostulanteYPostulacion(
            convocatoriaId,
            programaBecaId,
            periodoAcademicoId,
            universidadAliadaId,
            carreraId,
            nombres: "Carlos",
            apellidos: "Mendoza",
            numeroDocumento: "V-29111222");
        var resultado = ResultadoConsolidadoMother.Provisional(
            convocatoriaId: convocatoriaId,
            postulacionId: postulacion.Id,
            puntajeConsolidado: 92.00m);
        var resultadoRepo = Substitute.For<IResultadoConsolidadoRepository>();
        resultadoRepo.ObtenerPorPostulacionAsync(postulacion.Id, Arg.Any<CancellationToken>()).Returns(resultado);
        var postulacionRepo = Substitute.For<IPostulacionRepository>();
        postulacionRepo.ObtenerPorIdAsync(postulacion.Id, Arg.Any<CancellationToken>()).Returns(postulacion);
        var postulanteRepo = Substitute.For<IPostulanteRepository>();
        postulanteRepo.ObtenerPorIdAsync(postulante.Id, Arg.Any<CancellationToken>()).Returns(postulante);
        var listaEsperaRepo = Substitute.For<IEntradaListaEsperaRepository>();

        var sut = CrearSut(resultadoRepo, listaEsperaRepo, postulacionRepo, postulanteRepo);

        // Act
        var dto = await sut.HandleAsync(new ConsultarAdjudicabilidadPostulacionQuery(postulacion.Id));

        // Assert
        dto.Adjudicable.Should().BeFalse();
        dto.MotivoNoAdjudicable.Should().Be(RankingMapeador.MotivoRankingNoConfirmado);
        dto.EstadoConfirmacionRanking.Should().Be("PROVISIONAL");
        dto.Clasificacion.Should().BeNull();
        dto.PosicionRanking.Should().BeNull();
        dto.MontoEstimadoBeca.Should().BeNull();
        dto.FechaConfirmacionRanking.Should().BeNull();
        dto.ProgramaBecaId.Should().Be(programaBecaId);
        dto.PeriodoAcademicoId.Should().Be(periodoAcademicoId);
        dto.UniversidadAliadaId.Should().Be(universidadAliadaId);
        dto.CarreraId.Should().Be(carreraId);
        dto.PostulanteEstudianteId.Should().Be(postulante.Id);
        dto.NombreEstudiante.Should().Be("Carlos Mendoza");
        dto.NumeroDocumentoEstudiante.Should().Be("V-29111222");
        listaEsperaRepo.ReceivedCalls().Should().BeEmpty();
    }

    // HU 9.2 (RF-09): Resultado CONFIRMADO en LISTA_DE_ESPERA sin promoción retorna Adjudicable=false con FUERA_DE_CUPO_EN_LISTA_DE_ESPERA y datos completos.
    [Fact]
    public async Task ConsultarAdjudicabilidad_ConfirmadoEnListaDeEsperaSinPromocion_RetornaNoAdjudicableFueraDeCupo()
    {
        // Arrange (Stubs resultado confirmado en lista de espera, postulación, postulante y sin entrada promovida)
        var convocatoriaId = UuidV7.Nuevo(_fechaBase);
        var programaBecaId = UuidV7.Nuevo(_fechaBase);
        var periodoAcademicoId = UuidV7.Nuevo(_fechaBase);
        var universidadAliadaId = UuidV7.Nuevo(_fechaBase);
        var carreraId = UuidV7.Nuevo(_fechaBase);
        var (postulante, postulacion) = CrearPostulanteYPostulacion(
            convocatoriaId,
            programaBecaId,
            periodoAcademicoId,
            universidadAliadaId,
            carreraId,
            nombres: "Sofía",
            apellidos: "Paredes",
            numeroDocumento: "V-30444555");
        var fechaConf = _fechaBase.AddHours(2);
        var resultado = ResultadoConsolidadoMother.ConfirmadoConDetalle(
            convocatoriaId: convocatoriaId,
            postulacionId: postulacion.Id,
            puntajeConsolidado: 78.00m,
            posicionRanking: 5,
            montoEstimadoBeca: 1200.00m,
            clasificacion: ClasificacionRanking.ListaDeEspera,
            fechaConfirmacion: fechaConf);

        var resultadoRepo = Substitute.For<IResultadoConsolidadoRepository>();
        resultadoRepo.ObtenerPorPostulacionAsync(postulacion.Id, Arg.Any<CancellationToken>()).Returns(resultado);
        var listaEsperaRepo = Substitute.For<IEntradaListaEsperaRepository>();
        listaEsperaRepo.ObtenerPorPostulacionAsync(postulacion.Id, Arg.Any<CancellationToken>())
            .Returns((EntradaListaEspera?)null);
        var postulacionRepo = Substitute.For<IPostulacionRepository>();
        postulacionRepo.ObtenerPorIdAsync(postulacion.Id, Arg.Any<CancellationToken>()).Returns(postulacion);
        var postulanteRepo = Substitute.For<IPostulanteRepository>();
        postulanteRepo.ObtenerPorIdAsync(postulante.Id, Arg.Any<CancellationToken>()).Returns(postulante);

        var sut = CrearSut(resultadoRepo, listaEsperaRepo, postulacionRepo, postulanteRepo);

        // Act
        var dto = await sut.HandleAsync(new ConsultarAdjudicabilidadPostulacionQuery(postulacion.Id));

        // Assert
        dto.Adjudicable.Should().BeFalse();
        dto.MotivoNoAdjudicable.Should().Be(RankingMapeador.MotivoFueraDeCupoEnListaDeEspera);
        dto.EstadoConfirmacionRanking.Should().Be("CONFIRMADO");
        dto.Clasificacion.Should().Be("LISTA_DE_ESPERA");
        dto.PosicionRanking.Should().Be(5);
        dto.MontoEstimadoBeca.Should().Be(1200.00m);
        dto.FechaConfirmacionRanking.Should().Be(fechaConf);
        dto.ProgramaBecaId.Should().Be(programaBecaId);
        dto.PeriodoAcademicoId.Should().Be(periodoAcademicoId);
        dto.UniversidadAliadaId.Should().Be(universidadAliadaId);
        dto.CarreraId.Should().Be(carreraId);
        dto.PostulanteEstudianteId.Should().Be(postulante.Id);
        dto.NombreEstudiante.Should().Be("Sofía Paredes");
        dto.NumeroDocumentoEstudiante.Should().Be("V-30444555");
    }

    // HU 9.2 (RF-09): Si no existe resultado consolidado para la postulación lanza ResultadoConsolidadoNoEncontradoException (404) sin consultar repositorios adicionales.
    [Fact]
    public async Task ConsultarAdjudicabilidad_CuandoNoExisteResultado_LanzaNoEncontrado()
    {
        // Arrange (Stub resultado devuelve null + Dummies de repositorios posteriores)
        var postulacionId = UuidV7.Nuevo(_fechaBase);
        var resultadoRepo = Substitute.For<IResultadoConsolidadoRepository>();
        resultadoRepo.ObtenerPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns((ResultadoConsolidadoRanking?)null);
        var postulacionRepo = Substitute.For<IPostulacionRepository>();
        var postulanteRepo = Substitute.For<IPostulanteRepository>();

        var sut = CrearSut(
            resultadoRepo: resultadoRepo,
            postulacionRepo: postulacionRepo,
            postulanteRepo: postulanteRepo);

        // Act
        var accion = () => sut.HandleAsync(new ConsultarAdjudicabilidadPostulacionQuery(postulacionId));

        // Assert
        await accion.Should()
            .ThrowAsync<ResultadoConsolidadoNoEncontradoException>()
            .Where(ex => ex.Codigo == "RESULTADO_CONSOLIDADO_NO_ENCONTRADO" && ex.EstadoHttp == 404);
        postulacionRepo.ReceivedCalls().Should().BeEmpty();
        postulanteRepo.ReceivedCalls().Should().BeEmpty();
    }

    // Contrato MS-POS <-> MS-BEC: Postulación ya OTORGADA no es adjudicable aunque el ranking esté CONFIRMADO dentro de cupo.
    [Fact]
    public async Task ConsultarAdjudicabilidad_CuandoPostulacionYaEstaOtorgada_RetornaNoAdjudicableYaOtorgada()
    {
        // Arrange (Stubs resultado confirmado, postulación otorgada y postulante + Dummy listaEsperaRepo)
        var convocatoriaId = UuidV7.Nuevo(_fechaBase);
        var programaBecaId = UuidV7.Nuevo(_fechaBase);
        var periodoAcademicoId = UuidV7.Nuevo(_fechaBase);
        var (postulante, postulacion) = CrearPostulanteYPostulacion(
            convocatoriaId,
            programaBecaId,
            periodoAcademicoId,
            UuidV7.Nuevo(_fechaBase),
            UuidV7.Nuevo(_fechaBase),
            otorgada: true);

        var resultado = ResultadoConsolidadoMother.ConfirmadoConDetalle(
            convocatoriaId,
            postulacion.Id,
            posicionRanking: 1,
            montoEstimadoBeca: 1500.00m,
            clasificacion: ClasificacionRanking.DentroDeCupo,
            fechaConfirmacion: _fechaBase.AddHours(2));

        var resultadoRepo = Substitute.For<IResultadoConsolidadoRepository>();
        resultadoRepo.ObtenerPorPostulacionAsync(postulacion.Id, Arg.Any<CancellationToken>()).Returns(resultado);
        var listaEsperaRepo = Substitute.For<IEntradaListaEsperaRepository>();
        var postulacionRepo = Substitute.For<IPostulacionRepository>();
        postulacionRepo.ObtenerPorIdAsync(postulacion.Id, Arg.Any<CancellationToken>()).Returns(postulacion);
        var postulanteRepo = Substitute.For<IPostulanteRepository>();
        postulanteRepo.ObtenerPorIdAsync(postulante.Id, Arg.Any<CancellationToken>()).Returns(postulante);

        var sut = CrearSut(resultadoRepo, listaEsperaRepo, postulacionRepo, postulanteRepo);

        // Act
        var dto = await sut.HandleAsync(new ConsultarAdjudicabilidadPostulacionQuery(postulacion.Id));

        // Assert
        dto.Adjudicable.Should().BeFalse();
        dto.MotivoNoAdjudicable.Should().Be(RankingMapeador.MotivoPostulacionYaOtorgada);
        dto.ProgramaBecaId.Should().Be(programaBecaId);
        dto.PeriodoAcademicoId.Should().Be(periodoAcademicoId);
        listaEsperaRepo.ReceivedCalls().Should().BeEmpty();
    }

    // Contrato MS-POS <-> MS-BEC: Postulación fuera de EN_EVALUACION (ej. RETIRADA) no es adjudicable.
    [Fact]
    public async Task ConsultarAdjudicabilidad_CuandoPostulacionEstaRetirada_RetornaNoAdjudicableNoTransicionable()
    {
        // Arrange (Stubs resultado confirmado, postulación retirada y postulante + Dummy listaEsperaRepo)
        var convocatoriaId = UuidV7.Nuevo(_fechaBase);
        var (postulante, postulacion) = CrearPostulanteYPostulacion(
            convocatoriaId,
            UuidV7.Nuevo(_fechaBase),
            UuidV7.Nuevo(_fechaBase),
            UuidV7.Nuevo(_fechaBase),
            UuidV7.Nuevo(_fechaBase),
            retirada: true);

        var resultado = ResultadoConsolidadoMother.ConfirmadoConDetalle(
            convocatoriaId,
            postulacion.Id,
            posicionRanking: 1,
            montoEstimadoBeca: 1500.00m,
            clasificacion: ClasificacionRanking.DentroDeCupo,
            fechaConfirmacion: _fechaBase.AddHours(2));

        var resultadoRepo = Substitute.For<IResultadoConsolidadoRepository>();
        resultadoRepo.ObtenerPorPostulacionAsync(postulacion.Id, Arg.Any<CancellationToken>()).Returns(resultado);
        var listaEsperaRepo = Substitute.For<IEntradaListaEsperaRepository>();
        var postulacionRepo = Substitute.For<IPostulacionRepository>();
        postulacionRepo.ObtenerPorIdAsync(postulacion.Id, Arg.Any<CancellationToken>()).Returns(postulacion);
        var postulanteRepo = Substitute.For<IPostulanteRepository>();
        postulanteRepo.ObtenerPorIdAsync(postulante.Id, Arg.Any<CancellationToken>()).Returns(postulante);

        var sut = CrearSut(resultadoRepo, listaEsperaRepo, postulacionRepo, postulanteRepo);

        // Act
        var dto = await sut.HandleAsync(new ConsultarAdjudicabilidadPostulacionQuery(postulacion.Id));

        // Assert
        dto.Adjudicable.Should().BeFalse();
        dto.MotivoNoAdjudicable.Should().Be(RankingMapeador.MotivoPostulacionNoTransicionable);
        listaEsperaRepo.ReceivedCalls().Should().BeEmpty();
    }
}
