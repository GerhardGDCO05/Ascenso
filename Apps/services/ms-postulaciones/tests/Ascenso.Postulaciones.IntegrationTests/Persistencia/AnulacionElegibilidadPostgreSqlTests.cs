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
public sealed class AnulacionElegibilidadPostgreSqlTests
{
    private static readonly DateTimeOffset _ahoraUtc = new(2026, 12, 15, 17, 20, 0, TimeSpan.Zero);
    private readonly PostgreSqlFixture _fixture;

    public AnulacionElegibilidadPostgreSqlTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task GuardarCambiosAsync_AlAnularElegibilidad_PersisteVerificacionAnuladaEstadoEnVerificacionEHistorial()
    {
        var coordinadorId = Guid.CreateVersion7();
        var postulacionId = await PrepararPostulacionNoElegibleAsync();
        var fechaAnulacion = _ahoraUtc.AddHours(2);
        const string justificacion = "Excepción aprobada tras verificación manual en comité coordinador.";

        await using (var ctxAnulacion = _fixture.CrearContexto())
        {
            var repo = new PostulacionRepository(ctxAnulacion);
            var postulacion = (await repo.ObtenerParaActualizarPorIdAsync(postulacionId))!;

            postulacion.AnularElegibilidad(
                justificacion,
                requiereRevisionDocumentalPrevia: true,
                coordinadorId,
                fechaAnulacion);

            await ctxAnulacion.GuardarCambiosAsync();
        }

        await using var ctxLectura = _fixture.CrearContexto();
        var persistida = await new PostulacionRepository(ctxLectura).ObtenerPorIdAsync(postulacionId);

        persistida.Should().NotBeNull();
        persistida!.Estado.Should().Be(EstadoPostulacion.EnVerificacion);
        persistida.EstadoElegibilidadAutomatica.Should().Be(EstadoElegibilidadAutomatica.AnuladaPorExcepcion);
        persistida.CausaNoElegibilidad.Should().BeNull();
        persistida.UltimaVerificacionElegibilidad.Should().NotBeNull();
        persistida.UltimaVerificacionElegibilidad!.AnuladaPorCoordinador.Should().BeTrue();
        persistida.UltimaVerificacionElegibilidad.CoordinadorAnuladorId.Should().Be(coordinadorId);
        persistida.UltimaVerificacionElegibilidad.JustificacionAnulacion.Should().Be(justificacion);
        persistida.UltimaVerificacionElegibilidad.FechaAnulacion.Should().Be(fechaAnulacion);
        persistida.HistorialEstados.Should().ContainSingle(h =>
            h.EstadoAnterior == EstadoPostulacion.NoElegible
            && h.EstadoNuevo == EstadoPostulacion.EnVerificacion
            && h.Motivo == justificacion
            && h.UsuarioAutorId == coordinadorId
            && h.FechaCambio == fechaAnulacion);
    }

    [Fact]
    public async Task GuardarCambiosAsync_DosAnulacionesSimultaneasSobreMismaPostulacion_SegundaLanzaConflictoConcurrencia()
    {
        var coordinador1Id = Guid.CreateVersion7();
        var coordinador2Id = Guid.CreateVersion7();
        var postulacionId = await PrepararPostulacionNoElegibleAsync();

        await using var ctx1 = _fixture.CrearContexto();
        await using var ctx2 = _fixture.CrearContexto();

        var postulacion1 = (await new PostulacionRepository(ctx1).ObtenerParaActualizarPorIdAsync(postulacionId))!;
        var postulacion2 = (await new PostulacionRepository(ctx2).ObtenerParaActualizarPorIdAsync(postulacionId))!;

        postulacion1.AnularElegibilidad(
            "Primera anulación válida registrada por el coordinador titular.",
            requiereRevisionDocumentalPrevia: true,
            coordinador1Id,
            _ahoraUtc.AddHours(1));
        await ctx1.GuardarCambiosAsync();

        postulacion2.AnularElegibilidad(
            "Segunda anulación concurrente que debe ser rechazada por versión.",
            requiereRevisionDocumentalPrevia: true,
            coordinador2Id,
            _ahoraUtc.AddHours(1).AddSeconds(2));

        var accionConcurrente = () => ctx2.GuardarCambiosAsync();

        await accionConcurrente.Should().ThrowAsync<ExcepcionConflictoConcurrencia>();
    }

    private async Task<Guid> PrepararPostulacionNoElegibleAsync()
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
            13.00m,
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

        return postulacion.Id;
    }
}
