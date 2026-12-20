using Ascenso.Plataforma.Application.Calendario.Comandos.ActivarPeriodoAcademico;
using Ascenso.Plataforma.Domain.Calendario.Agregados;
using Ascenso.Plataforma.Domain.Calendario.Enums;
using Ascenso.Plataforma.Domain.Excepciones;
using FluentAssertions;
using FluentValidation;

namespace Ascenso.Plataforma.Application.Tests.Calendario;

public sealed class ActivarPeriodoAcademicoCommandHandlerTests
{
    private static readonly Guid _actorId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid _id1 = Guid.Parse("01950000-0000-7000-8000-000000003821");
    private static readonly Guid _id2 = Guid.Parse("01950000-0000-7000-8000-000000003822");
    private static readonly Guid _id3 = Guid.Parse("01950000-0000-7000-8000-000000003823");
    private static readonly DateTimeOffset _fechaBaseUtc = new(2026, 1, 10, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset _fechaActivacionUtc = new(2026, 6, 20, 14, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task EjecutarAsync_ConVigenteSalienteYConfirmacion_CierraSalientePrimeroActivaEntranteYPublicaEventos()
    {
        var saliente = CrearVigente(_id1, "2026-1", 1, new DateOnly(2026, 1, 15), new DateOnly(2026, 7, 15));
        var entrante = CrearProgramado(_id2, "2026-2", 2, new DateOnly(2026, 6, 20), new DateOnly(2026, 12, 15));
        var (handler, uow, auditoria, eventos, fallos) = CrearEscenario([saliente, entrante]);

        var estadosEnGuardados = new List<(int NumeroGuardado, EstadoPeriodo EstadoSaliente, bool ActualSaliente, EstadoPeriodo EstadoEntrante, bool ActualEntrante)>();
        uow.AlGuardar = numero => estadosEnGuardados.Add((
            numero,
            saliente.Estado,
            saliente.EsActual,
            entrante.Estado,
            entrante.EsActual));

        var resultado = await handler.EjecutarAsync(new ActivarPeriodoAcademicoCommand(
            _id2,
            ConfirmacionExplicita: true,
            VersionEntrante: 1,
            VersionSaliente: 2));

        uow.TransaccionesIniciadas.Should().Be(1);
        uow.Guardados.Should().Be(2);
        estadosEnGuardados.Should().Equal(
            (1, EstadoPeriodo.Finalizado, false, EstadoPeriodo.Programado, false),
            (2, EstadoPeriodo.Finalizado, false, EstadoPeriodo.Vigente, true));

        resultado.PeriodoActivado.Id.Should().Be(_id2);
        resultado.PeriodoActivado.Estado.Should().Be("VIGENTE");
        resultado.PeriodoActivado.EsActual.Should().BeTrue();
        resultado.PeriodoActivado.Version.Should().Be(2);
        resultado.PeriodoFinalizado.Should().NotBeNull();
        resultado.PeriodoFinalizado!.Id.Should().Be(_id1);
        resultado.PeriodoFinalizado.Estado.Should().Be("FINALIZADO");
        resultado.PeriodoFinalizado.EsActual.Should().BeFalse();
        resultado.PeriodoFinalizado.Version.Should().Be(3);

        auditoria.Eventos.Should().ContainSingle()
            .Which.Accion.Should().Be("PERIODO_ACADEMICO_ACTIVADO");
        eventos.Activados.Should().ContainSingle()
            .Which.Should().Match<Domain.Calendario.Eventos.PeriodoAcademicoActivadoEvento>(e =>
                e.PeriodoEntranteId == _id2
                && e.CodigoEntrante == "2026-2"
                && e.PeriodoSalienteId == _id1
                && e.CodigoSaliente == "2026-1"
                && e.UsuarioActorId == _actorId
                && e.FechaUtc == new DateTimeOffset(2026, 6, 20, 14, 0, 0, TimeSpan.Zero)
                && e.VersionEntrante == 2);
        fallos.Fallos.Should().BeEmpty();
    }

    [Fact]
    public async Task EjecutarAsync_SinPeriodoVigente_ActivaPrimerProgramadoEnUnSoloGuardado()
    {
        var p1 = CrearProgramado(_id1, "2026-1", 1, new DateOnly(2026, 1, 15), new DateOnly(2026, 7, 15));
        var p2 = CrearProgramado(_id2, "2026-2", 2, new DateOnly(2026, 6, 20), new DateOnly(2026, 12, 15));
        var (handler, uow, auditoria, eventos, _) = CrearEscenario([p1, p2]);

        var resultado = await handler.EjecutarAsync(new ActivarPeriodoAcademicoCommand(
            _id1,
            ConfirmacionExplicita: true,
            VersionEntrante: 1,
            VersionSaliente: null));

        uow.TransaccionesIniciadas.Should().Be(1);
        uow.Guardados.Should().Be(1);
        resultado.PeriodoActivado.Id.Should().Be(_id1);
        resultado.PeriodoActivado.Estado.Should().Be("VIGENTE");
        resultado.PeriodoActivado.EsActual.Should().BeTrue();
        resultado.PeriodoFinalizado.Should().BeNull();
        auditoria.Eventos.Should().ContainSingle();
        eventos.Activados.Should().ContainSingle()
            .Which.PeriodoSalienteId.Should().BeNull();
    }

    [Fact]
    public async Task EjecutarAsync_SinConfirmacionExplicita_LanzaConfirmacionRequeridaSinEscribir()
    {
        var p1 = CrearProgramado(_id1, "2026-1", 1, new DateOnly(2026, 1, 15), new DateOnly(2026, 7, 15));
        var (handler, uow, auditoria, eventos, _) = CrearEscenario([p1]);

        var accion = () => handler.EjecutarAsync(new ActivarPeriodoAcademicoCommand(
            _id1,
            ConfirmacionExplicita: false,
            VersionEntrante: 1,
            VersionSaliente: null));

        var ex = await accion.Should().ThrowAsync<ConfirmacionActivacionPeriodoRequeridaException>();
        ex.Which.Codigo.Should().Be("CONFIRMACION_ACTIVACION_REQUERIDA");
        ex.Which.EstadoHttp.Should().Be(400);
        uow.Guardados.Should().Be(0);
        auditoria.Eventos.Should().BeEmpty();
        eventos.Activados.Should().BeEmpty();
    }

    [Fact]
    public async Task EjecutarAsync_SinConfirmacionYConDatosInvalidos_PriorizaConfirmacionRequeridaSobreValidacion()
    {
        var (handler, uow, _, _, _) = CrearEscenario([]);

        var accion = () => handler.EjecutarAsync(new ActivarPeriodoAcademicoCommand(
            Guid.Empty,
            ConfirmacionExplicita: false,
            VersionEntrante: 0,
            VersionSaliente: 0));

        var ex = await accion.Should().ThrowAsync<ConfirmacionActivacionPeriodoRequeridaException>();
        ex.Which.Codigo.Should().Be("CONFIRMACION_ACTIVACION_REQUERIDA");
        uow.Guardados.Should().Be(0);
    }

    [Fact]
    public async Task EjecutarAsync_SinUsuarioAutenticadoYSinConfirmacion_PriorizaNoAutenticado()
    {
        var repo = new PeriodoAcademicoRepositoryFake();
        var uow = new UnitOfWorkFake();
        var handler = new ActivarPeriodoAcademicoCommandHandler(
            repo,
            uow,
            new UsuarioActualStub(Guid.Empty),
            new PublicadorAuditoriaSpy(),
            new PublicadorEventosSpy(),
            new RegistradorFallosSpy(),
            new ActivarPeriodoAcademicoCommandValidator(),
            new RelojFijo(_fechaActivacionUtc));

        var accion = () => handler.EjecutarAsync(new ActivarPeriodoAcademicoCommand(
            _id1,
            ConfirmacionExplicita: false,
            VersionEntrante: 1,
            VersionSaliente: null));

        var ex = await accion.Should().ThrowAsync<DomainException>();
        ex.Which.EstadoHttp.Should().Be(401);
        uow.Guardados.Should().Be(0);
    }

    [Theory]
    [InlineData("00000000-0000-0000-0000-000000000000", 1, null)]
    [InlineData("01950000-0000-7000-8000-000000003821", 0, null)]
    [InlineData("01950000-0000-7000-8000-000000003821", -1, null)]
    [InlineData("01950000-0000-7000-8000-000000003821", 1, 0)]
    [InlineData("01950000-0000-7000-8000-000000003821", 1, -1)]
    public async Task EjecutarAsync_ConConfirmacionPeroParametrosFueraDeBorde_LanzaValidationException(
        string periodoIdTexto,
        int versionEntrante,
        int? versionSaliente)
    {
        var (handler, uow, _, _, _) = CrearEscenario([]);

        var accion = () => handler.EjecutarAsync(new ActivarPeriodoAcademicoCommand(
            Guid.Parse(periodoIdTexto),
            ConfirmacionExplicita: true,
            VersionEntrante: versionEntrante,
            VersionSaliente: versionSaliente));

        await accion.Should().ThrowAsync<ValidationException>();
        uow.Guardados.Should().Be(0);
    }

    [Fact]
    public async Task EjecutarAsync_CuandoPeriodoNoExiste_LanzaNoEncontrado()
    {
        var (handler, uow, _, _, _) = CrearEscenario([]);

        var accion = () => handler.EjecutarAsync(new ActivarPeriodoAcademicoCommand(
            _id1,
            ConfirmacionExplicita: true,
            VersionEntrante: 1,
            VersionSaliente: null));

        var ex = await accion.Should().ThrowAsync<PeriodoAcademicoNoEncontradoException>();
        ex.Which.EstadoHttp.Should().Be(404);
        uow.Guardados.Should().Be(0);
    }

    [Fact]
    public async Task EjecutarAsync_SobrePeriodoFinalizadoConVersionObsoleta_PriorizaTransicionInvalida()
    {
        var p1 = CrearFinalizado(_id1, "2025-2", 1, new DateOnly(2025, 7, 1), new DateOnly(2025, 12, 15));
        var p2 = CrearVigente(_id2, "2026-1", 2, new DateOnly(2026, 1, 15), new DateOnly(2026, 7, 15));
        var (handler, uow, _, _, _) = CrearEscenario([p1, p2]);

        var accion = () => handler.EjecutarAsync(new ActivarPeriodoAcademicoCommand(
            _id1,
            ConfirmacionExplicita: true,
            VersionEntrante: 99,
            VersionSaliente: 99));

        var ex = await accion.Should().ThrowAsync<TransicionPeriodoInvalidaException>();
        ex.Which.Codigo.Should().Be("TRANSICION_INVALIDA");
        ex.Which.EstadoHttp.Should().Be(409);
        uow.Guardados.Should().Be(0);
    }

    [Fact]
    public async Task EjecutarAsync_SobrePeriodoVigente_LanzaTransicionInvalida()
    {
        var p1 = CrearVigente(_id1, "2026-1", 1, new DateOnly(2026, 1, 15), new DateOnly(2026, 7, 15));
        var (handler, uow, _, _, _) = CrearEscenario([p1]);

        var accion = () => handler.EjecutarAsync(new ActivarPeriodoAcademicoCommand(
            _id1,
            ConfirmacionExplicita: true,
            VersionEntrante: 2,
            VersionSaliente: 2));

        await accion.Should().ThrowAsync<TransicionPeriodoInvalidaException>();
        uow.Guardados.Should().Be(0);
    }

    [Fact]
    public async Task EjecutarAsync_SaltandoPeriodoProgramadoIntermedio_LanzaTransicionInvalida()
    {
        var p1 = CrearVigente(_id1, "2026-1", 1, new DateOnly(2026, 1, 15), new DateOnly(2026, 7, 15));
        var p2 = CrearProgramado(_id2, "2026-2", 2, new DateOnly(2026, 6, 20), new DateOnly(2026, 12, 15));
        var p3 = CrearProgramado(_id3, "2027-1", 3, new DateOnly(2027, 1, 15), new DateOnly(2027, 7, 15));
        var (handler, uow, _, _, _) = CrearEscenario([p1, p2, p3]);

        var accion = () => handler.EjecutarAsync(new ActivarPeriodoAcademicoCommand(
            _id3,
            ConfirmacionExplicita: true,
            VersionEntrante: 1,
            VersionSaliente: 2));

        await accion.Should().ThrowAsync<TransicionPeriodoInvalidaException>();
        uow.Guardados.Should().Be(0);
    }

    [Fact]
    public async Task EjecutarAsync_ConVersionEntranteObsoleta_LanzaConflictoConcurrencia()
    {
        var saliente = CrearVigente(_id1, "2026-1", 1, new DateOnly(2026, 1, 15), new DateOnly(2026, 7, 15));
        var entrante = CrearProgramado(_id2, "2026-2", 2, new DateOnly(2026, 6, 20), new DateOnly(2026, 12, 15));
        var (handler, uow, _, _, _) = CrearEscenario([saliente, entrante]);

        var accion = () => handler.EjecutarAsync(new ActivarPeriodoAcademicoCommand(
            _id2,
            ConfirmacionExplicita: true,
            VersionEntrante: 5,
            VersionSaliente: 2));

        var ex = await accion.Should().ThrowAsync<ExcepcionConflictoConcurrencia>();
        ex.Which.EstadoHttp.Should().Be(409);
        uow.Guardados.Should().Be(0);
    }

    [Fact]
    public async Task EjecutarAsync_ConVersionSalienteObsoleta_LanzaConflictoConcurrencia()
    {
        var saliente = CrearVigente(_id1, "2026-1", 1, new DateOnly(2026, 1, 15), new DateOnly(2026, 7, 15));
        var entrante = CrearProgramado(_id2, "2026-2", 2, new DateOnly(2026, 6, 20), new DateOnly(2026, 12, 15));
        var (handler, uow, _, _, _) = CrearEscenario([saliente, entrante]);

        var accion = () => handler.EjecutarAsync(new ActivarPeriodoAcademicoCommand(
            _id2,
            ConfirmacionExplicita: true,
            VersionEntrante: 1,
            VersionSaliente: 1));

        await accion.Should().ThrowAsync<ExcepcionConflictoConcurrencia>();
        uow.Guardados.Should().Be(0);
    }

    [Fact]
    public async Task EjecutarAsync_ConVersionSalienteOmitidaHabiendoVigente_LanzaConflictoConcurrencia()
    {
        var saliente = CrearVigente(_id1, "2026-1", 1, new DateOnly(2026, 1, 15), new DateOnly(2026, 7, 15));
        var entrante = CrearProgramado(_id2, "2026-2", 2, new DateOnly(2026, 6, 20), new DateOnly(2026, 12, 15));
        var (handler, uow, _, _, _) = CrearEscenario([saliente, entrante]);

        var accion = () => handler.EjecutarAsync(new ActivarPeriodoAcademicoCommand(
            _id2,
            ConfirmacionExplicita: true,
            VersionEntrante: 1,
            VersionSaliente: null));

        await accion.Should().ThrowAsync<ExcepcionConflictoConcurrencia>();
        uow.Guardados.Should().Be(0);
    }

    [Fact]
    public async Task EjecutarAsync_ConVersionSalienteIndicadaSinHaberVigente_LanzaConflictoConcurrencia()
    {
        var p1 = CrearProgramado(_id1, "2026-1", 1, new DateOnly(2026, 1, 15), new DateOnly(2026, 7, 15));
        var (handler, uow, _, _, _) = CrearEscenario([p1]);

        var accion = () => handler.EjecutarAsync(new ActivarPeriodoAcademicoCommand(
            _id1,
            ConfirmacionExplicita: true,
            VersionEntrante: 1,
            VersionSaliente: 2));

        await accion.Should().ThrowAsync<ExcepcionConflictoConcurrencia>();
        uow.Guardados.Should().Be(0);
    }

    [Fact]
    public async Task EjecutarAsync_SiFallanAuditoriaYBusPostCommit_CompletaYRegistraAmbosFallos()
    {
        var p1 = CrearProgramado(_id1, "2026-1", 1, new DateOnly(2026, 1, 15), new DateOnly(2026, 7, 15));
        var (handler, uow, auditoria, eventos, fallos) = CrearEscenario([p1]);
        auditoria.ExcepcionASimular = new InvalidOperationException("Fallo auditoría");
        eventos.ExcepcionASimular = new InvalidOperationException("Fallo bus");

        var resultado = await handler.EjecutarAsync(new ActivarPeriodoAcademicoCommand(
            _id1,
            ConfirmacionExplicita: true,
            VersionEntrante: 1,
            VersionSaliente: null));

        uow.Guardados.Should().Be(1);
        resultado.PeriodoActivado.Estado.Should().Be("VIGENTE");
        fallos.Fallos.Select(f => f.Accion).Should().Equal(
            "PERIODO_ACADEMICO_ACTIVADO",
            "BUS_PERIODO_ACADEMICO_ACTIVADO");
    }

    private static (
        ActivarPeriodoAcademicoCommandHandler Handler,
        UnitOfWorkFake UnitOfWork,
        PublicadorAuditoriaSpy Auditoria,
        PublicadorEventosSpy Eventos,
        RegistradorFallosSpy Fallos)
        CrearEscenario(params PeriodoAcademico[] semilla)
    {
        var repo = new PeriodoAcademicoRepositoryFake();
        repo.Sembrar(semilla);
        var uow = new UnitOfWorkFake();
        var auditoria = new PublicadorAuditoriaSpy();
        var eventos = new PublicadorEventosSpy();
        var fallos = new RegistradorFallosSpy();
        var handler = new ActivarPeriodoAcademicoCommandHandler(
            repo,
            uow,
            new UsuarioActualStub(_actorId),
            auditoria,
            eventos,
            fallos,
            new ActivarPeriodoAcademicoCommandValidator(),
            new RelojFijo(_fechaActivacionUtc));

        return (handler, uow, auditoria, eventos, fallos);
    }

    private static PeriodoAcademico CrearProgramado(Guid id, string codigo, int orden, DateOnly inicio, DateOnly fin)
        => PeriodoAcademico.Crear(id, codigo, $"Periodo {codigo}", orden, inicio, fin, _fechaBaseUtc, _actorId);

    private static PeriodoAcademico CrearVigente(Guid id, string codigo, int orden, DateOnly inicio, DateOnly fin)
    {
        var p = CrearProgramado(id, codigo, orden, inicio, fin);
        p.MarcarComoVigente(_fechaBaseUtc.AddDays(1), _actorId);
        return p;
    }

    private static PeriodoAcademico CrearFinalizado(Guid id, string codigo, int orden, DateOnly inicio, DateOnly fin)
    {
        var p = CrearVigente(id, codigo, orden, inicio, fin);
        p.MarcarComoFinalizado(_fechaBaseUtc.AddDays(100), _actorId);
        return p;
    }
}
