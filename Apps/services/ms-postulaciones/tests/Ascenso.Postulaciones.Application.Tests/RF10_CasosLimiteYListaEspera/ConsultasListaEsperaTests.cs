using Ascenso.Postulaciones.Application.ListaEspera.Consultas.ObtenerListaEsperaConvocatoria;
using Ascenso.Postulaciones.Application.ListaEspera.Consultas.ObtenerSiguienteCandidatoListaEspera;
using Ascenso.Postulaciones.Application.Tests.ObjectMothers;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.ListaEspera.Agregados;
using FluentAssertions;
using FluentValidation;
using NSubstitute;

namespace Ascenso.Postulaciones.Application.Tests.RF10_CasosLimiteYListaEspera;

// RF-10 (HU 10.2): Consultas ObtenerListaEsperaConvocatoriaQueryHandler y ObtenerSiguienteCandidatoListaEsperaQueryHandler.
public sealed class ConsultasListaEsperaTests
{
    private static ObtenerListaEsperaConvocatoriaQueryHandler CrearSutLista(
        IEntradaListaEsperaRepository? repo = null)
        => new(
            repo ?? Substitute.For<IEntradaListaEsperaRepository>(),
            new ObtenerListaEsperaConvocatoriaQueryValidator());

    private static ObtenerSiguienteCandidatoListaEsperaQueryHandler CrearSutSiguiente(
        IEntradaListaEsperaRepository? repo = null)
        => new(
            repo ?? Substitute.For<IEntradaListaEsperaRepository>(),
            new ObtenerSiguienteCandidatoListaEsperaQueryValidator());

    // HU 10.2 (RF-10): Consulta de lista de espera retorna contadores globales y aplica filtro por estado en minúsculas.
    [Fact]
    public async Task ObtenerListaEspera_ConFiltroPorEstado_RetornaContadoresGlobalesYFiltrados()
    {
        // Arrange (Stub de lectura)
        var convocatoriaId = UuidV7.Nuevo();
        var e1 = EntradaListaEsperaMother.Promovida(convocatoriaId, posicionOrden: 1);
        var e2 = EntradaListaEsperaMother.ElegiblePorVacante(convocatoriaId, posicionOrden: 2);
        var e3 = EntradaListaEsperaMother.EnEspera(convocatoriaId, posicionOrden: 3);
        var repo = Substitute.For<IEntradaListaEsperaRepository>();
        repo.ListarPorConvocatoriaAsync(convocatoriaId, null, Arg.Any<CancellationToken>())
            .Returns([e3, e1, e2]);
        var sut = CrearSutLista(repo);

        // Act
        var dto = await sut.HandleAsync(
            new ObtenerListaEsperaConvocatoriaQuery(convocatoriaId, Estado: "elegible_por_vacante", Pagina: 1, Tamano: 10),
            CancellationToken.None);

        // Assert
        dto.ConvocatoriaId.Should().Be(convocatoriaId);
        dto.TotalEnListaEspera.Should().Be(3);
        dto.TotalEnEspera.Should().Be(1);
        dto.TotalElegiblesPorVacante.Should().Be(1);
        dto.TotalPromovidas.Should().Be(1);
        dto.Entradas.Total.Should().Be(1);
        dto.Entradas.Items.Should().ContainSingle(i => i.Id == e2.Id && i.Estado == "ELEGIBLE_POR_VACANTE");
    }

    // HU 10.2 (RF-10): Parámetros inválidos en consulta de lista de espera lanzan ValidationException sin consultar repositorio.
    [Fact]
    public async Task ObtenerListaEspera_ConQueryInvalida_LanzaValidationExceptionSinConsultarRepo()
    {
        // Arrange (Dummy de repositorio)
        var repoDummy = Substitute.For<IEntradaListaEsperaRepository>();
        var sut = CrearSutLista(repoDummy);

        // Act
        var accion = () => sut.HandleAsync(
            new ObtenerListaEsperaConvocatoriaQuery(Guid.Empty, "EXPIRADA", 0, 101),
            CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<ValidationException>();
        repoDummy.ReceivedCalls().Should().BeEmpty();
    }

    // HU 10.2 (RF-10): ObtenerSiguienteCandidato retorna el siguiente pendiente en orden FIFO.
    [Fact]
    public async Task ObtenerSiguienteCandidato_CuandoExistePendiente_RetornaDto()
    {
        // Arrange (Stub de lectura)
        var convocatoriaId = UuidV7.Nuevo();
        var e2 = EntradaListaEsperaMother.ElegiblePorVacante(convocatoriaId, posicionOrden: 2);
        var repo = Substitute.For<IEntradaListaEsperaRepository>();
        repo.ObtenerSiguientePendientePorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(e2);
        var sut = CrearSutSiguiente(repo);

        // Act
        var dto = await sut.HandleAsync(new ObtenerSiguienteCandidatoListaEsperaQuery(convocatoriaId), CancellationToken.None);

        // Assert
        dto.Id.Should().Be(e2.Id);
        dto.PosicionOrden.Should().Be(2);
        dto.Estado.Should().Be("ELEGIBLE_POR_VACANTE");
    }

    // HU 10.2 (RF-10): Cuando no existe siguiente pendiente lanza 404 LISTA_ESPERA_SIN_CANDIDATOS.
    [Fact]
    public async Task ObtenerSiguienteCandidato_CuandoNoHayPendientes_Lanza404SinCandidatos()
    {
        // Arrange (Stub nulo)
        var convocatoriaId = UuidV7.Nuevo();
        var repo = Substitute.For<IEntradaListaEsperaRepository>();
        repo.ObtenerSiguientePendientePorConvocatoriaAsync(convocatoriaId, Arg.Any<CancellationToken>())
            .Returns((EntradaListaEspera?)null);
        var sut = CrearSutSiguiente(repo);

        // Act
        var accion = () => sut.HandleAsync(new ObtenerSiguienteCandidatoListaEsperaQuery(convocatoriaId), CancellationToken.None);

        // Assert
        var ex = (await accion.Should().ThrowAsync<ListaEsperaSinCandidatosException>()).Which;
        ex.EstadoHttp.Should().Be(404);
        ex.Codigo.Should().Be("LISTA_ESPERA_SIN_CANDIDATOS");
    }

    // HU 10.2 (RF-10): ConvocatoriaId vacío en consulta de siguiente candidato lanza ValidationException sin consultar repositorio.
    [Fact]
    public async Task ObtenerSiguienteCandidato_ConConvocatoriaVacia_LanzaValidationExceptionSinConsultarRepo()
    {
        // Arrange (Dummy de repositorio)
        var repoDummy = Substitute.For<IEntradaListaEsperaRepository>();
        var sut = CrearSutSiguiente(repoDummy);

        // Act
        var accion = () => sut.HandleAsync(new ObtenerSiguienteCandidatoListaEsperaQuery(Guid.Empty), CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<ValidationException>();
        repoDummy.ReceivedCalls().Should().BeEmpty();
    }
}
