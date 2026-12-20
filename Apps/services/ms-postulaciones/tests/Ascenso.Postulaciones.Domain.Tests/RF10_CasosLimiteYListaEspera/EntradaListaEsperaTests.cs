using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.ListaEspera.Agregados;
using Ascenso.Postulaciones.Domain.Tests.ObjectMothers;
using FluentAssertions;

namespace Ascenso.Postulaciones.Domain.Tests.RF10_CasosLimiteYListaEspera;

// RF-10 (HU 10.2): Agregado raíz EntradaListaEspera — invariantes de creación y máquina de estados.
public sealed class EntradaListaEsperaTests
{
    private static readonly DateTimeOffset _fechaIngresoCaracas = new(2026, 11, 27, 10, 0, 0, TimeSpan.FromHours(-4));
    private static readonly DateTimeOffset _fechaIngresoUtc = new(2026, 11, 27, 14, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset _fechaElegibilidadCaracas = new(2026, 11, 28, 12, 30, 0, TimeSpan.FromHours(-4));
    private static readonly DateTimeOffset _fechaElegibilidadUtc = new(2026, 11, 28, 16, 30, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset _fechaPromocionCaracas = new(2026, 11, 29, 15, 0, 0, TimeSpan.FromHours(-4));
    private static readonly DateTimeOffset _fechaPromocionUtc = new(2026, 11, 29, 19, 0, 0, TimeSpan.Zero);

    // HU 10.2 (RF-10): Crear una entrada válida inicializa UUIDv7, estado EN_ESPERA, fecha UTC y auditoría.
    [Fact]
    public void Crear_ConDatosValidos_InicializaEnEsperaConUuidV7YFechaUtc()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var programaBecaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var actorId = UuidV7.Nuevo();

        // Act
        var entrada = EntradaListaEspera.Crear(
            convocatoriaId,
            programaBecaId,
            postulacionId,
            posicionOrden: 1,
            montoEstimadoBecaSnapshot: 1500.50m,
            fechaIngreso: _fechaIngresoCaracas,
            usuarioActorId: actorId);

        // Assert
        entrada.Id.Should().NotBeEmpty();
        entrada.Id.Version.Should().Be(7);
        entrada.ConvocatoriaId.Should().Be(convocatoriaId);
        entrada.ProgramaBecaId.Should().Be(programaBecaId);
        entrada.PostulacionId.Should().Be(postulacionId);
        entrada.PosicionOrden.Should().Be(1);
        entrada.MontoEstimadoBecaSnapshot.Should().Be(1500.50m);
        entrada.Estado.Should().Be(EstadoListaEspera.EnEspera);
        entrada.FechaIngreso.Should().Be(_fechaIngresoUtc);
        entrada.FechaIngreso.Offset.Should().Be(TimeSpan.Zero);
        entrada.FechaElegibilidad.Should().BeNull();
        entrada.FechaPromocion.Should().BeNull();
        entrada.PromovidoPorUsuarioId.Should().BeNull();
        entrada.MotivoPromocion.Should().BeNull();
        entrada.EstaPromovida.Should().BeFalse();
        entrada.EstaPendiente.Should().BeTrue();
        entrada.Version.Should().Be(1);
        entrada.UsuarioCreacionId.Should().Be(actorId);
        entrada.UsuarioModificacionId.Should().Be(actorId);
    }

    // HU 10.2 (RF-10): Identificadores vacíos al crear lanzan ListaEsperaInvalidaException.
    [Theory]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    public void Crear_ConIdentificadoresVacios_LanzaListaEsperaInvalida(
        bool convocatoriaVacia,
        bool programaVacio,
        bool postulacionVacia)
    {
        // Arrange
        var convocatoriaId = convocatoriaVacia ? Guid.Empty : UuidV7.Nuevo();
        var programaId = programaVacio ? Guid.Empty : UuidV7.Nuevo();
        var postulacionId = postulacionVacia ? Guid.Empty : UuidV7.Nuevo();

        // Act
        var accion = () => EntradaListaEspera.Crear(
            convocatoriaId,
            programaId,
            postulacionId,
            posicionOrden: 1,
            montoEstimadoBecaSnapshot: 1000.00m,
            fechaIngreso: _fechaIngresoUtc,
            usuarioActorId: UuidV7.Nuevo());

        // Assert
        accion.Should().Throw<ListaEsperaInvalidaException>();
    }

    // HU 10.2 (RF-10): Posición menor a 1 o monto <= 0 o con más de dos decimales lanzan ListaEsperaInvalidaException.
    [Theory]
    [InlineData(0, 1000.00)]
    [InlineData(-2, 1000.00)]
    [InlineData(1, 0.00)]
    [InlineData(1, -100.00)]
    [InlineData(1, 1000.123)]
    public void Crear_ConPosicionOMontoInvalido_LanzaListaEsperaInvalida(int posicion, double montoDouble)
    {
        // Arrange & Act
        var accion = () => EntradaListaEspera.Crear(
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            posicionOrden: posicion,
            montoEstimadoBecaSnapshot: (decimal)montoDouble,
            fechaIngreso: _fechaIngresoUtc,
            usuarioActorId: UuidV7.Nuevo());

        // Assert
        accion.Should().Throw<ListaEsperaInvalidaException>();
    }

    // HU 10.2 (RF-10): Fecha de ingreso default o actor vacío lanzan ArgumentException.
    [Fact]
    public void Crear_ConFechaDefault_LanzaArgumentException()
    {
        // Arrange & Act
        var accion = () => EntradaListaEspera.Crear(
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            1,
            1000.00m,
            default,
            UuidV7.Nuevo());

        // Assert
        accion.Should().Throw<ArgumentException>();
    }

    // HU 10.2 (RF-10): Actor vacío al crear lanza ArgumentException.
    [Fact]
    public void Crear_ConActorVacio_LanzaArgumentException()
    {
        // Arrange & Act
        var accion = () => EntradaListaEspera.Crear(
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            1,
            1000.00m,
            _fechaIngresoUtc,
            Guid.Empty);

        // Assert
        accion.Should().Throw<ArgumentException>();
    }

    // HU 10.2 (RF-10): MarcarElegiblePorVacante desde EN_ESPERA transiciona a ELEGIBLE_POR_VACANTE en UTC e incrementa versión.
    [Fact]
    public void MarcarElegiblePorVacante_DesdeEnEspera_TransicionaAElegibleEIncrementaVersion()
    {
        // Arrange
        var entrada = EntradaListaEsperaMother.EnEspera(fechaIngreso: _fechaIngresoUtc);
        var actorId = UuidV7.Nuevo();

        // Act
        entrada.MarcarElegiblePorVacante(_fechaElegibilidadCaracas, actorId);

        // Assert
        entrada.Estado.Should().Be(EstadoListaEspera.ElegiblePorVacante);
        entrada.FechaElegibilidad.Should().Be(_fechaElegibilidadUtc);
        entrada.FechaElegibilidad!.Value.Offset.Should().Be(TimeSpan.Zero);
        entrada.FechaPromocion.Should().BeNull();
        entrada.EstaPromovida.Should().BeFalse();
        entrada.EstaPendiente.Should().BeTrue();
        entrada.Version.Should().Be(2);
        entrada.UsuarioModificacionId.Should().Be(actorId);
        entrada.FechaUltimaModificacion.Should().Be(_fechaElegibilidadUtc);
    }

    // HU 10.2 (RF-10): Promover desde ELEGIBLE_POR_VACANTE preserva fecha de elegibilidad y normaliza motivo.
    [Fact]
    public void Promover_DesdeElegiblePorVacante_TransicionaAPromovidaYPreservaElegibilidad()
    {
        // Arrange
        var entrada = EntradaListaEsperaMother.ElegiblePorVacante(
            fechaIngreso: _fechaIngresoUtc,
            fechaElegibilidad: _fechaElegibilidadUtc);
        var coordinadorId = UuidV7.Nuevo();

        // Act
        entrada.Promover(_fechaPromocionCaracas, coordinadorId, "  Vacante confirmada tras rechazo de oferta.  ");

        // Assert
        entrada.Estado.Should().Be(EstadoListaEspera.Promovida);
        entrada.FechaElegibilidad.Should().Be(_fechaElegibilidadUtc);
        entrada.FechaPromocion.Should().Be(_fechaPromocionUtc);
        entrada.FechaPromocion!.Value.Offset.Should().Be(TimeSpan.Zero);
        entrada.PromovidoPorUsuarioId.Should().Be(coordinadorId);
        entrada.MotivoPromocion.Should().Be("Vacante confirmada tras rechazo de oferta.");
        entrada.EstaPromovida.Should().BeTrue();
        entrada.EstaPendiente.Should().BeFalse();
        entrada.Version.Should().Be(3);
    }

    // HU 10.2 (RF-10): Promover directamente desde EN_ESPERA con motivo de solo espacios registra MotivoPromocion nulo.
    [Fact]
    public void Promover_DirectoDesdeEnEsperaConMotivoEspacios_TransicionaConMotivoNulo()
    {
        // Arrange
        var entrada = EntradaListaEsperaMother.EnEspera(fechaIngreso: _fechaIngresoUtc);
        var coordinadorId = UuidV7.Nuevo();

        // Act
        entrada.Promover(_fechaPromocionUtc, coordinadorId, "   ");

        // Assert
        entrada.Estado.Should().Be(EstadoListaEspera.Promovida);
        entrada.FechaElegibilidad.Should().BeNull();
        entrada.PromovidoPorUsuarioId.Should().Be(coordinadorId);
        entrada.MotivoPromocion.Should().BeNull();
        entrada.EstaPromovida.Should().BeTrue();
        entrada.Version.Should().Be(2);
    }

    // HU 10.2 (RF-10): Motivo en el límite exacto de 500 caracteres se acepta tras Trim.
    [Fact]
    public void Promover_ConMotivoEnLimiteExactoDe500Caracteres_AceptaYNormaliza()
    {
        // Arrange
        var entrada = EntradaListaEsperaMother.EnEspera(fechaIngreso: _fechaIngresoUtc);
        var motivoExacto = new string('B', EntradaListaEspera.LongitudMaximaMotivoPromocion);

        // Act
        entrada.Promover(_fechaPromocionUtc, UuidV7.Nuevo(), $"  {motivoExacto}  ");

        // Assert
        entrada.Estado.Should().Be(EstadoListaEspera.Promovida);
        entrada.MotivoPromocion.Should().Be(motivoExacto);
    }

    // HU 10.2 (RF-10): Motivo que supera 500 caracteres se rechaza con MotivoPromocionInvalidoException sin mutar estado.
    [Fact]
    public void Promover_ConMotivoMayorA500Caracteres_LanzaMotivoInvalidoYSinMutar()
    {
        // Arrange
        var entrada = EntradaListaEsperaMother.ElegiblePorVacante(
            fechaIngreso: _fechaIngresoUtc,
            fechaElegibilidad: _fechaElegibilidadUtc);
        var motivoLargo = new string('A', EntradaListaEspera.LongitudMaximaMotivoPromocion + 1);

        // Act
        var accion = () => entrada.Promover(_fechaPromocionUtc, UuidV7.Nuevo(), motivoLargo);

        // Assert
        var ex = accion.Should().Throw<MotivoPromocionInvalidoException>().Which;
        ex.EstadoHttp.Should().Be(422);
        ex.Codigo.Should().Be(MotivoPromocionInvalidoException.CodigoError);
        entrada.Estado.Should().Be(EstadoListaEspera.ElegiblePorVacante);
    }

    // HU 10.2 (RF-10): Marcar elegible una entrada ya ELEGIBLE_POR_VACANTE lanza EntradaListaEsperaYaElegibleException.
    [Fact]
    public void MarcarElegiblePorVacante_CuandoYaEstaElegible_LanzaYaElegible()
    {
        // Arrange
        var entrada = EntradaListaEsperaMother.ElegiblePorVacante();

        // Act
        var accion = () => entrada.MarcarElegiblePorVacante(_fechaPromocionUtc, UuidV7.Nuevo());

        // Assert
        var ex = accion.Should().Throw<EntradaListaEsperaYaElegibleException>().Which;
        ex.EstadoHttp.Should().Be(409);
        ex.Codigo.Should().Be(EntradaListaEsperaYaElegibleException.CodigoError);
    }

    // HU 10.2 (RF-10): Marcar elegible una entrada ya PROMOVIDA lanza EntradaListaEsperaYaPromovidaException.
    [Fact]
    public void MarcarElegiblePorVacante_CuandoYaEstaPromovida_LanzaYaPromovida()
    {
        // Arrange
        var entrada = EntradaListaEsperaMother.Promovida();

        // Act
        var accion = () => entrada.MarcarElegiblePorVacante(_fechaPromocionUtc.AddHours(1), UuidV7.Nuevo());

        // Assert
        var ex = accion.Should().Throw<EntradaListaEsperaYaPromovidaException>().Which;
        ex.EstadoHttp.Should().Be(409);
        ex.Codigo.Should().Be(EntradaListaEsperaYaPromovidaException.CodigoError);
    }

    // HU 10.2 (RF-10): Promover una entrada ya PROMOVIDA lanza EntradaListaEsperaYaPromovidaException.
    [Fact]
    public void Promover_CuandoYaEstaPromovida_LanzaYaPromovida()
    {
        // Arrange
        var entrada = EntradaListaEsperaMother.Promovida();

        // Act
        var accion = () => entrada.Promover(_fechaPromocionUtc.AddHours(1), UuidV7.Nuevo(), "Intento duplicado");

        // Assert
        var ex = accion.Should().Throw<EntradaListaEsperaYaPromovidaException>().Which;
        ex.EstadoHttp.Should().Be(409);
        ex.Codigo.Should().Be(EntradaListaEsperaYaPromovidaException.CodigoError);
    }

    // HU 10.2 (RF-10): Fecha default o actor vacío en transiciones lanzan ArgumentException.
    [Fact]
    public void MarcarElegiblePorVacante_ConFechaDefaultOActorVacio_LanzaArgumentException()
    {
        // Arrange
        var entrada = EntradaListaEsperaMother.EnEspera();

        // Act
        var sinFecha = () => entrada.MarcarElegiblePorVacante(default, UuidV7.Nuevo());
        var sinActor = () => entrada.MarcarElegiblePorVacante(_fechaElegibilidadUtc, Guid.Empty);

        // Assert
        sinFecha.Should().Throw<ArgumentException>();
        sinActor.Should().Throw<ArgumentException>();
    }

    // HU 10.2 (RF-10): Fecha default o actor vacío al promover lanzan ArgumentException.
    [Fact]
    public void Promover_ConFechaDefaultOActorVacio_LanzaArgumentException()
    {
        // Arrange
        var entrada = EntradaListaEsperaMother.EnEspera();

        // Act
        var sinFecha = () => entrada.Promover(default, UuidV7.Nuevo());
        var sinActor = () => entrada.Promover(_fechaPromocionUtc, Guid.Empty);

        // Assert
        sinFecha.Should().Throw<ArgumentException>();
        sinActor.Should().Throw<ArgumentException>();
    }
}
