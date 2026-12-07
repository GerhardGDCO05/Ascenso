using Ascenso.Postulaciones.Domain.Borradores.Agregados;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces.Contratos;
using Ascenso.Postulaciones.Domain.Postulaciones.Agregados;
using Ascenso.Postulaciones.Domain.Postulantes.Agregados;
using Ascenso.Postulaciones.Domain.Postulantes.ObjetosValor;
using Ascenso.Postulaciones.Infrastructure.Persistence.Repositorios;
using FluentAssertions;

namespace Ascenso.Postulaciones.IntegrationTests.Persistencia;

[Collection(ColeccionPostgreSql.Nombre)]
public sealed class PostulacionPostgreSqlTests
{
    private static readonly DateTimeOffset _ahora = new(2026, 12, 7, 18, 0, 0, TimeSpan.Zero);
    private readonly PostgreSqlFixture _fixture;

    public PostulacionPostgreSqlTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task GuardarCambiosAsync_AlEnviarBorradorYCrearPostulacion_PersisteAtomicamenteEstadoRecibidaYDocumentosCongelados()
    {
        var usuarioId = Guid.CreateVersion7();
        var postulante = CrearPostulante(usuarioId);
        var convocatoriaId = Guid.CreateVersion7();
        var programaId = Guid.CreateVersion7();
        var periodoId = Guid.CreateVersion7();
        var reqId = Guid.CreateVersion7();

        var borrador = BorradorPostulacion.Crear(postulante.Id, convocatoriaId, programaId, periodoId, usuarioId, _ahora.AddHours(-2));
        borrador.RegistrarOReemplazarDocumento(
            reqId,
            "cedula.pdf",
            "application/pdf",
            2048,
            "gs://ascenso/borradores/cedula.pdf",
            new string('a', 64),
            usuarioId,
            _ahora.AddHours(-1));

        await using (var contextoInicial = _fixture.CrearContexto())
        {
            await new PostulanteRepository(contextoInicial).AgregarAsync(postulante);
            await new BorradorPostulacionRepository(contextoInicial).AgregarAsync(borrador);
            await contextoInicial.GuardarCambiosAsync();
        }

        Guid postulacionId;
        string codigoEsperado;

        await using (var contextoEnvio = _fixture.CrearContexto())
        {
            var borradorRepo = new BorradorPostulacionRepository(contextoEnvio);
            var postulacionRepo = new PostulacionRepository(contextoEnvio);

            var borradorDb = (await borradorRepo.ObtenerParaActualizarPorIdAsync(borrador.Id))!;
            var postulacion = Postulacion.CrearDesdeBorrador(
                borradorDb,
                [new DocumentoRequeridoConvocatoria(reqId, "CEDULA", "Cédula", null, true, ["application/pdf"], 5)],
                usuarioId,
                _ahora);

            borradorDb.MarcarComoEnviado(usuarioId, _ahora);
            await postulacionRepo.AgregarAsync(postulacion);
            await contextoEnvio.GuardarCambiosAsync();

            postulacionId = postulacion.Id;
            codigoEsperado = postulacion.CodigoPostulacion;
        }

        await using var contextoLectura = _fixture.CrearContexto();
        var borradorPersistido = await new BorradorPostulacionRepository(contextoLectura).ObtenerPorIdAsync(borrador.Id);
        var postulacionPersistida = await new PostulacionRepository(contextoLectura).ObtenerPorIdAsync(postulacionId);

        borradorPersistido!.Estado.Should().Be(EstadoBorrador.Enviado);
        postulacionPersistida.Should().NotBeNull();
        postulacionPersistida!.CodigoPostulacion.Should().Be(codigoEsperado);
        postulacionPersistida.Estado.Should().Be(EstadoPostulacion.Recibida);
        postulacionPersistida.FechaEnvio.Should().Be(_ahora);
        postulacionPersistida.Documentos.Should().ContainSingle(d =>
            d.DocumentoRequeridoId == reqId
            && d.Congelado
            && d.Estado == EstadoDocumentoPostulacion.Congelado
            && d.NombreArchivoOriginal == "cedula.pdf");
    }

    [Fact]
    public async Task GuardarCambiosAsync_ConPostulacionDuplicadaParaMismoPostulanteYConvocatoria_LanzaPostulacionDuplicadaException()
    {
        var usuarioId = Guid.CreateVersion7();
        var postulante = CrearPostulante(usuarioId);
        var convocatoriaId = Guid.CreateVersion7();
        var programaId = Guid.CreateVersion7();
        var periodoId = Guid.CreateVersion7();
        var reqId = Guid.CreateVersion7();
        var requisitos = new[]
        {
            new DocumentoRequeridoConvocatoria(reqId, "CEDULA", "Cédula", null, true, ["application/pdf"], 5)
        };

        var borrador = BorradorPostulacion.Crear(postulante.Id, convocatoriaId, programaId, periodoId, usuarioId, _ahora.AddHours(-2));
        borrador.RegistrarOReemplazarDocumento(
            reqId,
            "cedula.pdf",
            "application/pdf",
            1024,
            "gs://ascenso/borradores/c1.pdf",
            new string('a', 64),
            usuarioId,
            _ahora.AddHours(-1));

        await using (var ctx = _fixture.CrearContexto())
        {
            await new PostulanteRepository(ctx).AgregarAsync(postulante);
            await new BorradorPostulacionRepository(ctx).AgregarAsync(borrador);
            await new PostulacionRepository(ctx).AgregarAsync(
                Postulacion.CrearDesdeBorrador(borrador, requisitos, usuarioId, _ahora));
            await ctx.GuardarCambiosAsync();
        }

        await using var ctxDup = _fixture.CrearContexto();
        await new PostulacionRepository(ctxDup).AgregarAsync(
            Postulacion.CrearDesdeBorrador(borrador, requisitos, usuarioId, _ahora.AddSeconds(1)));

        var accion = () => ctxDup.GuardarCambiosAsync();

        await accion.Should()
            .ThrowAsync<PostulacionDuplicadaException>()
            .Where(ex => ex.Codigo == "POSTULACION_DUPLICADA" && ex.EstadoHttp == 409);
    }

    [Fact]
    public async Task GuardarCambiosAsync_ConActualizacionConcurrenteSobreMismoBorrador_LanzaExcepcionConflictoConcurrencia()
    {
        var usuarioId = Guid.CreateVersion7();
        var postulante = CrearPostulante(usuarioId);
        var borrador = BorradorPostulacion.Crear(
            postulante.Id,
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            usuarioId,
            _ahora.AddHours(-1));

        await using (var ctxInicial = _fixture.CrearContexto())
        {
            await new PostulanteRepository(ctxInicial).AgregarAsync(postulante);
            await new BorradorPostulacionRepository(ctxInicial).AgregarAsync(borrador);
            await ctxInicial.GuardarCambiosAsync();
        }

        await using var ctx1 = _fixture.CrearContexto();
        await using var ctx2 = _fixture.CrearContexto();

        var borrador1 = (await new BorradorPostulacionRepository(ctx1).ObtenerParaActualizarPorIdAsync(borrador.Id))!;
        var borrador2 = (await new BorradorPostulacionRepository(ctx2).ObtenerParaActualizarPorIdAsync(borrador.Id))!;

        borrador1.MarcarComoEnviado(usuarioId, _ahora);
        await ctx1.GuardarCambiosAsync();

        borrador2.MarcarComoEnviado(usuarioId, _ahora.AddSeconds(1));
        var accion = () => ctx2.GuardarCambiosAsync();

        await accion.Should().ThrowAsync<ExcepcionConflictoConcurrencia>();
    }

    [Fact]
    public async Task ListarPorPostulanteAsync_ConPostulacionesDeVariosPostulantes_RetornaSoloLasDelPostulanteSolicitado()
    {
        var usuario1 = Guid.CreateVersion7();
        var usuario2 = Guid.CreateVersion7();
        var postulante1 = CrearPostulante(usuario1);
        var postulante2 = CrearPostulante(usuario2);
        var reqId = Guid.CreateVersion7();
        var requisitos = new[]
        {
            new DocumentoRequeridoConvocatoria(reqId, "CEDULA", "Cédula", null, true, ["application/pdf"], 5)
        };

        var b1 = BorradorPostulacion.Crear(postulante1.Id, Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), usuario1, _ahora.AddHours(-2));
        b1.RegistrarOReemplazarDocumento(reqId, "a.pdf", "application/pdf", 512, "gs://b/a.pdf", new string('a', 64), usuario1, _ahora.AddHours(-1));

        var b2 = BorradorPostulacion.Crear(postulante2.Id, Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), usuario2, _ahora.AddHours(-2));
        b2.RegistrarOReemplazarDocumento(reqId, "b.pdf", "application/pdf", 512, "gs://b/b.pdf", new string('b', 64), usuario2, _ahora.AddHours(-1));

        var p1 = Postulacion.CrearDesdeBorrador(b1, requisitos, usuario1, _ahora);
        var p2 = Postulacion.CrearDesdeBorrador(b2, requisitos, usuario2, _ahora);

        await using (var ctx = _fixture.CrearContexto())
        {
            var postulanteRepo = new PostulanteRepository(ctx);
            var borradorRepo = new BorradorPostulacionRepository(ctx);
            var postulacionRepo = new PostulacionRepository(ctx);

            await postulanteRepo.AgregarAsync(postulante1);
            await postulanteRepo.AgregarAsync(postulante2);
            await borradorRepo.AgregarAsync(b1);
            await borradorRepo.AgregarAsync(b2);
            await postulacionRepo.AgregarAsync(p1);
            await postulacionRepo.AgregarAsync(p2);
            await ctx.GuardarCambiosAsync();
        }

        await using var ctxLectura = _fixture.CrearContexto();
        var resultado = await new PostulacionRepository(ctxLectura).ListarPorPostulanteAsync(postulante1.Id);

        resultado.Should().ContainSingle(p => p.Id == p1.Id);
        resultado[0].Documentos.Should().ContainSingle(d => d.Congelado);
    }

    private static Postulante CrearPostulante(Guid usuarioId)
        => Postulante.Crear(
            personaId: null,
            usuarioId,
            $"{Random.Shared.Next(10000000, 99999999)}",
            "Ana",
            "Pérez",
            new DatosContacto($"ana-{usuarioId:N}@example.com", "+59170000000"),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            CondicionAcademicaIngreso.Admitido,
            aceptaTratamientoDatos: true,
            _ahora.AddDays(-5));
}
