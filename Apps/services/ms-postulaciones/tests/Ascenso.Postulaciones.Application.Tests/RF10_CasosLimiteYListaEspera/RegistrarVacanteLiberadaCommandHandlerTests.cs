using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Application.ListaEspera.Comandos.RegistrarVacanteLiberada;
using Ascenso.Postulaciones.Application.ListaEspera.DTOs;
using Ascenso.Postulaciones.Application.Tests.Dobles;
using Ascenso.Postulaciones.Application.Tests.ObjectMothers;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.ListaEspera.Agregados;
using FluentAssertions;
using FluentValidation;
using NSubstitute;

namespace Ascenso.Postulaciones.Application.Tests.RF10_CasosLimiteYListaEspera;

// RF-10 (HU 10.2): Caso de uso RegistrarVacanteLiberadaCommandHandler — marcación FIFO como ELEGIBLE_POR_VACANTE.
public sealed class RegistrarVacanteLiberadaCommandHandlerTests
{
    private static readonly DateTimeOffset _ahora = new(2026, 11, 27, 15, 0, 0, TimeSpan.Zero);

    private static RegistrarVacanteLiberadaCommandHandler CrearSut(
        IUsuarioActual? usuario = null,
        IGestorConcurrenciaListaEspera? gestor = null,
        IUnitOfWork? uow = null)
        => new(
            usuario ?? ResultadoConsolidadoMother.UsuarioAutenticado(),
            gestor ?? Substitute.For<IGestorConcurrenciaListaEspera>(),
            uow ?? Substitute.For<IUnitOfWork>(),
            new RegistrarVacanteLiberadaCommandValidator(),
            new FakeTimeProvider(_ahora));

    // HU 10.2 (RF-10): Comando inválido lanza ValidationException sin persistir.
    [Fact]
    public async Task RegistrarVacanteLiberada_ConComandoInvalido_LanzaValidationExceptionYNoPersiste()
    {
        // Arrange (Mock de salida)
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(uow: uow);

        // Act
        var accion = () => sut.HandleAsync(new RegistrarVacanteLiberadaCommand(Guid.Empty), CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<ValidationException>();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 10.2 (RF-10): Marca la menor posición EN_ESPERA como ELEGIBLE_POR_VACANTE sin promover y guarda con el actor autenticado.
    [Fact]
    public async Task RegistrarVacanteLiberada_ConUsuarioAutenticado_MarcaSiguienteElegibleYPersiste()
    {
        // Arrange (Stubs de cola + Mock de salida)
        var convocatoriaId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var e1 = EntradaListaEsperaMother.EnEspera(convocatoriaId, posicionOrden: 1);
        var e2 = EntradaListaEsperaMother.EnEspera(convocatoriaId, posicionOrden: 2);
        var gestor = CrearGestorConEntradas(convocatoriaId, [e2, e1]);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(
            usuario: ResultadoConsolidadoMother.UsuarioAutenticado(coordinadorId),
            gestor: gestor,
            uow: uow);
        using var cts = new CancellationTokenSource();

        // Act
        var dto = await sut.HandleAsync(
            new RegistrarVacanteLiberadaCommand(convocatoriaId, "Oferta rechazada por postulante"),
            cts.Token);

        // Assert
        dto.Id.Should().Be(e1.Id);
        dto.PosicionOrden.Should().Be(1);
        dto.Estado.Should().Be("ELEGIBLE_POR_VACANTE");
        dto.FechaElegibilidad.Should().Be(_ahora);
        dto.FechaPromocion.Should().BeNull();
        dto.PromovidoPorUsuarioId.Should().BeNull();
        e1.UsuarioModificacionId.Should().Be(coordinadorId);
        e2.Estado.Should().Be(EstadoListaEspera.EnEspera);
        await uow.Received(1).GuardarCambiosAsync(cts.Token);
    }

    // HU 10.2 (RF-10): En invocación interna sin usuario humano autenticado, usa UsuarioSistema.Id como actor de auditoría.
    [Fact]
    public async Task RegistrarVacanteLiberada_PorServicioInternoSinUsuario_UsaUsuarioSistemaYPersiste()
    {
        // Arrange (Stub sin usuario + Stub de cola + Mock de salida)
        var convocatoriaId = UuidV7.Nuevo();
        var e1 = EntradaListaEsperaMother.ElegiblePorVacante(convocatoriaId, posicionOrden: 1);
        var e2 = EntradaListaEsperaMother.EnEspera(convocatoriaId, posicionOrden: 2);
        var gestor = CrearGestorConEntradas(convocatoriaId, [e1, e2]);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(
            usuario: ResultadoConsolidadoMother.UsuarioNoAutenticado(),
            gestor: gestor,
            uow: uow);

        // Act
        var dto = await sut.HandleAsync(new RegistrarVacanteLiberadaCommand(convocatoriaId), CancellationToken.None);

        // Assert
        dto.Id.Should().Be(e2.Id);
        dto.PosicionOrden.Should().Be(2);
        dto.Estado.Should().Be("ELEGIBLE_POR_VACANTE");
        e2.UsuarioModificacionId.Should().Be(UsuarioSistema.Id);
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    // HU 10.2 (RF-10): Sin entradas en estado EN_ESPERA lanza 404 LISTA_ESPERA_SIN_CANDIDATOS sin persistir.
    [Fact]
    public async Task RegistrarVacanteLiberada_SinEntradasEnEspera_Lanza404YNoPersiste()
    {
        // Arrange (Stub sin EN_ESPERA + Mock de salida)
        var convocatoriaId = UuidV7.Nuevo();
        var e1 = EntradaListaEsperaMother.ElegiblePorVacante(convocatoriaId, posicionOrden: 1);
        var gestor = CrearGestorConEntradas(convocatoriaId, [e1]);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(gestor: gestor, uow: uow);

        // Act
        var accion = () => sut.HandleAsync(new RegistrarVacanteLiberadaCommand(convocatoriaId), CancellationToken.None);

        // Assert
        var ex = (await accion.Should().ThrowAsync<ListaEsperaSinCandidatosException>()).Which;
        ex.EstadoHttp.Should().Be(404);
        ex.Codigo.Should().Be("LISTA_ESPERA_SIN_CANDIDATOS");
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    private static IGestorConcurrenciaListaEspera CrearGestorConEntradas(
        Guid convocatoriaId,
        IReadOnlyList<EntradaListaEspera> entradas)
    {
        var gestor = Substitute.For<IGestorConcurrenciaListaEspera>();
        gestor.EjecutarConBloqueoConvocatoriaAsync(
                convocatoriaId,
                Arg.Any<Func<IReadOnlyList<EntradaListaEspera>, CancellationToken, Task<EntradaListaEsperaDto>>>(),
                Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                var accion = callInfo.ArgAt<Func<IReadOnlyList<EntradaListaEspera>, CancellationToken, Task<EntradaListaEsperaDto>>>(1);
                var token = callInfo.ArgAt<CancellationToken>(2);
                return accion(entradas, token);
            });
        return gestor;
    }
}
