using Ascenso.Plataforma.Application.Comunicaciones.Comandos.ConfigurarRecordatoriosComite;
using Ascenso.Plataforma.Application.Comunicaciones.Consultas.ObtenerConfiguracionRecordatoriosComite;
using Ascenso.Plataforma.Application.Tests.RF31_ComunicacionComite.ObjectMothers;
using Ascenso.Plataforma.Domain.Comunicaciones.Agregados;
using Ascenso.Plataforma.Domain.Comunicaciones.Enums;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Interfaces;
using FluentAssertions;
using FluentValidation;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Ascenso.Plataforma.Application.Tests.RF31_ComunicacionComite;

// RF-31 (HU 31.2): Configuración y consulta de días de anticipación por programa.
public sealed class ConfigurarYObtenerRecordatoriosComiteTests
{
    private static ConfigurarRecordatoriosComiteCommandHandler CrearConfigurarSut(
        IConfiguracionRecordatorioRepository? configRepo = null,
        IValidadorProgramasClient? validadorProgramas = null,
        IUnitOfWork? unitOfWork = null) =>
        new(
            configRepo ?? Substitute.For<IConfiguracionRecordatorioRepository>(),
            validadorProgramas ?? Substitute.For<IValidadorProgramasClient>(),
            unitOfWork ?? Substitute.For<IUnitOfWork>(),
            new UsuarioActualFijo(ComunicacionAplicacionMother.CoordinadorId),
            new ConfigurarRecordatoriosComiteCommandValidator(),
            new FakeTimeProvider(ComunicacionAplicacionMother.FechaBaseUtc));

    private static ObtenerConfiguracionRecordatoriosComiteQueryHandler CrearObtenerSut(
        IConfiguracionRecordatorioRepository? configRepo = null) =>
        new(configRepo ?? Substitute.For<IConfiguracionRecordatorioRepository>());

    // HU 31.2 (RF-31): Crear configuración para programa existente persiste días ordenados y devuelve EsPorDefecto=false.
    [Fact]
    public async Task ConfigurarRecordatorios_ProgramaExistenteSinConfigPrevia_CreaYGuarda()
    {
        // Arrange
        var configRepo = Substitute.For<IConfiguracionRecordatorioRepository>();
        configRepo.ObtenerPorProgramaYTipoAsync(ComunicacionAplicacionMother.ProgramaId, TipoPlazoVencimiento.EvaluacionComite, Arg.Any<CancellationToken>())
            .Returns((ConfiguracionRecordatorio?)null);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearConfigurarSut(configRepo: configRepo, unitOfWork: uow);

        // Act
        var dto = await sut.EjecutarAsync(
            new ConfigurarRecordatoriosComiteCommand(ComunicacionAplicacionMother.ProgramaId, [2, 7], Activo: true),
            CancellationToken.None);

        // Assert
        dto.ProgramaBecaId.Should().Be(ComunicacionAplicacionMother.ProgramaId);
        dto.DiasAnticipacion.Should().Equal(7, 2);
        dto.Activo.Should().BeTrue();
        dto.EsPorDefecto.Should().BeFalse();
        await configRepo.Received(1).AgregarAsync(
            Arg.Is<ConfiguracionRecordatorio>(c =>
                c.ProgramaBecaId == ComunicacionAplicacionMother.ProgramaId
                && c.DiasAnticipacion.Count == 2
                && c.DiasAnticipacion[0] == 7
                && c.DiasAnticipacion[1] == 2
                && c.Activo),
            Arg.Any<CancellationToken>());
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    // HU 31.2 (RF-31): Actualizar una configuración existente modifica días y activo sin agregar una nueva fila.
    [Fact]
    public async Task ConfigurarRecordatorios_CuandoYaExisteConfiguracion_ActualizaYGuarda()
    {
        // Arrange
        var existente = ComunicacionAplicacionMother.CrearConfiguracion(dias: [5, 2], activo: true);
        var configRepo = Substitute.For<IConfiguracionRecordatorioRepository>();
        configRepo.ObtenerPorProgramaYTipoAsync(ComunicacionAplicacionMother.ProgramaId, TipoPlazoVencimiento.EvaluacionComite, Arg.Any<CancellationToken>())
            .Returns(existente);
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearConfigurarSut(configRepo: configRepo, unitOfWork: uow);

        // Act
        var dto = await sut.EjecutarAsync(
            new ConfigurarRecordatoriosComiteCommand(ComunicacionAplicacionMother.ProgramaId, [10, 3], Activo: false),
            CancellationToken.None);

        // Assert
        dto.DiasAnticipacion.Should().Equal(10, 3);
        dto.Activo.Should().BeFalse();
        await configRepo.DidNotReceiveWithAnyArgs().AgregarAsync(default!, default);
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    // HU 31.2 (RF-31): Rechaza días nulos, vacíos, fuera de 1–30 o duplicados con código DIAS_ANTICIPACION_INVALIDOS.
    [Theory]
    [InlineData(null)]
    [InlineData(new int[0])]
    [InlineData(new[] { 0, 5 })]
    [InlineData(new[] { 31 })]
    [InlineData(new[] { 5, 5 })]
    public async Task ConfigurarRecordatorios_ConDiasInvalidos_LanzaValidacionConCodigoContractualYNoPersiste(int[]? dias)
    {
        // Arrange
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearConfigurarSut(unitOfWork: uow);

        // Act
        var accion = () => sut.EjecutarAsync(
            new ConfigurarRecordatoriosComiteCommand(ComunicacionAplicacionMother.ProgramaId, dias, Activo: true),
            CancellationToken.None);

        // Assert
        var ex = (await accion.Should().ThrowAsync<ValidationException>()).Which;
        ex.Errors.Should().Contain(e => e.ErrorCode == DiasAnticipacionInvalidosException.CodigoError);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 31.2 (RF-31): Si el programa no existe en MS-PRG, responde 404 PROGRAMA_NO_ENCONTRADO sin persistir.
    [Fact]
    public async Task ConfigurarRecordatorios_CuandoProgramaNoExiste_Lanza404ProgramaNoEncontradoYNoPersiste()
    {
        // Arrange
        var validador = Substitute.For<IValidadorProgramasClient>();
        validador.ValidarExistenciaProgramasAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new ProgramaNoEncontradoException([ComunicacionAplicacionMother.ProgramaId]));
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearConfigurarSut(validadorProgramas: validador, unitOfWork: uow);

        // Act
        var accion = () => sut.EjecutarAsync(
            new ConfigurarRecordatoriosComiteCommand(ComunicacionAplicacionMother.ProgramaId, [5, 2], Activo: true),
            CancellationToken.None);

        // Assert
        var ex = (await accion.Should().ThrowAsync<ProgramaNoEncontradoException>()).Which;
        ex.Codigo.Should().Be(ProgramaNoEncontradoException.CodigoError);
        ex.EstadoHttp.Should().Be(404);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // HU 31.2 (RF-31): Consultar un programa sin configuración devuelve [5, 2] por defecto.
    [Fact]
    public async Task ObtenerConfiguracion_SinRegistroPersistido_RetornaPorDefectoCincoYDos()
    {
        // Arrange
        var configRepo = Substitute.For<IConfiguracionRecordatorioRepository>();
        configRepo.ObtenerSoloLecturaPorProgramaYTipoAsync(ComunicacionAplicacionMother.ProgramaId, TipoPlazoVencimiento.EvaluacionComite, Arg.Any<CancellationToken>())
            .Returns((ConfiguracionRecordatorio?)null);
        var sut = CrearObtenerSut(configRepo);

        // Act
        var dto = await sut.EjecutarAsync(
            new ObtenerConfiguracionRecordatoriosComiteQuery(ComunicacionAplicacionMother.ProgramaId),
            CancellationToken.None);

        // Assert
        dto.DiasAnticipacion.Should().Equal(5, 2);
        dto.Activo.Should().BeTrue();
        dto.EsPorDefecto.Should().BeTrue();
        dto.TipoPlazo.Should().Be("EVALUACION_COMITE");
    }

    // HU 31.2 (RF-31): Consultar un programa con configuración guardada devuelve los datos persistidos.
    [Fact]
    public async Task ObtenerConfiguracion_ConRegistroPersistido_RetornaConfiguracionGuardada()
    {
        // Arrange
        var existente = ComunicacionAplicacionMother.CrearConfiguracion(dias: [7, 3, 1], activo: false);
        var configRepo = Substitute.For<IConfiguracionRecordatorioRepository>();
        configRepo.ObtenerSoloLecturaPorProgramaYTipoAsync(ComunicacionAplicacionMother.ProgramaId, TipoPlazoVencimiento.EvaluacionComite, Arg.Any<CancellationToken>())
            .Returns(existente);
        var sut = CrearObtenerSut(configRepo);

        // Act
        var dto = await sut.EjecutarAsync(
            new ObtenerConfiguracionRecordatoriosComiteQuery(ComunicacionAplicacionMother.ProgramaId),
            CancellationToken.None);

        // Assert
        dto.DiasAnticipacion.Should().Equal(7, 3, 1);
        dto.Activo.Should().BeFalse();
        dto.EsPorDefecto.Should().BeFalse();
    }
}
