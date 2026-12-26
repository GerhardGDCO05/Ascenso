using Ascenso.Postulaciones.Domain.Borradores.Agregados;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces.Contratos;
using Ascenso.Postulaciones.Domain.Postulaciones.Agregados;
using Ascenso.Postulaciones.Domain.Postulaciones.Servicios;
using Ascenso.Postulaciones.Domain.Postulantes.Agregados;
using Ascenso.Postulaciones.Domain.Postulantes.ObjetosValor;
using Ascenso.Postulaciones.Infrastructure.Persistence.Repositorios;
using FluentAssertions;

namespace Ascenso.Postulaciones.IntegrationTests.Persistencia;

[Collection(ColeccionPostgreSql.Nombre)]
public sealed class RetiroPostulacionPostgreSqlTests
{
    private static readonly DateTimeOffset _ahoraUtc = new(2026, 12, 15, 18, 30, 0, TimeSpan.Zero);
    private readonly PostgreSqlFixture _fixture;

    public RetiroPostulacionPostgreSqlTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task GuardarCambiosAsync_AlRetirarVoluntariamente_PersisteEstadoRetiradaHistorialYConservaDocumentosYVerificacion()
    {
        // Arrange
        var (postulacionId, usuarioTitularId, _) = await PrepararPostulacionEnVerificacionAsync();
        var fechaRetiro = _ahoraUtc.AddHours(1);

        // Act
        await using (var ctxRetiro = _fixture.CrearContexto())
        {
            var repo = new PostulacionRepository(ctxRetiro);
            var postulacion = (await repo.ObtenerParaActualizarPorIdAsync(postulacionId))!;

            postulacion.RetirarVoluntariamente(usuarioTitularId, fechaRetiro);
            await ctxRetiro.GuardarCambiosAsync();
        }

        // Assert
        await using var ctxLectura = _fixture.CrearContexto();
        var persistida = await new PostulacionRepository(ctxLectura).ObtenerPorIdAsync(postulacionId);

        persistida.Should().NotBeNull();
        persistida!.Estado.Should().Be(EstadoPostulacion.Retirada);
        persistida.Documentos.Should().ContainSingle(d => d.Congelado);
        persistida.UltimaVerificacionElegibilidad.Should().NotBeNull();
        persistida.UltimaVerificacionElegibilidad!.EsElegible.Should().BeTrue();
        persistida.HistorialEstados.Should().ContainSingle(h =>
            h.EstadoAnterior == EstadoPostulacion.EnVerificacion
            && h.EstadoNuevo == EstadoPostulacion.Retirada
            && h.Motivo == "Retiro voluntario confirmado por el postulante."
            && h.UsuarioAutorId == usuarioTitularId
            && h.FechaCambio == fechaRetiro);
    }

    [Fact]
    public async Task GuardarCambiosAsync_AprobarDocumentoSimultaneoYRetiroConcurrente_SegundoLanzaConflictoConcurrenciaYConservaEnEvaluacion()
    {
        // Arrange
        var coordinadorId = Guid.CreateVersion7();
        var (postulacionId, usuarioTitularId, reqId) = await PrepararPostulacionEnVerificacionAsync();

        await using var ctxCoordinador = _fixture.CrearContexto();
        await using var ctxPostulante = _fixture.CrearContexto();

        var postulacionCoordinador = (await new PostulacionRepository(ctxCoordinador)
            .ObtenerParaActualizarPorIdAsync(postulacionId))!;
        var postulacionPostulante = (await new PostulacionRepository(ctxPostulante)
            .ObtenerParaActualizarPorIdAsync(postulacionId))!;

        postulacionCoordinador.AprobarDocumento(reqId, coordinadorId, [reqId], _ahoraUtc.AddMinutes(20));
        await ctxCoordinador.GuardarCambiosAsync();

        // Act
        postulacionPostulante.RetirarVoluntariamente(usuarioTitularId, _ahoraUtc.AddMinutes(21));
        var accionConcurrente = () => ctxPostulante.GuardarCambiosAsync();

        // Assert
        await accionConcurrente.Should().ThrowAsync<ExcepcionConflictoConcurrencia>();

        await using var ctxVerificacion = _fixture.CrearContexto();
        var persistida = await new PostulacionRepository(ctxVerificacion).ObtenerPorIdAsync(postulacionId);
        persistida.Should().NotBeNull();
        persistida!.Estado.Should().Be(EstadoPostulacion.EnEvaluacion);
        persistida.HistorialEstados.Should().ContainSingle(h =>
            h.EstadoAnterior == EstadoPostulacion.EnVerificacion
            && h.EstadoNuevo == EstadoPostulacion.EnEvaluacion
            && h.UsuarioAutorId == coordinadorId);
    }

    private async Task<(Guid PostulacionId, Guid UsuarioTitularId, Guid DocumentoRequeridoId)> PrepararPostulacionEnVerificacionAsync()
    {
        var usuarioId = Guid.CreateVersion7();
        var universidadId = Guid.CreateVersion7();
        var carreraId = Guid.CreateVersion7();
        var periodoId = Guid.CreateVersion7();
        var convocatoriaId = Guid.CreateVersion7();
        var programaId = Guid.CreateVersion7();
        var reqId = Guid.CreateVersion7();
        var numeroDoc = ((uint)usuarioId.GetHashCode() % 900_000_000u + 100_000_000u)
            .ToString(System.Globalization.CultureInfo.InvariantCulture);

        var postulante = Postulante.Crear(
            personaId: null,
            usuarioId,
            numeroDoc,
            "Ana",
            "Pérez",
            new DatosContacto($"{numeroDoc}@example.com", "+59170000000"),
            universidadId,
            carreraId,
            periodoId,
            CondicionAcademicaIngreso.Admitido,
            aceptaTratamientoDatos: true,
            _ahoraUtc.AddDays(-5),
            new DateOnly(2005, 5, 10));

        postulante.RegistrarPerfilSocioeconomico(
            EstadoCivil.Soltero,
            17.50m,
            false,
            Ocupacion.Estudiante,
            0m,
            [],
            usuarioId,
            _ahoraUtc.AddDays(-4));

        var borrador = BorradorPostulacion.Crear(
            postulante.Id,
            convocatoriaId,
            programaId,
            periodoId,
            usuarioId,
            _ahoraUtc.AddHours(-2));
        borrador.RegistrarOReemplazarDocumento(
            reqId,
            "cedula.pdf",
            "application/pdf",
            2048,
            "gs://ascenso/borradores/cedula.pdf",
            new string('a', 64),
            usuarioId,
            _ahoraUtc.AddHours(-1));

        var apertura = _ahoraUtc.AddDays(-5);
        var cierre = _ahoraUtc.AddDays(3);
        var convocatoria = new ConvocatoriaInformacion(
            convocatoriaId,
            programaId,
            "CONV-2026-01",
            "Convocatoria Nacional 2026",
            periodoId,
            EstadoConvocatoria.Publicada,
            apertura,
            cierre,
            cierre.AddDays(1),
            cierre.AddDays(2),
            cierre.AddDays(8),
            true,
            15,
            new CriteriosElegibilidadConvocatoria(15m, 18, 30, 1000m, [], []),
            [new DocumentoRequeridoConvocatoria(reqId, "CEDULA", "Cédula", null, true, ["application/pdf"], 5)],
            apertura.AddDays(-1),
            apertura.AddDays(-2),
            apertura.AddDays(-1));

        var universidad = new UniversidadAliadaCatalogo(
            universidadId,
            "Universidad Mayor",
            EstadoUniversidadAliada.Activa,
            TieneConvenioVigente: true,
            [new CarreraCatalogo(carreraId, "Ingeniería", Activa: true)]);

        var postulacion = Postulacion.CrearDesdeBorrador(borrador, convocatoria.DocumentosRequeridos, usuarioId, _ahoraUtc);
        var verificacion = MotorElegibilidadBasica.Evaluar(
            postulacion.Id,
            postulante,
            convocatoria,
            universidad,
            new ProgramaBecaPolitica(programaId, ModalidadCobertura.Parcial, false),
            [],
            UsuarioSistema.Id,
            _ahoraUtc);

        postulacion.AplicarVerificacionElegibilidad(verificacion, convocatoria.RequiereRevisionDocumentalPrevia, UsuarioSistema.Id, _ahoraUtc);
        borrador.MarcarComoEnviado(usuarioId, _ahoraUtc);

        await using var ctx = _fixture.CrearContexto();
        await new PostulanteRepository(ctx).AgregarAsync(postulante);
        await new BorradorPostulacionRepository(ctx).AgregarAsync(borrador);
        await new PostulacionRepository(ctx).AgregarAsync(postulacion);
        await ctx.GuardarCambiosAsync();

        return (postulacion.Id, usuarioId, reqId);
    }
}
