using Ascenso.Postulaciones.Domain.Borradores.Agregados;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Interfaces.Contratos;
using Ascenso.Postulaciones.Domain.Postulaciones.Agregados;
using Ascenso.Postulaciones.Domain.Postulaciones.Servicios;
using Ascenso.Postulaciones.Domain.Postulantes.Agregados;
using Ascenso.Postulaciones.Domain.Postulantes.ObjetosValor;
using Ascenso.Postulaciones.Infrastructure.Persistence.Repositorios;
using FluentAssertions;

namespace Ascenso.Postulaciones.IntegrationTests.Persistencia;

[Collection(ColeccionPostgreSql.Nombre)]
public sealed class VerificacionElegibilidadPostgreSqlTests
{
    private static readonly DateTimeOffset _ahoraUtc = new(2026, 12, 7, 18, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly _fechaNacimientoValida = new(2005, 5, 10);
    private readonly PostgreSqlFixture _fixture;

    public VerificacionElegibilidadPostgreSqlTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task GuardarCambiosAsync_ConDictamenNoElegible_PersisteVerificacionY7DetallesAtomicamente()
    {
        var usuarioId = Guid.CreateVersion7();
        var universidadId = Guid.CreateVersion7();
        var carreraId = Guid.CreateVersion7();
        var periodoId = Guid.CreateVersion7();
        var convocatoriaId = Guid.CreateVersion7();
        var programaId = Guid.CreateVersion7();
        var reqId = Guid.CreateVersion7();

        var postulante = CrearPostulanteCompleto(
            usuarioId,
            universidadId,
            carreraId,
            periodoId,
            promedioActual: 13.50m,
            _fechaNacimientoValida);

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

        await using (var ctxInicial = _fixture.CrearContexto())
        {
            await new PostulanteRepository(ctxInicial).AgregarAsync(postulante);
            await new BorradorPostulacionRepository(ctxInicial).AgregarAsync(borrador);
            await ctxInicial.GuardarCambiosAsync();
        }

        Guid postulacionId;
        await using (var ctxEnvio = _fixture.CrearContexto())
        {
            var borradorDb = (await new BorradorPostulacionRepository(ctxEnvio).ObtenerParaActualizarPorIdAsync(borrador.Id))!;
            var convocatoria = CrearConvocatoria(convocatoriaId, programaId, periodoId, reqId, requiereRevisionDocumentalPrevia: true);
            var universidad = new UniversidadAliadaCatalogo(
                universidadId,
                "Universidad Mayor",
                EstadoUniversidadAliada.Activa,
                TieneConvenioVigente: true,
                [new CarreraCatalogo(carreraId, "Ingeniería", Activa: true)]);
            var politica = new ProgramaBecaPolitica(programaId, ModalidadCobertura.Parcial, false);

            var postulacion = Postulacion.CrearDesdeBorrador(borradorDb, convocatoria.DocumentosRequeridos, usuarioId, _ahoraUtc);
            var verificacion = MotorElegibilidadBasica.Evaluar(
                postulacion.Id,
                postulante,
                convocatoria,
                universidad,
                politica,
                [],
                UsuarioSistema.Id,
                _ahoraUtc);

            postulacion.AplicarVerificacionElegibilidad(verificacion, convocatoria.RequiereRevisionDocumentalPrevia, UsuarioSistema.Id, _ahoraUtc);
            borradorDb.MarcarComoEnviado(usuarioId, _ahoraUtc);

            await new PostulacionRepository(ctxEnvio).AgregarAsync(postulacion);
            await ctxEnvio.GuardarCambiosAsync();
            postulacionId = postulacion.Id;
        }

        await using var ctxLectura = _fixture.CrearContexto();
        var persistida = await new PostulacionRepository(ctxLectura).ObtenerPorIdAsync(postulacionId);

        persistida.Should().NotBeNull();
        persistida!.Estado.Should().Be(EstadoPostulacion.NoElegible);
        persistida.EstadoElegibilidadAutomatica.Should().Be(EstadoElegibilidadAutomatica.Rechazada);
        persistida.CausaNoElegibilidad.Should().Be(CausaNoElegibilidad.ReglaElegibilidad);
        persistida.UltimaVerificacionElegibilidad.Should().NotBeNull();
        persistida.UltimaVerificacionElegibilidad!.Resultado.Should().Be(ResultadoElegibilidad.NoElegible);
        persistida.UltimaVerificacionElegibilidad.EsElegible.Should().BeFalse();
        persistida.UltimaVerificacionElegibilidad.MotivoNoElegibilidad.Should().NotBeNullOrWhiteSpace();
        persistida.UltimaVerificacionElegibilidad.ReglasEvaluadas.Should().HaveCount(7);
        persistida.UltimaVerificacionElegibilidad.ReglasEvaluadas
            .Single(r => r.Codigo == CodigoReglaElegibilidad.PromedioMinimo)
            .Cumple.Should().BeFalse();
    }

    [Theory]
    [InlineData(true, EstadoPostulacion.EnVerificacion)]
    [InlineData(false, EstadoPostulacion.EnEvaluacion)]
    public async Task GuardarCambiosAsync_ConDictamenElegible_PersisteEstadoEsperadoSegunRevisionDocumental(
        bool requiereRevisionDocumentalPrevia,
        EstadoPostulacion estadoEsperado)
    {
        var usuarioId = Guid.CreateVersion7();
        var universidadId = Guid.CreateVersion7();
        var carreraId = Guid.CreateVersion7();
        var periodoId = Guid.CreateVersion7();
        var convocatoriaId = Guid.CreateVersion7();
        var programaId = Guid.CreateVersion7();
        var reqId = Guid.CreateVersion7();

        var postulante = CrearPostulanteCompleto(
            usuarioId,
            universidadId,
            carreraId,
            periodoId,
            promedioActual: 17.50m,
            _fechaNacimientoValida);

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
            new string('b', 64),
            usuarioId,
            _ahoraUtc.AddHours(-1));

        await using (var ctxInicial = _fixture.CrearContexto())
        {
            await new PostulanteRepository(ctxInicial).AgregarAsync(postulante);
            await new BorradorPostulacionRepository(ctxInicial).AgregarAsync(borrador);
            await ctxInicial.GuardarCambiosAsync();
        }

        Guid postulacionId;
        await using (var ctxEnvio = _fixture.CrearContexto())
        {
            var borradorDb = (await new BorradorPostulacionRepository(ctxEnvio).ObtenerParaActualizarPorIdAsync(borrador.Id))!;
            var convocatoria = CrearConvocatoria(convocatoriaId, programaId, periodoId, reqId, requiereRevisionDocumentalPrevia);
            var universidad = new UniversidadAliadaCatalogo(
                universidadId,
                "Universidad Mayor",
                EstadoUniversidadAliada.Activa,
                TieneConvenioVigente: true,
                [new CarreraCatalogo(carreraId, "Ingeniería", Activa: true)]);
            var politica = new ProgramaBecaPolitica(programaId, ModalidadCobertura.Parcial, false);

            var postulacion = Postulacion.CrearDesdeBorrador(borradorDb, convocatoria.DocumentosRequeridos, usuarioId, _ahoraUtc);
            var verificacion = MotorElegibilidadBasica.Evaluar(
                postulacion.Id,
                postulante,
                convocatoria,
                universidad,
                politica,
                [],
                UsuarioSistema.Id,
                _ahoraUtc);

            postulacion.AplicarVerificacionElegibilidad(verificacion, requiereRevisionDocumentalPrevia, UsuarioSistema.Id, _ahoraUtc);
            borradorDb.MarcarComoEnviado(usuarioId, _ahoraUtc);

            await new PostulacionRepository(ctxEnvio).AgregarAsync(postulacion);
            await ctxEnvio.GuardarCambiosAsync();
            postulacionId = postulacion.Id;
        }

        await using var ctxLectura = _fixture.CrearContexto();
        var persistida = await new PostulacionRepository(ctxLectura).ObtenerPorIdAsync(postulacionId);

        persistida.Should().NotBeNull();
        persistida!.Estado.Should().Be(estadoEsperado);
        persistida.EstadoElegibilidadAutomatica.Should().Be(EstadoElegibilidadAutomatica.Aprobada);
        persistida.CausaNoElegibilidad.Should().BeNull();
        persistida.UltimaVerificacionElegibilidad.Should().NotBeNull();
        persistida.UltimaVerificacionElegibilidad!.EsElegible.Should().BeTrue();
        persistida.UltimaVerificacionElegibilidad.ReglasEvaluadas.Should().HaveCount(7);
        persistida.UltimaVerificacionElegibilidad.ReglasEvaluadas.Should().OnlyContain(r => r.Cumple);
    }

    [Fact]
    public async Task GuardarCambiosAsync_PostulanteConFechaNacimiento_PersisteYRecuperaDateOnlyExacto()
    {
        var usuarioId = Guid.CreateVersion7();
        var postulante = CrearPostulanteCompleto(
            usuarioId,
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            promedioActual: 17.50m,
            new DateOnly(2004, 11, 23));

        await using (var ctxEscritura = _fixture.CrearContexto())
        {
            await new PostulanteRepository(ctxEscritura).AgregarAsync(postulante);
            await ctxEscritura.GuardarCambiosAsync();
        }

        await using var ctxLectura = _fixture.CrearContexto();
        var persistido = await new PostulanteRepository(ctxLectura).ObtenerPorUsuarioIdAsync(usuarioId);

        persistido.Should().NotBeNull();
        persistido!.FechaNacimiento.Should().Be(new DateOnly(2004, 11, 23));
    }

    private static Postulante CrearPostulanteCompleto(
        Guid usuarioId,
        Guid universidadId,
        Guid carreraId,
        Guid periodoId,
        decimal promedioActual,
        DateOnly fechaNacimiento)
    {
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
            fechaNacimiento);

        postulante.RegistrarPerfilSocioeconomico(
            EstadoCivil.Soltero,
            promedioActual,
            false,
            Ocupacion.Estudiante,
            0m,
            [],
            usuarioId,
            _ahoraUtc.AddDays(-4));

        return postulante;
    }

    private static ConvocatoriaInformacion CrearConvocatoria(
        Guid convocatoriaId,
        Guid programaId,
        Guid periodoId,
        Guid reqId,
        bool requiereRevisionDocumentalPrevia)
    {
        var apertura = _ahoraUtc.AddDays(-5);
        var cierre = _ahoraUtc.AddDays(3);
        return new ConvocatoriaInformacion(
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
            requiereRevisionDocumentalPrevia,
            15,
            new CriteriosElegibilidadConvocatoria(15m, 18, 30, 1000m, [], []),
            [new DocumentoRequeridoConvocatoria(reqId, "CEDULA", "Cédula", null, true, ["application/pdf"], 5)],
            apertura.AddDays(-1),
            apertura.AddDays(-2),
            apertura.AddDays(-1));
    }
}
