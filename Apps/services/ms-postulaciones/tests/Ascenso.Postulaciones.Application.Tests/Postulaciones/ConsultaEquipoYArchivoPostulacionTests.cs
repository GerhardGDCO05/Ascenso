using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Application.Postulaciones.Consultas.ListarPostulacionesEquipo;
using Ascenso.Postulaciones.Application.Postulaciones.Consultas.ObtenerArchivoDocumentoPostulacion;
using Ascenso.Postulaciones.Application.Postulaciones.Consultas.ObtenerMiPostulacion;
using Ascenso.Postulaciones.Application.Postulaciones.DTOs;
using Ascenso.Postulaciones.Domain.Borradores.Agregados;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.Interfaces.Contratos;
using Ascenso.Postulaciones.Domain.Postulaciones.Agregados;
using Ascenso.Postulaciones.Domain.Postulantes.Agregados;
using Ascenso.Postulaciones.Domain.Postulantes.ObjetosValor;
using FluentAssertions;
using FluentValidation;
using NSubstitute;

namespace Ascenso.Postulaciones.Application.Tests.Postulaciones;

public sealed class ConsultaEquipoYArchivoPostulacionTests
{
    private static readonly DateTimeOffset _ahoraUtc = new(2026, 12, 23, 18, 0, 0, TimeSpan.Zero);

    private readonly IUsuarioActual _usuarioActual = Substitute.For<IUsuarioActual>();
    private readonly IPostulanteRepository _postulanteRepository = Substitute.For<IPostulanteRepository>();
    private readonly IPostulacionRepository _postulacionRepository = Substitute.For<IPostulacionRepository>();
    private readonly IAlmacenamientoArchivosBorrador _almacenamiento = Substitute.For<IAlmacenamientoArchivosBorrador>();
    private readonly TimeProvider _reloj = new RelojFijo(_ahoraUtc);

    [Fact]
    public async Task ListarEquipo_ConFiltroEstadoYProgramas_RetornaPaginacionYContadoresExactos()
    {
        var actorId = Guid.NewGuid();
        var programaId = Guid.NewGuid();
        var postulante = CrearPostulante(Guid.NewGuid());
        var doc1 = Guid.NewGuid();
        var doc2 = Guid.NewGuid();
        var doc3 = Guid.NewGuid();
        var postulacion = CrearPostulacionConTresDocumentos(postulante.Id, programaId, actorId, doc1, doc2, doc3);
        postulacion.AprobarDocumento(doc1, actorId, [doc1, doc2, doc3], _ahoraUtc.AddMinutes(-30));
        postulacion.RechazarDocumento(doc2, "Archivo ilegible", _ahoraUtc.AddDays(3), actorId, _ahoraUtc.AddMinutes(-20));

        _usuarioActual.EstaAutenticado.Returns(true);
        _usuarioActual.UsuarioId.Returns(actorId);
        FiltroListadoPostulacionesEquipo? filtroCapturado = null;
        _postulacionRepository
            .ListarPaginadoEquipoAsync(Arg.Do<FiltroListadoPostulacionesEquipo>(f => filtroCapturado = f), Arg.Any<CancellationToken>())
            .Returns(new ResultadoListadoPostulacionesEquipo(
                [new ItemPostulacionEquipo(postulacion, postulante.Nombres, postulante.Apellidos, postulante.NumeroDocumentoIdentidad, postulante.DatosContacto.CorreoElectronico)],
                TotalElementos: 21));

        var handler = new ListarPostulacionesEquipoQueryHandler(
            _usuarioActual,
            _postulacionRepository,
            _reloj,
            new ListarPostulacionesEquipoQueryValidator());

        var respuesta = await handler.HandleAsync(
            new ListarPostulacionesEquipoQuery(
                ConvocatoriaId: null,
                Estado: "EN_VERIFICACION",
                Busqueda: "María",
                Pagina: 1,
                TamanioPagina: 10,
                EsAccesoGlobal: false,
                ProgramasAutorizados: [programaId]));

        filtroCapturado.Should().NotBeNull();
        filtroCapturado!.Estado.Should().Be(EstadoPostulacion.EnVerificacion);
        filtroCapturado.ProgramasAutorizados.Should().BeEquivalentTo([programaId]);

        respuesta.TotalElementos.Should().Be(21);
        respuesta.TotalPaginas.Should().Be(3);
        respuesta.Elementos.Should().ContainSingle();
        var item = respuesta.Elementos[0];
        item.NombrePostulante.Should().Be("María López");
        item.DocumentoIdentidad.Should().Be("28451920");
        item.TotalDocumentos.Should().Be(3);
        item.DocumentosAprobados.Should().Be(1);
        item.DocumentosRechazados.Should().Be(1);
        item.DocumentosPendientes.Should().Be(1);
        item.RequiereSubsanacion.Should().BeTrue();
    }

    [Fact]
    public async Task ListarEquipo_ConAccesoGlobal_IgnoraProgramasAutorizados()
    {
        var actorId = Guid.NewGuid();
        _usuarioActual.EstaAutenticado.Returns(true);
        _usuarioActual.UsuarioId.Returns(actorId);
        FiltroListadoPostulacionesEquipo? filtroCapturado = null;
        _postulacionRepository
            .ListarPaginadoEquipoAsync(Arg.Do<FiltroListadoPostulacionesEquipo>(f => filtroCapturado = f), Arg.Any<CancellationToken>())
            .Returns(new ResultadoListadoPostulacionesEquipo([], 0));

        var handler = new ListarPostulacionesEquipoQueryHandler(
            _usuarioActual,
            _postulacionRepository,
            _reloj,
            new ListarPostulacionesEquipoQueryValidator());

        var respuesta = await handler.HandleAsync(
            new ListarPostulacionesEquipoQuery(
                EsAccesoGlobal: true,
                ProgramasAutorizados: [Guid.NewGuid()]));

        filtroCapturado.Should().NotBeNull();
        filtroCapturado!.ProgramasAutorizados.Should().BeNull();
        respuesta.TotalPaginas.Should().Be(0);
    }

    [Fact]
    public async Task ListarEquipo_ConEstadoInvalido_LanzaValidationException()
    {
        var handler = new ListarPostulacionesEquipoQueryHandler(
            _usuarioActual,
            _postulacionRepository,
            _reloj,
            new ListarPostulacionesEquipoQueryValidator());

        var accion = () => handler.HandleAsync(new ListarPostulacionesEquipoQuery(Estado: "ESTADO_FALSO"));

        await accion.Should().ThrowAsync<ValidationException>();
    }

    [Fact]
    public async Task ObtenerDetalleAdmin_DentroYFueraDePrograma_RetornaResumenORechazaCon404()
    {
        var actorId = Guid.NewGuid();
        var programaAutorizado = Guid.NewGuid();
        var postulante = CrearPostulante(Guid.NewGuid());
        var postulacion = CrearPostulacionConTresDocumentos(
            postulante.Id,
            programaAutorizado,
            actorId,
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid());

        _usuarioActual.EstaAutenticado.Returns(true);
        _usuarioActual.UsuarioId.Returns(actorId);
        _postulacionRepository.ObtenerPorIdAsync(postulacion.Id, Arg.Any<CancellationToken>()).Returns(postulacion);
        _postulanteRepository.ObtenerPorIdAsync(postulante.Id, Arg.Any<CancellationToken>()).Returns(postulante);

        var handler = new ObtenerMiPostulacionQueryHandler(
            _usuarioActual,
            _postulanteRepository,
            _postulacionRepository,
            _reloj,
            new ObtenerMiPostulacionQueryValidator());

        var dto = await handler.HandleAsync(
            new ObtenerMiPostulacionQuery(
                postulacion.Id,
                PermitirAccesoAdministrativo: true,
                EsAccesoGlobal: false,
                ProgramasAutorizados: [programaAutorizado]));

        dto.Postulante.Should().NotBeNull();
        dto.Postulante!.DocumentoIdentidad.Should().Be("28451920");
        dto.Postulante.Nombres.Should().Be("María");

        var accionFuera = () => handler.HandleAsync(
            new ObtenerMiPostulacionQuery(
                postulacion.Id,
                PermitirAccesoAdministrativo: true,
                EsAccesoGlobal: false,
                ProgramasAutorizados: [Guid.NewGuid()]));

        await accionFuera.Should().ThrowAsync<PostulacionNoEncontradaException>();

        var accionSinProgramas = () => handler.HandleAsync(
            new ObtenerMiPostulacionQuery(
                postulacion.Id,
                PermitirAccesoAdministrativo: true,
                EsAccesoGlobal: false,
                ProgramasAutorizados: null));

        await accionSinProgramas.Should().ThrowAsync<PostulacionNoEncontradaException>();
    }

    [Fact]
    public async Task ListarEquipo_NoGlobalSinProgramasAutorizados_RetornaVacioSinConsultarRepositorio()
    {
        var actorId = Guid.NewGuid();
        _usuarioActual.EstaAutenticado.Returns(true);
        _usuarioActual.UsuarioId.Returns(actorId);

        var handler = new ListarPostulacionesEquipoQueryHandler(
            _usuarioActual,
            _postulacionRepository,
            _reloj,
            new ListarPostulacionesEquipoQueryValidator());

        var respuesta = await handler.HandleAsync(
            new ListarPostulacionesEquipoQuery(
                EsAccesoGlobal: false,
                ProgramasAutorizados: null));

        respuesta.Elementos.Should().BeEmpty();
        respuesta.TotalElementos.Should().Be(0);
        await _postulacionRepository.DidNotReceiveWithAnyArgs()
            .ListarPaginadoEquipoAsync(default!, default);
    }

    [Fact]
    public async Task ObtenerDetalleAdmin_CoordinadorDualQueEsTitularEnOtroPrograma_PermiteAccederASuPostulacion()
    {
        var usuarioDualId = Guid.NewGuid();
        var postulantePropio = CrearPostulante(usuarioDualId);
        var postulacion = CrearPostulacionConTresDocumentos(
            postulantePropio.Id,
            programaId: Guid.NewGuid(),
            usuarioDualId,
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid());

        _usuarioActual.EstaAutenticado.Returns(true);
        _usuarioActual.UsuarioId.Returns(usuarioDualId);
        _postulacionRepository.ObtenerPorIdAsync(postulacion.Id, Arg.Any<CancellationToken>()).Returns(postulacion);
        _postulanteRepository.ObtenerPorUsuarioIdAsync(usuarioDualId, Arg.Any<CancellationToken>()).Returns(postulantePropio);

        var handler = new ObtenerMiPostulacionQueryHandler(
            _usuarioActual,
            _postulanteRepository,
            _postulacionRepository,
            _reloj,
            new ObtenerMiPostulacionQueryValidator());

        var dto = await handler.HandleAsync(
            new ObtenerMiPostulacionQuery(
                postulacion.Id,
                PermitirAccesoAdministrativo: true,
                EsAccesoGlobal: false,
                ProgramasAutorizados: [Guid.NewGuid()]));

        dto.Id.Should().Be(postulacion.Id);
        dto.Postulante.Should().NotBeNull();
    }

    [Fact]
    public async Task ObtenerArchivo_ConVersionHistorica_UsaRutaYMetadatosDeEsaVersion()
    {
        var actorId = Guid.NewGuid();
        var programaId = Guid.NewGuid();
        var docReqId = Guid.NewGuid();
        var postulante = CrearPostulante(Guid.NewGuid());
        var postulacion = CrearPostulacionConTresDocumentos(
            postulante.Id,
            programaId,
            actorId,
            docReqId,
            Guid.NewGuid(),
            Guid.NewGuid());

        postulacion.RechazarDocumento(docReqId, "Cortado", _ahoraUtc.AddDays(2), actorId, _ahoraUtc.AddMinutes(-15));
        postulacion.SubsanarDocumento(
            docReqId,
            "notas-v2.pdf",
            "application/pdf",
            4096,
            "postulaciones/notas-v2.pdf",
            new string('b', 64),
            postulante.UsuarioId,
            _ahoraUtc.AddMinutes(-5));

        _usuarioActual.EstaAutenticado.Returns(true);
        _usuarioActual.UsuarioId.Returns(actorId);
        _postulacionRepository.ObtenerPorIdAsync(postulacion.Id, Arg.Any<CancellationToken>()).Returns(postulacion);
        _almacenamiento.AbrirLecturaAsync($"borradores/{docReqId:N}.pdf", Arg.Any<CancellationToken>())
            .Returns(new ResultadoLecturaArchivo(new MemoryStream("%PDF-v1"u8.ToArray()), 7));

        var handler = new ObtenerArchivoDocumentoPostulacionQueryHandler(
            _usuarioActual,
            _postulanteRepository,
            _postulacionRepository,
            _almacenamiento,
            new ObtenerArchivoDocumentoPostulacionQueryValidator());

        var archivoV1 = await handler.HandleAsync(
            new ObtenerArchivoDocumentoPostulacionQuery(
                postulacion.Id,
                docReqId,
                Version: 1,
                PermitirAccesoAdministrativo: true,
                EsAccesoGlobal: true));

        archivoV1.NombreArchivo.Should().Be("doc-1.pdf");
        archivoV1.TipoMime.Should().Be("application/pdf");
        archivoV1.TamanioBytes.Should().Be(7);
        archivoV1.Contenido.Dispose();
    }

    [Fact]
    public void AEquipoResumenDto_ConProrrogaActiva_NoCuentaComoPlazoVencidoYPideSubsanacion()
    {
        var actorId = Guid.NewGuid();
        var programaId = Guid.NewGuid();
        var docReqId = Guid.NewGuid();
        var postulante = CrearPostulante(Guid.NewGuid());
        var postulacion = CrearPostulacionConTresDocumentos(
            postulante.Id,
            programaId,
            actorId,
            docReqId,
            Guid.NewGuid(),
            Guid.NewGuid());

        postulacion.RechazarDocumento(
            docReqId,
            "Sello ilegible.",
            _ahoraUtc.AddMinutes(-5),
            actorId,
            _ahoraUtc.AddHours(-2));
        postulacion.VencerSubsanacion(_ahoraUtc.AddMinutes(-1), actorId);
        postulacion.ReabrirSubsanacionDocumental(
            "Prórroga excepcional otorgada por coordinación.",
            _ahoraUtc.AddDays(5),
            actorId,
            _ahoraUtc);

        var resumen = new ItemPostulacionEquipo(
                postulacion,
                postulante.Nombres,
                postulante.Apellidos,
                postulante.NumeroDocumentoIdentidad,
                postulante.DatosContacto.CorreoElectronico)
            .AEquipoResumenDto(_ahoraUtc.AddMinutes(1));

        resumen.DocumentosPlazoVencido.Should().Be(0);
        resumen.RequiereSubsanacion.Should().BeTrue();
    }

    private static Postulante CrearPostulante(Guid usuarioId)
    {
        var postulante = Postulante.Crear(
            personaId: null,
            usuarioId,
            "28451920",
            "María",
            "López",
            new DatosContacto("maria@correo.edu.ve", "+584121234567"),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            CondicionAcademicaIngreso.Matriculado,
            aceptaTratamientoDatos: true,
            _ahoraUtc.AddDays(-5),
            new DateOnly(2005, 4, 15));

        postulante.RegistrarPerfilSocioeconomico(
            EstadoCivil.Soltero,
            17.4m,
            false,
            Ocupacion.Estudiante,
            0m,
            [],
            usuarioId,
            _ahoraUtc.AddDays(-4));

        return postulante;
    }

    private static Postulacion CrearPostulacionConTresDocumentos(
        Guid postulanteId,
        Guid programaId,
        Guid usuarioId,
        Guid doc1,
        Guid doc2,
        Guid doc3)
    {
        var convocatoriaId = Guid.NewGuid();
        var periodoId = Guid.NewGuid();
        var borrador = BorradorPostulacion.Crear(
            postulanteId,
            convocatoriaId,
            programaId,
            periodoId,
            usuarioId,
            _ahoraUtc.AddHours(-3));

        var indice = 1;
        foreach (var docId in new[] { doc1, doc2, doc3 })
        {
            borrador.RegistrarOReemplazarDocumento(
                docId,
                $"doc-{indice}.pdf",
                "application/pdf",
                2048,
                $"borradores/{docId:N}.pdf",
                new string('a', 64),
                usuarioId,
                _ahoraUtc.AddHours(-2));
            indice++;
        }

        IReadOnlyCollection<DocumentoRequeridoConvocatoria> requisitos =
        [
            new DocumentoRequeridoConvocatoria(doc1, "DOC1", "Documento 1", null, true, ["application/pdf"], 5),
            new DocumentoRequeridoConvocatoria(doc2, "DOC2", "Documento 2", null, true, ["application/pdf"], 5),
            new DocumentoRequeridoConvocatoria(doc3, "DOC3", "Documento 3", null, true, ["application/pdf"], 5)
        ];

        var postulacion = Postulacion.CrearDesdeBorrador(
            borrador,
            requisitos,
            usuarioId,
            _ahoraUtc.AddHours(-1));

        postulacion.HabilitarVerificacionDocumental(
            EstadoElegibilidadAutomatica.Aprobada,
            usuarioId,
            _ahoraUtc.AddMinutes(-50));

        return postulacion;
    }

    private sealed class RelojFijo(DateTimeOffset ahoraUtc) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => ahoraUtc;
    }
}
