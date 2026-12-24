using System.Security.Cryptography;
using Ascenso.Postulaciones.Application.Borradores.Comandos.CargarDocumentoBorrador;
using Ascenso.Postulaciones.Application.Borradores.Comandos.EliminarDocumentoBorrador;
using Ascenso.Postulaciones.Application.Borradores.Consultas.ObtenerMiBorrador;
using Ascenso.Postulaciones.Application.Borradores.Consultas.ObtenerPrevisualizacionDocumento;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Domain.Borradores.Agregados;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.Interfaces.Contratos;
using Ascenso.Postulaciones.Domain.Postulantes.Agregados;
using Ascenso.Postulaciones.Domain.Postulantes.ObjetosValor;
using FluentAssertions;
using NSubstitute;

namespace Ascenso.Postulaciones.Application.Tests.Borradores;

public sealed class GestionDocumentosBorradorTests
{
    private static readonly DateTimeOffset _apertura = new(2026, 12, 1, 0, 0, 0, TimeSpan.FromHours(-4));
    private static readonly DateTimeOffset _cierre = new(2026, 12, 20, 23, 59, 59, TimeSpan.FromHours(-4));
    private static readonly DateTimeOffset _ahoraVigente = new(2026, 12, 10, 12, 0, 0, TimeSpan.FromHours(-4));
    private static readonly byte[] _pdfValido = [0x25, 0x50, 0x44, 0x46, 0x2D, 0x31, 0x2E, 0x37, 0x0A];

    [Fact]
    public async Task CargarDocumentoHandler_ArchivoPdfValidoEnBorradorVigente_SubeYRegistraMetadato()
    {
        var usuarioId = Guid.NewGuid();
        var postulante = CrearPostulante(usuarioId);
        var convocatoria = CrearConvocatoria(out var reqObligatorio1, out _);
        var borrador = CrearBorrador(postulante.Id, convocatoria, usuarioId);

        var borradorRepo = new FakeBorradorPostulacionRepository(borrador);
        var almacenamiento = new FakeAlmacenamientoArchivosBorrador();
        var unitOfWork = new FakeUnitOfWork();

        var handler = CrearHandlerCarga(
            usuarioId,
            postulante,
            convocatoria,
            borradorRepo,
            almacenamiento,
            unitOfWork,
            _ahoraVigente);

        using var stream = new MemoryStream(_pdfValido);
        var resultado = await handler.HandleAsync(new CargarDocumentoBorradorCommand(
            borrador.Id,
            reqObligatorio1.Id,
            "notas.pdf",
            "application/pdf",
            stream));

        resultado.DocumentoRequeridoId.Should().Be(reqObligatorio1.Id);
        resultado.NombreArchivoOriginal.Should().Be("notas.pdf");
        resultado.TipoMime.Should().Be("application/pdf");
        resultado.TamanioBytes.Should().Be(9);
        almacenamiento.RutasActivas.Should().ContainSingle();
        unitOfWork.Guardados.Should().Be(1);
    }

    [Fact]
    public async Task CargarDocumentoHandler_AlReemplazarDocumentoExistente_SustituyeSinDuplicarYEliminaAnterior()
    {
        var usuarioId = Guid.NewGuid();
        var postulante = CrearPostulante(usuarioId);
        var convocatoria = CrearConvocatoria(out var reqObligatorio1, out _);
        var borrador = CrearBorrador(postulante.Id, convocatoria, usuarioId);

        var almacenamiento = new FakeAlmacenamientoArchivosBorrador();
        var borradorRepo = new FakeBorradorPostulacionRepository(borrador);
        var unitOfWork = new FakeUnitOfWork();

        var handler = CrearHandlerCarga(
            usuarioId,
            postulante,
            convocatoria,
            borradorRepo,
            almacenamiento,
            unitOfWork,
            _ahoraVigente);

        using var primero = new MemoryStream(_pdfValido);
        await handler.HandleAsync(new CargarDocumentoBorradorCommand(
            borrador.Id,
            reqObligatorio1.Id,
            "v1.pdf",
            "application/pdf",
            primero));

        var rutaPrimera = almacenamiento.RutasActivas.Single();

        using var segundo = new MemoryStream(_pdfValido);
        var reemplazado = await handler.HandleAsync(new CargarDocumentoBorradorCommand(
            borrador.Id,
            reqObligatorio1.Id,
            "v2.pdf",
            "application/pdf",
            segundo));

        reemplazado.NombreArchivoOriginal.Should().Be("v2.pdf");
        borrador.Documentos.Should().ContainSingle();
        almacenamiento.RutasActivas.Should().ContainSingle();
        almacenamiento.RutasActivas.Should().NotContain(rutaPrimera);
        almacenamiento.RutasEliminadas.Should().Contain(rutaPrimera);
    }

    [Fact]
    public async Task CargarDocumentoHandler_EnBordeExacto235959UtcMenos4_PermiteCarga()
    {
        var usuarioId = Guid.NewGuid();
        var postulante = CrearPostulante(usuarioId);
        var convocatoria = CrearConvocatoria(out var reqObligatorio1, out _);
        var borrador = CrearBorrador(postulante.Id, convocatoria, usuarioId);

        var handler = CrearHandlerCarga(
            usuarioId,
            postulante,
            convocatoria,
            new FakeBorradorPostulacionRepository(borrador),
            new FakeAlmacenamientoArchivosBorrador(),
            new FakeUnitOfWork(),
            _cierre);

        using var stream = new MemoryStream(_pdfValido);
        var resultado = await handler.HandleAsync(new CargarDocumentoBorradorCommand(
            borrador.Id,
            reqObligatorio1.Id,
            "en_borde.pdf",
            "application/pdf",
            stream));

        resultado.NombreArchivoOriginal.Should().Be("en_borde.pdf");
    }

    [Fact]
    public async Task CargarDocumentoHandler_UnSegundoDespuesDeCierre_LanzaConvocatoriaCerradaSinSubirArchivo()
    {
        var usuarioId = Guid.NewGuid();
        var postulante = CrearPostulante(usuarioId);
        var convocatoria = CrearConvocatoria(out var reqObligatorio1, out _);
        var borrador = CrearBorrador(postulante.Id, convocatoria, usuarioId);
        var almacenamiento = new FakeAlmacenamientoArchivosBorrador();

        var handler = CrearHandlerCarga(
            usuarioId,
            postulante,
            convocatoria,
            new FakeBorradorPostulacionRepository(borrador),
            almacenamiento,
            new FakeUnitOfWork(),
            _cierre.AddSeconds(1));

        using var stream = new MemoryStream(_pdfValido);
        var accion = () => handler.HandleAsync(new CargarDocumentoBorradorCommand(
            borrador.Id,
            reqObligatorio1.Id,
            "tarde.pdf",
            "application/pdf",
            stream));

        await accion.Should()
            .ThrowAsync<ConvocatoriaCerradaException>()
            .Where(ex => ex.Codigo == "CONVOCATORIA_CERRADA" && ex.EstadoHttp == 422);
        almacenamiento.RutasActivas.Should().BeEmpty();
    }

    [Fact]
    public async Task CargarDocumentoHandler_EnBorradorEnviado_LanzaBorradorNoEditableException()
    {
        var usuarioId = Guid.NewGuid();
        var postulante = CrearPostulante(usuarioId);
        var convocatoria = CrearConvocatoria(out var reqObligatorio1, out _);
        var borrador = CrearBorrador(postulante.Id, convocatoria, usuarioId);
        borrador.MarcarComoEnviado(usuarioId, _ahoraVigente);
        var almacenamiento = new FakeAlmacenamientoArchivosBorrador();

        var handler = CrearHandlerCarga(
            usuarioId,
            postulante,
            convocatoria,
            new FakeBorradorPostulacionRepository(borrador),
            almacenamiento,
            new FakeUnitOfWork(),
            _ahoraVigente);

        using var stream = new MemoryStream(_pdfValido);
        var accion = () => handler.HandleAsync(new CargarDocumentoBorradorCommand(
            borrador.Id,
            reqObligatorio1.Id,
            "notas.pdf",
            "application/pdf",
            stream));

        await accion.Should()
            .ThrowAsync<BorradorNoEditableException>()
            .Where(ex => ex.Codigo == BorradorNoEditableException.CodigoError && ex.EstadoHttp == 409);
        almacenamiento.RutasActivas.Should().BeEmpty();
    }

    [Fact]
    public async Task CargarDocumentoHandler_DeBorradorAjeno_LanzaBorradorNoEncontradoException()
    {
        var usuarioId = Guid.NewGuid();
        var postulante = CrearPostulante(usuarioId);
        var convocatoria = CrearConvocatoria(out var reqObligatorio1, out _);
        var borradorAjeno = CrearBorrador(Guid.NewGuid(), convocatoria, Guid.NewGuid());

        var handler = CrearHandlerCarga(
            usuarioId,
            postulante,
            convocatoria,
            new FakeBorradorPostulacionRepository(borradorAjeno),
            new FakeAlmacenamientoArchivosBorrador(),
            new FakeUnitOfWork(),
            _ahoraVigente);

        using var stream = new MemoryStream(_pdfValido);
        var accion = () => handler.HandleAsync(new CargarDocumentoBorradorCommand(
            borradorAjeno.Id,
            reqObligatorio1.Id,
            "notas.pdf",
            "application/pdf",
            stream));

        await accion.Should()
            .ThrowAsync<BorradorNoEncontradoException>()
            .Where(ex => ex.Codigo == "BORRADOR_NO_ENCONTRADO" && ex.EstadoHttp == 404);
    }

    [Fact]
    public async Task CargarDocumentoHandler_CuandoFallaBaseDeDatos_LimpiaArchivoSubido()
    {
        var usuarioId = Guid.NewGuid();
        var postulante = CrearPostulante(usuarioId);
        var convocatoria = CrearConvocatoria(out var reqObligatorio1, out _);
        var borrador = CrearBorrador(postulante.Id, convocatoria, usuarioId);
        var almacenamiento = new FakeAlmacenamientoArchivosBorrador();

        var handler = CrearHandlerCarga(
            usuarioId,
            postulante,
            convocatoria,
            new FakeBorradorPostulacionRepository(borrador),
            almacenamiento,
            new FakeUnitOfWork(lanzarEnGuardar: true),
            _ahoraVigente);

        using var stream = new MemoryStream(_pdfValido);
        var accion = () => handler.HandleAsync(new CargarDocumentoBorradorCommand(
            borrador.Id,
            reqObligatorio1.Id,
            "notas.pdf",
            "application/pdf",
            stream));

        await accion.Should().ThrowAsync<InvalidOperationException>();
        almacenamiento.RutasActivas.Should().BeEmpty();
        almacenamiento.RutasEliminadas.Should().ContainSingle();
    }

    [Fact]
    public async Task EliminarDocumentoHandler_EnBorradorVigente_RemueveMetadatoYEliminaArchivo()
    {
        var usuarioId = Guid.NewGuid();
        var postulante = CrearPostulante(usuarioId);
        var convocatoria = CrearConvocatoria(out var reqObligatorio1, out _);
        var borrador = CrearBorrador(postulante.Id, convocatoria, usuarioId);
        var almacenamiento = new FakeAlmacenamientoArchivosBorrador();

        borrador.RegistrarOReemplazarDocumento(
            reqObligatorio1.Id,
            "notas.pdf",
            "application/pdf",
            9,
            "borradores/1/notas.pdf",
            new string('a', 64),
            usuarioId,
            _ahoraVigente);
        almacenamiento.Sembrar("borradores/1/notas.pdf");

        var usuarioActual = StubUsuario(usuarioId);
        var postulanteRepo = StubPostulanteRepo(usuarioId, postulante);
        var convClient = StubConvocatoriaClient(convocatoria);
        var unitOfWork = new FakeUnitOfWork();

        var handler = new EliminarDocumentoBorradorCommandHandler(
            usuarioActual,
            postulanteRepo,
            new FakeBorradorPostulacionRepository(borrador),
            convClient,
            almacenamiento,
            unitOfWork,
            new EliminarDocumentoBorradorCommandValidator(),
            new RelojFijo(_ahoraVigente));

        await handler.HandleAsync(new EliminarDocumentoBorradorCommand(borrador.Id, reqObligatorio1.Id));

        borrador.Documentos.Should().BeEmpty();
        almacenamiento.RutasActivas.Should().BeEmpty();
        almacenamiento.RutasEliminadas.Should().Contain("borradores/1/notas.pdf");
        unitOfWork.Guardados.Should().Be(1);
    }

    [Fact]
    public async Task ObtenerPrevisualizacionHandler_DocumentoPropio_RetornaUrlFirmadaTemporal()
    {
        var usuarioId = Guid.NewGuid();
        var postulante = CrearPostulante(usuarioId);
        var convocatoria = CrearConvocatoria(out var reqObligatorio1, out _);
        var borrador = CrearBorrador(postulante.Id, convocatoria, usuarioId);
        borrador.RegistrarOReemplazarDocumento(
            reqObligatorio1.Id,
            "notas.pdf",
            "application/pdf",
            9,
            "borradores/1/notas.pdf",
            new string('a', 64),
            usuarioId,
            _ahoraVigente);

        var almacenamiento = new FakeAlmacenamientoArchivosBorrador();
        almacenamiento.Sembrar("borradores/1/notas.pdf");

        var handler = new ObtenerPrevisualizacionDocumentoQueryHandler(
            StubUsuario(usuarioId),
            StubPostulanteRepo(usuarioId, postulante),
            new FakeBorradorPostulacionRepository(borrador),
            almacenamiento,
            new ObtenerPrevisualizacionDocumentoQueryValidator());

        var resultado = await handler.HandleAsync(
            new ObtenerPrevisualizacionDocumentoQuery(borrador.Id, reqObligatorio1.Id));

        resultado.Url.Should().Be("https://storage.local/signed/borradores/1/notas.pdf");
        resultado.ExpiraEn.Should().Be(new DateTimeOffset(2026, 12, 10, 12, 15, 0, TimeSpan.FromHours(-4)));
    }

    [Fact]
    public async Task ObtenerMiBorradorHandler_ConUnObligatorioYOpcionalCargados_CalculaIndicadorDeCompletitud()
    {
        var usuarioId = Guid.NewGuid();
        var postulante = CrearPostulante(usuarioId);
        var convocatoria = CrearConvocatoriaConDosObligatoriosYOpcional(
            out var obl1,
            out _,
            out var opcional);
        var borrador = CrearBorrador(postulante.Id, convocatoria, usuarioId);
        borrador.RegistrarOReemplazarDocumento(
            obl1.Id, "obl1.pdf", "application/pdf", 10, "r1.pdf", new string('a', 64), usuarioId, _ahoraVigente);
        borrador.RegistrarOReemplazarDocumento(
            opcional.Id, "opc.pdf", "application/pdf", 10, "r2.pdf", new string('b', 64), usuarioId, _ahoraVigente);

        var handler = new ObtenerMiBorradorQueryHandler(
            StubUsuario(usuarioId),
            StubPostulanteRepo(usuarioId, postulante),
            new FakeBorradorPostulacionRepository(borrador),
            StubConvocatoriaClient(convocatoria),
            new ObtenerMiBorradorQueryValidator());

        var dto = await handler.HandleAsync(new ObtenerMiBorradorQuery(borrador.Id));

        dto.DocumentosCargados.Should().HaveCount(2);
        dto.ObligatoriosCargados.Should().Be(1);
        dto.TotalObligatorios.Should().Be(2);
    }

    private static CargarDocumentoBorradorCommandHandler CrearHandlerCarga(
        Guid usuarioId,
        Postulante postulante,
        ConvocatoriaInformacion convocatoria,
        IBorradorPostulacionRepository borradorRepo,
        IAlmacenamientoArchivosBorrador almacenamiento,
        IUnitOfWork unitOfWork,
        DateTimeOffset ahora)
        => new(
            StubUsuario(usuarioId),
            StubPostulanteRepo(usuarioId, postulante),
            borradorRepo,
            StubConvocatoriaClient(convocatoria),
            almacenamiento,
            unitOfWork,
            new CargarDocumentoBorradorCommandValidator(),
            new RelojFijo(ahora));

    private static IUsuarioActual StubUsuario(Guid usuarioId)
    {
        var usuario = Substitute.For<IUsuarioActual>();
        usuario.EstaAutenticado.Returns(true);
        usuario.UsuarioId.Returns(usuarioId);
        return usuario;
    }

    private static IPostulanteRepository StubPostulanteRepo(Guid usuarioId, Postulante postulante)
    {
        var repo = Substitute.For<IPostulanteRepository>();
        repo.ObtenerPorUsuarioIdAsync(usuarioId, Arg.Any<CancellationToken>()).Returns(postulante);
        return repo;
    }

    private static IConvocatoriasClient StubConvocatoriaClient(ConvocatoriaInformacion convocatoria)
    {
        var client = Substitute.For<IConvocatoriasClient>();
        client.ObtenerPorIdAsync(convocatoria.Id, Arg.Any<CancellationToken>()).Returns(convocatoria);
        return client;
    }

    private static Postulante CrearPostulante(Guid usuarioId)
        => Postulante.Crear(
            null,
            usuarioId,
            "12345678",
            "Ana",
            "Pérez",
            new DatosContacto("ana@example.com", "+59170000000"),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            CondicionAcademicaIngreso.Admitido,
            true,
            _ahoraVigente.AddDays(-5));

    private static BorradorPostulacion CrearBorrador(
        Guid postulanteId,
        ConvocatoriaInformacion convocatoria,
        Guid usuarioId)
        => BorradorPostulacion.Crear(
            postulanteId,
            convocatoria.Id,
            convocatoria.ProgramaBecaId,
            convocatoria.PeriodoAcademicoId,
            usuarioId,
            _ahoraVigente.AddDays(-1));

    private static ConvocatoriaInformacion CrearConvocatoria(
        out DocumentoRequeridoConvocatoria reqObligatorio,
        out DocumentoRequeridoConvocatoria reqOpcional)
    {
        reqObligatorio = new DocumentoRequeridoConvocatoria(
            Guid.NewGuid(), "NOTAS", "Certificado de Notas", "PDF legible", true, ["application/pdf"], 5);
        reqOpcional = new DocumentoRequeridoConvocatoria(
            Guid.NewGuid(), "CARTA", "Carta de Recomendación", null, false, ["application/pdf"], 5);

        return new ConvocatoriaInformacion(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "CONV-HU32",
            "Convocatoria HU 3.2",
            Guid.NewGuid(),
            EstadoConvocatoria.Publicada,
            _apertura,
            _cierre,
            _cierre.AddDays(1),
            _cierre.AddDays(2),
            _cierre.AddDays(8),
            true,
            10,
            new CriteriosElegibilidadConvocatoria(15m, 18, 30, 1000m, [], []),
            [reqObligatorio, reqOpcional],
            _apertura.AddDays(-1),
            _apertura.AddDays(-2),
            _apertura.AddDays(-1));
    }

    private static ConvocatoriaInformacion CrearConvocatoriaConDosObligatoriosYOpcional(
        out DocumentoRequeridoConvocatoria obl1,
        out DocumentoRequeridoConvocatoria obl2,
        out DocumentoRequeridoConvocatoria opcional)
    {
        obl1 = new DocumentoRequeridoConvocatoria(
            Guid.NewGuid(), "NOTAS", "Notas", null, true, ["application/pdf"], 5);
        obl2 = new DocumentoRequeridoConvocatoria(
            Guid.NewGuid(), "IDENTIDAD", "Cédula", null, true, ["application/pdf"], 5);
        opcional = new DocumentoRequeridoConvocatoria(
            Guid.NewGuid(), "CARTA", "Carta", null, false, ["application/pdf"], 5);

        return new ConvocatoriaInformacion(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "CONV-HU32-COMP",
            "Convocatoria Completitud",
            Guid.NewGuid(),
            EstadoConvocatoria.Publicada,
            _apertura,
            _cierre,
            _cierre.AddDays(1),
            _cierre.AddDays(2),
            _cierre.AddDays(8),
            true,
            10,
            new CriteriosElegibilidadConvocatoria(15m, 18, 30, 1000m, [], []),
            [obl1, obl2, opcional],
            _apertura.AddDays(-1),
            _apertura.AddDays(-2),
            _apertura.AddDays(-1));
    }

    private sealed class RelojFijo(DateTimeOffset ahora) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => ahora;
    }

    private sealed class FakeUnitOfWork(bool lanzarEnGuardar = false) : IUnitOfWork
    {
        public int Guardados { get; private set; }

        public Task<int> GuardarCambiosAsync(CancellationToken cancellationToken = default)
        {
            if (lanzarEnGuardar)
            {
                throw new InvalidOperationException("Fallo simulado de BD.");
            }

            Guardados++;
            return Task.FromResult(1);
        }
    }

    private sealed class FakeBorradorPostulacionRepository : IBorradorPostulacionRepository
    {
        private readonly Dictionary<Guid, BorradorPostulacion> _datos = [];

        public FakeBorradorPostulacionRepository(params BorradorPostulacion[] iniciales)
        {
            foreach (var b in iniciales)
            {
                _datos[b.Id] = b;
            }
        }

        public Task<BorradorPostulacion?> ObtenerPorIdAsync(Guid borradorId, CancellationToken cancellationToken = default)
            => Task.FromResult(_datos.GetValueOrDefault(borradorId));

        public Task<BorradorPostulacion?> ObtenerParaActualizarPorIdAsync(Guid borradorId, CancellationToken cancellationToken = default)
            => Task.FromResult(_datos.GetValueOrDefault(borradorId));

        public Task<BorradorPostulacion?> ObtenerPorPostulanteYConvocatoriaAsync(
            Guid postulanteId,
            Guid convocatoriaId,
            CancellationToken cancellationToken = default)
            => Task.FromResult(_datos.Values.SingleOrDefault(
                b => b.PostulanteId == postulanteId && b.ConvocatoriaId == convocatoriaId));

        public Task<IReadOnlyList<BorradorPostulacion>> ListarPorPostulanteAsync(
            Guid postulanteId,
            CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<BorradorPostulacion>>(
                _datos.Values.Where(b => b.PostulanteId == postulanteId).ToArray());

        public Task AgregarAsync(BorradorPostulacion borrador, CancellationToken cancellationToken = default)
        {
            _datos[borrador.Id] = borrador;
            return Task.CompletedTask;
        }
    }

    private sealed class FakeAlmacenamientoArchivosBorrador : IAlmacenamientoArchivosBorrador
    {
        public HashSet<string> RutasActivas { get; } = [];
        public List<string> RutasEliminadas { get; } = [];

        public void Sembrar(string ruta) => RutasActivas.Add(ruta);

        public Task<ResultadoArchivoAlmacenado> SubirAsync(
            Stream contenido,
            string tipoMime,
            string rutaLogica,
            CancellationToken cancellationToken = default)
        {
            using var ms = new MemoryStream();
            contenido.CopyTo(ms);
            var bytes = ms.ToArray();
            var hash = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
            RutasActivas.Add(rutaLogica);
            return Task.FromResult(new ResultadoArchivoAlmacenado(rutaLogica, hash, bytes.LongLength));
        }

        public Task<UrlPrevisualizacionDocumento> GenerarUrlFirmadaLecturaAsync(
            string rutaAlmacenamiento,
            TimeSpan vigencia,
            CancellationToken cancellationToken = default)
            => Task.FromResult(new UrlPrevisualizacionDocumento(
                $"https://storage.local/signed/{rutaAlmacenamiento}",
                _ahoraVigente.Add(vigencia)));

        public Task<ResultadoLecturaArchivo?> AbrirLecturaAsync(
            string rutaAlmacenamiento,
            CancellationToken cancellationToken = default)
            => Task.FromResult<ResultadoLecturaArchivo?>(null);

        public Task EliminarAsync(string rutaAlmacenamiento, CancellationToken cancellationToken = default)
        {
            RutasActivas.Remove(rutaAlmacenamiento);
            RutasEliminadas.Add(rutaAlmacenamiento);
            return Task.CompletedTask;
        }
    }
}
