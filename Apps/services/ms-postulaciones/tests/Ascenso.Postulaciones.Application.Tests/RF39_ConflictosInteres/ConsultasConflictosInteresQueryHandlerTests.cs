using Ascenso.Postulaciones.Application.ConflictosInteres.Consultas.ListarConflictosInteres;
using Ascenso.Postulaciones.Application.ConflictosInteres.Consultas.ObtenerConflictosInteresPostulacion;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Application.Tests.ObjectMothers;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.ConflictosInteres.Agregados;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.Interfaces.Contratos;
using FluentAssertions;
using FluentValidation;
using NSubstitute;

namespace Ascenso.Postulaciones.Application.Tests.RF39_ConflictosInteres;

// RF-39 (HU 39.1 y HU 39.2): Handlers de lectura de conflictos por postulación y listado paginado de alertas.
public sealed class ConsultasConflictosInteresQueryHandlerTests
{
    private static readonly DateTimeOffset _fechaBase = new(2026, 11, 25, 10, 0, 0, TimeSpan.Zero);

    private static ObtenerConflictosInteresPostulacionQueryHandler CrearSutPorPostulacion(
        IUsuarioActual? usuario = null,
        IPermisosUsuarioActual? permisos = null,
        IConflictoInteresRepository? conflictoRepo = null)
        => new(
            usuario ?? ResultadoConsolidadoMother.UsuarioAutenticado(),
            permisos ?? CrearPermisos(),
            conflictoRepo ?? Substitute.For<IConflictoInteresRepository>(),
            new ObtenerConflictosInteresPostulacionQueryValidator());

    private static ListarConflictosInteresQueryHandler CrearSutListado(
        IUsuarioActual? usuario = null,
        IConflictoInteresRepository? conflictoRepo = null)
        => new(
            usuario ?? ResultadoConsolidadoMother.UsuarioAutenticado(),
            conflictoRepo ?? Substitute.For<IConflictoInteresRepository>(),
            new ListarConflictosInteresQueryValidator());

    private static IPermisosUsuarioActual CrearPermisos(params string[] permisosAsignados)
    {
        var permisos = Substitute.For<IPermisosUsuarioActual>();
        permisos.TienePermiso(Arg.Any<string>()).Returns(call => permisosAsignados.Contains(call.Arg<string>()));
        return permisos;
    }

    // HU 39.1 (RF-39 / HU 37.1): Un usuario con evaluaciones:calificar sin conflictos_interes:gestionar solo visualiza su propio conflicto declarado.
    [Fact]
    public async Task ObtenerPorPostulacion_SinPermisoGestionarConflictos_RetornaSoloElConflictoPropio()
    {
        // Arrange (Stub de repositorio y permisos de evaluador)
        var postulacionId = UuidV7.Nuevo();
        var evaluadorA = UuidV7.Nuevo();
        var evaluadorB = UuidV7.Nuevo();
        var conflictoA = ConflictoInteresMother.DeEvaluador(postulacionId: postulacionId, usuarioDeclaranteId: evaluadorA);
        var conflictoB = ConflictoInteresMother.DeEvaluador(postulacionId: postulacionId, usuarioDeclaranteId: evaluadorB);
        var repo = Substitute.For<IConflictoInteresRepository>();
        repo.ListarPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns([conflictoA, conflictoB]);
        var sut = CrearSutPorPostulacion(
            usuario: ResultadoConsolidadoMother.UsuarioAutenticado(evaluadorA),
            permisos: CrearPermisos("evaluaciones:calificar"),
            conflictoRepo: repo);

        // Act
        var resultado = await sut.HandleAsync(
            new ObtenerConflictosInteresPostulacionQuery(postulacionId),
            CancellationToken.None);

        // Assert
        resultado.Select(c => c.Id).Should().Equal(conflictoA.Id);
    }

    // HU 39.1 y HU 39.2 (RF-39 / HU 37.1): Usuario con conflictos_interes:gestionar visualiza todos los conflictos ordenados por fechaDeclaracion ASC.
    [Fact]
    public async Task ObtenerPorPostulacion_ConPermisoGestionarConflictos_RetornaTodosOrdenadosPorFechaAsc()
    {
        // Arrange (Stub de repositorio y permiso PBAC conflictos_interes:gestionar)
        var postulacionId = UuidV7.Nuevo();
        var conflictoReciente = ConflictoInteresMother.DeEvaluador(
            postulacionId: postulacionId,
            fechaDeclaracion: _fechaBase.AddHours(2));
        var conflictoAntiguo = ConflictoInteresMother.DeCoordinador(
            postulacionId: postulacionId,
            fechaDeclaracion: _fechaBase);
        var repo = Substitute.For<IConflictoInteresRepository>();
        repo.ListarPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns([conflictoReciente, conflictoAntiguo]);
        var sut = CrearSutPorPostulacion(
            permisos: CrearPermisos(ObtenerConflictosInteresPostulacionQueryHandler.PermisoConflictosInteresGestionar),
            conflictoRepo: repo);

        // Act
        var resultado = await sut.HandleAsync(
            new ObtenerConflictosInteresPostulacionQuery(postulacionId),
            CancellationToken.None);

        // Assert
        resultado.Select(c => c.Id).Should().Equal(conflictoAntiguo.Id, conflictoReciente.Id);
    }

    // HU 39.2 (RF-39 / HU 37.1): Poseer comites:gestionar sin conflictos_interes:gestionar limita la visibilidad únicamente a las declaraciones propias.
    [Fact]
    public async Task ObtenerPorPostulacion_SoloConComitesGestionarSinConflictosGestionar_RetornaUnicamentePropio()
    {
        // Arrange (Stub de repositorio y usuario sin conflictos_interes:gestionar)
        var postulacionId = UuidV7.Nuevo();
        var usuarioPropio = UuidV7.Nuevo();
        var conflictoPropio = ConflictoInteresMother.DeCoordinador(
            postulacionId: postulacionId,
            usuarioDeclaranteId: usuarioPropio,
            fechaDeclaracion: _fechaBase);
        var conflictoAjeno = ConflictoInteresMother.DeEvaluador(
            postulacionId: postulacionId,
            fechaDeclaracion: _fechaBase.AddMinutes(30));
        var repo = Substitute.For<IConflictoInteresRepository>();
        repo.ListarPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns([conflictoPropio, conflictoAjeno]);
        var sut = CrearSutPorPostulacion(
            usuario: ResultadoConsolidadoMother.UsuarioAutenticado(usuarioPropio),
            permisos: CrearPermisos("comites:gestionar"),
            conflictoRepo: repo);

        // Act
        var resultado = await sut.HandleAsync(
            new ObtenerConflictosInteresPostulacionQuery(postulacionId),
            CancellationToken.None);

        // Assert
        resultado.Select(c => c.Id).Should().Equal(conflictoPropio.Id);
    }

    // HU 39.1 (RF-39): Consulta por postulación con Guid.Empty lanza ValidationException sin consultar el repositorio.
    [Fact]
    public async Task ObtenerPorPostulacion_ConPostulacionVacia_LanzaValidationException()
    {
        // Arrange (Dummy de repositorio que no debe invocarse)
        var repo = Substitute.For<IConflictoInteresRepository>();
        var sut = CrearSutPorPostulacion(conflictoRepo: repo);

        // Act
        var accion = () => sut.HandleAsync(
            new ObtenerConflictosInteresPostulacionQuery(Guid.Empty),
            CancellationToken.None);

        // Assert
        var ex = (await accion.Should().ThrowAsync<ValidationException>()).Which;
        ex.Errors.Should().Contain(e => e.ErrorCode == "VALIDACION_FALLIDA");
        repo.ReceivedCalls().Should().BeEmpty();
    }

    // HU 39.1 y HU 39.2 (RF-39): El listado paginado devuelve la página solicitada ordenada por fechaDeclaracion ASC.
    [Fact]
    public async Task ListarConflictos_ConFiltrosValidos_RetornaPaginaOrdenadaPorFechaAsc()
    {
        // Arrange (Stub de repositorio devolviendo conflictos desordenados)
        var convocatoriaId = UuidV7.Nuevo();
        var pendienteReciente = ConflictoInteresMother.ReemplazoPendiente(
            convocatoriaId: convocatoriaId,
            fechaDeclaracion: _fechaBase.AddHours(1));
        var pendienteAntiguo = ConflictoInteresMother.ReemplazoPendiente(
            convocatoriaId: convocatoriaId,
            fechaDeclaracion: _fechaBase);
        var repo = Substitute.For<IConflictoInteresRepository>();
        repo.ListarPaginadoAsync(
                convocatoriaId,
                EstadoSeguimientoConflictoInteres.ReemplazoPendiente,
                1,
                20,
                Arg.Any<CancellationToken>())
            .Returns(new PaginaResultado<ConflictoInteres>([pendienteReciente, pendienteAntiguo], 2));
        var sut = CrearSutListado(conflictoRepo: repo);

        // Act
        var pagina = await sut.HandleAsync(
            new ListarConflictosInteresQuery(
                convocatoriaId,
                EstadoSeguimientoConflictoInteres.ReemplazoPendiente,
                Pagina: 1,
                Tamano: 20),
            CancellationToken.None);

        // Assert
        pagina.Total.Should().Be(2);
        pagina.Pagina.Should().Be(1);
        pagina.Tamano.Should().Be(20);
        pagina.Items.Select(c => c.Id).Should().Equal(pendienteAntiguo.Id, pendienteReciente.Id);
    }

    // HU 39.1 (RF-39): Listado con paginación fuera de rango lanza ValidationException con código VALIDACION_FALLIDA.
    [Theory]
    [InlineData(0, 20)]
    [InlineData(-1, 20)]
    [InlineData(1, 0)]
    [InlineData(1, 101)]
    public async Task ListarConflictos_ConPaginacionInvalida_LanzaValidationException(int pagina, int tamano)
    {
        // Arrange (Dummy de repositorio que no debe invocarse)
        var repo = Substitute.For<IConflictoInteresRepository>();
        var sut = CrearSutListado(conflictoRepo: repo);

        // Act
        var accion = () => sut.HandleAsync(
            new ListarConflictosInteresQuery(null, null, pagina, tamano),
            CancellationToken.None);

        // Assert
        var ex = (await accion.Should().ThrowAsync<ValidationException>()).Which;
        ex.Errors.Should().Contain(e => e.ErrorCode == "VALIDACION_FALLIDA");
        repo.ReceivedCalls().Should().BeEmpty();
    }
}
