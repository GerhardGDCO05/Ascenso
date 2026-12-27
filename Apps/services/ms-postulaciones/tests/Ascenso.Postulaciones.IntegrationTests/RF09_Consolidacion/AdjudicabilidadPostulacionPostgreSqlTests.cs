using System.Globalization;
using System.Net;
using System.Text.Json;
using Ascenso.Postulaciones.Api.Seguridad;
using Ascenso.Postulaciones.Application.Consolidacion.DTOs;
using Ascenso.Postulaciones.Domain.Borradores.Agregados;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Consolidacion.Agregados;
using Ascenso.Postulaciones.Domain.Consolidacion.ObjetosValor;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces.Contratos;
using Ascenso.Postulaciones.Domain.Postulaciones.Agregados;
using Ascenso.Postulaciones.Domain.Postulantes.Agregados;
using Ascenso.Postulaciones.Domain.Postulantes.ObjetosValor;
using Ascenso.Postulaciones.IntegrationTests.Compartido;
using Ascenso.Postulaciones.IntegrationTests.Persistencia;
using FluentAssertions;

namespace Ascenso.Postulaciones.IntegrationTests.RF09_Consolidacion;

// RF-09 / INT-2: Integración E2E en PostgreSQL real para GET /internal/v1/postulaciones/{id}/adjudicable (paridad 1:1 con PostulacionesClient de MS-BEC).
[Collection(ColeccionPostgreSql.Nombre)]
public sealed class AdjudicabilidadPostulacionPostgreSqlTests
{
    private static readonly DateTimeOffset _fechaFijaUtc = new(2026, 12, 23, 14, 0, 0, TimeSpan.Zero);
    private static readonly JsonSerializerOptions _opcionesJsonWeb = new(JsonSerializerDefaults.Web);
    private readonly PostgreSqlFixture _fixture;

    public AdjudicabilidadPostulacionPostgreSqlTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    // RF-09 / INT-2: En PostgreSQL real, GET /adjudicable devuelve los 7 campos requeridos por MS-BEC en camelCase (incluyendo programaBecaId), bloquea OTORGADA con POSTULACION_YA_OTORGADA y retorna 404 si no existe.
    [Fact]
    public async Task ConsultarAdjudicabilidadHttp_EnPostgreSqlReal_DevuelveSieteCamposExactosBloqueaOtorgadaY404CuandoNoExiste()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo(_fechaFijaUtc);
        var programaBecaId = UuidV7.Nuevo(_fechaFijaUtc);
        var periodoAcademicoId = UuidV7.Nuevo(_fechaFijaUtc);
        var universidadAliadaId = UuidV7.Nuevo(_fechaFijaUtc);
        var carreraId = UuidV7.Nuevo(_fechaFijaUtc);
        var postulacionInexistenteId = UuidV7.Nuevo(_fechaFijaUtc);
        var numeroDocumentoBase = ((uint)convocatoriaId.GetHashCode() % 800_000_000u) + 100_000_000u;

        var (postulanteDentro, postulacionDentro) = await SembrarPostulacionConResultadoAsync(
            convocatoriaId,
            programaBecaId,
            periodoAcademicoId,
            universidadAliadaId,
            carreraId,
            nombres: "Valeria",
            apellidos: "Montoya",
            numeroDocumento: $"V-{(numeroDocumentoBase + 0u).ToString(CultureInfo.InvariantCulture)}",
            confirmadoDentroDeCupo: true);

        var (postulanteProvisional, postulacionProvisional) = await SembrarPostulacionConResultadoAsync(
            convocatoriaId,
            programaBecaId,
            periodoAcademicoId,
            universidadAliadaId,
            carreraId,
            nombres: "Gabriel",
            apellidos: "Quintero",
            numeroDocumento: $"V-{(numeroDocumentoBase + 1u).ToString(CultureInfo.InvariantCulture)}",
            confirmadoDentroDeCupo: false);

        var (postulanteOtorgada, postulacionOtorgada) = await SembrarPostulacionConResultadoAsync(
            convocatoriaId,
            programaBecaId,
            periodoAcademicoId,
            universidadAliadaId,
            carreraId,
            nombres: "Camila",
            apellidos: "Herrera",
            numeroDocumento: $"V-{(numeroDocumentoBase + 2u).ToString(CultureInfo.InvariantCulture)}",
            confirmadoDentroDeCupo: true,
            otorgada: true,
            posicionRanking: 2);

        using var fabricaBase = PostulacionesWebApplicationFactory.Crear(
            cadenaConexionPostgreSql: _fixture.CadenaConexion,
            reloj: new FakeTimeProvider(_fechaFijaUtc));
        using var fabrica = fabricaBase.WithWebHostBuilder(builder =>
            builder.UseSetting("Mensajeria:Habilitada", "false"));
        using var cliente = PostulacionesWebApplicationFactory.CrearClienteTokenServicio(
            fabrica,
            scopes: [PoliticasAutorizacionConsolidacion.ScopeLecturaInterna]);

        // Act
        var respAdjudicable = await cliente.GetAsync($"/internal/v1/postulaciones/{postulacionDentro.Id}/adjudicable");
        var respProvisional = await cliente.GetAsync($"/internal/v1/postulaciones/{postulacionProvisional.Id}/adjudicable");
        var respOtorgada = await cliente.GetAsync($"/internal/v1/postulaciones/{postulacionOtorgada.Id}/adjudicable");
        var respNoExiste = await cliente.GetAsync($"/internal/v1/postulaciones/{postulacionInexistenteId}/adjudicable");

        // Assert — 1. Adjudicable confirmado dentro de cupo con los 7 campos reales en camelCase
        respAdjudicable.StatusCode.Should().Be(HttpStatusCode.OK);
        var jsonAdjudicable = await respAdjudicable.Content.ReadAsStringAsync();
        using (var doc = JsonDocument.Parse(jsonAdjudicable))
        {
            var raiz = doc.RootElement;
            raiz.GetProperty("postulacionId").GetGuid().Should().Be(postulacionDentro.Id);
            raiz.GetProperty("convocatoriaOrigenId").GetGuid().Should().Be(convocatoriaId);
            raiz.GetProperty("adjudicable").GetBoolean().Should().BeTrue();
            raiz.GetProperty("programaBecaId").GetGuid().Should().Be(programaBecaId);
            raiz.GetProperty("periodoAcademicoId").GetGuid().Should().Be(periodoAcademicoId);
            raiz.GetProperty("universidadAliadaId").GetGuid().Should().Be(universidadAliadaId);
            raiz.GetProperty("carreraId").GetGuid().Should().Be(carreraId);
            raiz.GetProperty("postulanteEstudianteId").GetGuid().Should().Be(postulanteDentro.Id);
            raiz.GetProperty("nombreEstudiante").GetString().Should().Be("Valeria Montoya");
            raiz.GetProperty("numeroDocumentoEstudiante").GetString().Should().Be(postulanteDentro.NumeroDocumentoIdentidad);
        }

        var dtoAdjudicable = JsonSerializer.Deserialize<AdjudicabilidadPostulacionDto>(jsonAdjudicable, _opcionesJsonWeb);
        dtoAdjudicable.Should().NotBeNull();
        dtoAdjudicable!.Adjudicable.Should().BeTrue();
        dtoAdjudicable.EstadoConfirmacionRanking.Should().Be("CONFIRMADO");
        dtoAdjudicable.Clasificacion.Should().Be("DENTRO_DE_CUPO");
        dtoAdjudicable.ProgramaBecaId.Should().Be(programaBecaId);
        dtoAdjudicable.PeriodoAcademicoId.Should().Be(periodoAcademicoId);
        dtoAdjudicable.UniversidadAliadaId.Should().Be(universidadAliadaId);
        dtoAdjudicable.CarreraId.Should().Be(carreraId);
        dtoAdjudicable.PostulanteEstudianteId.Should().Be(postulanteDentro.Id);
        dtoAdjudicable.NombreEstudiante.Should().Be("Valeria Montoya");
        dtoAdjudicable.NumeroDocumentoEstudiante.Should().Be(postulanteDentro.NumeroDocumentoIdentidad);

        // Assert — 2. No adjudicable (PROVISIONAL) también entrega metadatos consistentes
        respProvisional.StatusCode.Should().Be(HttpStatusCode.OK);
        var dtoProvisional = JsonSerializer.Deserialize<AdjudicabilidadPostulacionDto>(
            await respProvisional.Content.ReadAsStringAsync(),
            _opcionesJsonWeb);
        dtoProvisional.Should().NotBeNull();
        dtoProvisional!.Adjudicable.Should().BeFalse();
        dtoProvisional.MotivoNoAdjudicable.Should().Be(RankingMapeador.MotivoRankingNoConfirmado);
        dtoProvisional.ProgramaBecaId.Should().Be(programaBecaId);
        dtoProvisional.PeriodoAcademicoId.Should().Be(periodoAcademicoId);
        dtoProvisional.UniversidadAliadaId.Should().Be(universidadAliadaId);
        dtoProvisional.CarreraId.Should().Be(carreraId);
        dtoProvisional.PostulanteEstudianteId.Should().Be(postulanteProvisional.Id);
        dtoProvisional.NombreEstudiante.Should().Be("Gabriel Quintero");
        dtoProvisional.NumeroDocumentoEstudiante.Should().Be(postulanteProvisional.NumeroDocumentoIdentidad);

        // Assert — 3. Postulación ya OTORGADA retorna adjudicable=false con POSTULACION_YA_OTORGADA
        respOtorgada.StatusCode.Should().Be(HttpStatusCode.OK);
        var dtoOtorgada = JsonSerializer.Deserialize<AdjudicabilidadPostulacionDto>(
            await respOtorgada.Content.ReadAsStringAsync(),
            _opcionesJsonWeb);
        dtoOtorgada.Should().NotBeNull();
        dtoOtorgada!.Adjudicable.Should().BeFalse();
        dtoOtorgada.MotivoNoAdjudicable.Should().Be(RankingMapeador.MotivoPostulacionYaOtorgada);
        dtoOtorgada.ProgramaBecaId.Should().Be(programaBecaId);
        dtoOtorgada.PeriodoAcademicoId.Should().Be(periodoAcademicoId);
        dtoOtorgada.UniversidadAliadaId.Should().Be(universidadAliadaId);
        dtoOtorgada.CarreraId.Should().Be(carreraId);
        dtoOtorgada.PostulanteEstudianteId.Should().Be(postulanteOtorgada.Id);
        dtoOtorgada.NombreEstudiante.Should().Be("Camila Herrera");
        dtoOtorgada.NumeroDocumentoEstudiante.Should().Be(postulanteOtorgada.NumeroDocumentoIdentidad);

        // Assert — 4. Postulación inexistente retorna 404
        respNoExiste.StatusCode.Should().Be(HttpStatusCode.NotFound);
        using var docError = JsonDocument.Parse(await respNoExiste.Content.ReadAsStringAsync());
        docError.RootElement.GetProperty("codigo").GetString()
            .Should().Be(ResultadoConsolidadoNoEncontradoException.CodigoError);
    }

    private async Task<(Postulante Postulante, Postulacion Postulacion)> SembrarPostulacionConResultadoAsync(
        Guid convocatoriaId,
        Guid programaBecaId,
        Guid periodoAcademicoId,
        Guid universidadAliadaId,
        Guid carreraId,
        string nombres,
        string apellidos,
        string numeroDocumento,
        bool confirmadoDentroDeCupo,
        bool otorgada = false,
        int posicionRanking = 1)
    {
        var usuarioId = UuidV7.Nuevo(_fechaFijaUtc);
        var documentoRequeridoId = UuidV7.Nuevo(_fechaFijaUtc);

        var postulante = Postulante.Crear(
            personaId: null,
            usuarioId,
            numeroDocumento,
            nombres,
            apellidos,
            new DatosContacto($"{nombres.ToLowerInvariant()}.{usuarioId:N}@ascenso.test", "+584121234567"),
            universidadAliadaId,
            carreraId,
            periodoAcademicoId,
            CondicionAcademicaIngreso.Matriculado,
            aceptaTratamientoDatos: true,
            _fechaFijaUtc.AddDays(-5),
            fechaNacimiento: new DateOnly(2004, 3, 18));

        var borrador = BorradorPostulacion.Crear(
            postulante.Id,
            convocatoriaId,
            programaBecaId,
            periodoAcademicoId,
            usuarioId,
            _fechaFijaUtc.AddDays(-3));
        borrador.RegistrarOReemplazarDocumento(
            documentoRequeridoId,
            "notas.pdf",
            "application/pdf",
            2048,
            $"borradores/{borrador.Id}/notas.pdf",
            new string('d', 64),
            usuarioId,
            _fechaFijaUtc.AddDays(-3));

        IReadOnlyCollection<DocumentoRequeridoConvocatoria> requisitos =
        [
            new DocumentoRequeridoConvocatoria(
                documentoRequeridoId,
                "NOTAS",
                "Notas certificadas",
                null,
                Obligatorio: true,
                ["application/pdf"],
                5)
        ];

        var postulacion = Postulacion.CrearDesdeBorrador(borrador, requisitos, usuarioId, _fechaFijaUtc.AddDays(-2));
        borrador.MarcarComoEnviado(usuarioId, _fechaFijaUtc.AddDays(-2));
        postulacion.HabilitarVerificacionDocumental(
            EstadoElegibilidadAutomatica.Aprobada,
            UsuarioSistema.Id,
            _fechaFijaUtc.AddDays(-2).AddMinutes(1));
        postulacion.AprobarDocumento(
            documentoRequeridoId,
            UsuarioSistema.Id,
            [documentoRequeridoId],
            _fechaFijaUtc.AddDays(-2).AddMinutes(2));

        if (otorgada)
        {
            postulacion.Otorgar(
                UsuarioSistema.Id,
                UuidV7.Nuevo(_fechaFijaUtc),
                $"otorgar-pg-{postulacion.Id:N}",
                _fechaFijaUtc.AddHours(-1));
        }

        var resultado = ResultadoConsolidadoRanking.Crear(
            new ResultadoCalculoConsolidacion(
                convocatoriaId,
                postulacion.Id,
                excepcionEvaluadorUnico: false,
                justificacionEvaluadorUnico: null,
                autorizadorExcepcionId: null,
                cantidadEvaluacionesValidas: 2,
                puntajeConsolidado: confirmadoDentroDeCupo ? 95.00m : 88.00m,
                diferenciaEntreEvaluadores: 3.00m,
                umbralDiscrepanciaAplicado: 20.00m,
                alertaDiscrepancia: false),
            _fechaFijaUtc.AddDays(-1),
            UsuarioSistema.Id);

        if (confirmadoDentroDeCupo)
        {
            resultado.ConfirmarRanking(
                posicionRanking: posicionRanking,
                montoEstimadoBeca: 1650.00m,
                ClasificacionRanking.DentroDeCupo,
                _fechaFijaUtc.AddHours(-2),
                UsuarioSistema.Id);
        }

        await using var contexto = _fixture.CrearContexto();
        contexto.Postulantes.Add(postulante);
        contexto.BorradoresPostulacion.Add(borrador);
        contexto.Postulaciones.Add(postulacion);
        contexto.ResultadosConsolidadosRanking.Add(resultado);
        await contexto.GuardarCambiosAsync();

        return (postulante, postulacion);
    }
}
