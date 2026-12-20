using Ascenso.Plataforma.Application.Calendario.Comandos.ActualizarPeriodoAcademico;
using Ascenso.Plataforma.Domain.Calendario.Agregados;
using Ascenso.Plataforma.Domain.Excepciones;
using FluentAssertions;

namespace Ascenso.Plataforma.Application.Tests.Calendario;

public sealed class ActualizarPeriodoAcademicoCommandHandlerTests
{
    private static readonly Guid _actorId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid _periodoId = Guid.Parse("01950000-0000-7000-8000-000000003801");
    private static readonly Guid _otroPeriodoId = Guid.Parse("01950000-0000-7000-8000-000000003802");

    [Fact]
    public async Task EjecutarAsync_EnProgramado_ActualizaTodosLosCamposYPublicaEventos()
    {
        var repo = new PeriodoAcademicoRepositoryFake();
        repo.Sembrar(CrearPeriodoProgramado());
        var uow = new UnitOfWorkFake();
        var auditoria = new PublicadorAuditoriaSpy();
        var bus = new PublicadorEventosSpy();
        var handler = CrearHandler(repo, uow, auditoria, bus, new RegistradorFallosSpy());

        var dto = await handler.EjecutarAsync(new ActualizarPeriodoAcademicoCommand(
            _periodoId,
            "2026-2",
            "Segundo Semestre Editado",
            2,
            new DateOnly(2026, 6, 20),
            new DateOnly(2026, 12, 15),
            null,
            Version: 1));

        dto.Codigo.Should().Be("2026-2");
        dto.OrdenSecuencia.Should().Be(2);
        dto.Version.Should().Be(2);
        uow.Guardados.Should().Be(1);
        auditoria.Eventos.Should().ContainSingle(e => e.Accion == "PERIODO_ACADEMICO_ACTUALIZADO");
        bus.Actualizados.Should().ContainSingle();
    }

    [Fact]
    public async Task EjecutarAsync_EnVigenteConMotivo_ExtiendeFechaFinYPublicaAntesYDespues()
    {
        var periodo = CrearPeriodoProgramado();
        periodo.MarcarComoVigente(RelojFijo.InstantePorDefecto.AddDays(1), _actorId);

        var repo = new PeriodoAcademicoRepositoryFake();
        repo.Sembrar(periodo);
        var uow = new UnitOfWorkFake();
        var bus = new PublicadorEventosSpy();
        var handler = CrearHandler(repo, uow, new PublicadorAuditoriaSpy(), bus, new RegistradorFallosSpy());

        var dto = await handler.EjecutarAsync(new ActualizarPeriodoAcademicoCommand(
            _periodoId,
            "2026-1",
            "Primer Semestre 2026",
            1,
            new DateOnly(2026, 1, 15),
            new DateOnly(2026, 8, 15),
            "Retraso de universidad aliada",
            Version: 2));

        dto.FechaFin.Should().Be(new DateOnly(2026, 8, 15));
        dto.MotivoUltimaExtension.Should().Be("Retraso de universidad aliada");
        dto.Version.Should().Be(3);
        bus.Actualizados.Single().EstadoAntes.FechaFin.Should().Be(new DateOnly(2026, 7, 15));
        bus.Actualizados.Single().EstadoDespues.FechaFin.Should().Be(new DateOnly(2026, 8, 15));
    }

    [Fact]
    public async Task EjecutarAsync_EnFinalizadoConVersionObsoleta_PriorizaPeriodoInmutable()
    {
        var periodo = CrearPeriodoProgramado();
        periodo.MarcarComoVigente(RelojFijo.InstantePorDefecto.AddDays(1), _actorId);
        periodo.MarcarComoFinalizado(RelojFijo.InstantePorDefecto.AddDays(180), _actorId);

        var repo = new PeriodoAcademicoRepositoryFake();
        repo.Sembrar(periodo);
        var uow = new UnitOfWorkFake();
        var handler = CrearHandler(repo, uow, new PublicadorAuditoriaSpy(), new PublicadorEventosSpy(), new RegistradorFallosSpy());

        var accion = () => handler.EjecutarAsync(new ActualizarPeriodoAcademicoCommand(
            _periodoId,
            "2026-X",
            "Intento ilegal",
            9,
            new DateOnly(2026, 1, 15),
            new DateOnly(2026, 8, 15),
            null,
            Version: 1));

        await accion.Should().ThrowAsync<PeriodoInmutableException>();
        uow.Guardados.Should().Be(0);
    }

    [Fact]
    public async Task EjecutarAsync_ConVersionDesactualizada_LanzaConflictoConcurrencia()
    {
        var periodo = CrearPeriodoProgramado();
        periodo.MarcarComoVigente(RelojFijo.InstantePorDefecto.AddDays(1), _actorId);

        var repo = new PeriodoAcademicoRepositoryFake();
        repo.Sembrar(periodo);
        var uow = new UnitOfWorkFake();
        var handler = CrearHandler(repo, uow, new PublicadorAuditoriaSpy(), new PublicadorEventosSpy(), new RegistradorFallosSpy());

        var accion = () => handler.EjecutarAsync(new ActualizarPeriodoAcademicoCommand(
            _periodoId,
            "2026-1",
            "Primer Semestre",
            1,
            new DateOnly(2026, 1, 15),
            new DateOnly(2026, 8, 15),
            "Motivo",
            Version: 1));

        (await accion.Should().ThrowAsync<ExcepcionConflictoConcurrencia>())
            .Which.Codigo.Should().Be(ExcepcionConflictoConcurrencia.CodigoError);
        uow.Guardados.Should().Be(0);
    }

    [Fact]
    public async Task EjecutarAsync_EnProgramadoConCodigoDeOtroPeriodo_LanzaCodigoPeriodoDuplicado()
    {
        var repo = new PeriodoAcademicoRepositoryFake();
        repo.Sembrar(CrearPeriodoProgramado());
        repo.Sembrar(PeriodoAcademico.Crear(
            _otroPeriodoId,
            "2026-2",
            "Segundo Semestre 2026",
            2,
            new DateOnly(2026, 6, 20),
            new DateOnly(2026, 12, 15),
            RelojFijo.InstantePorDefecto,
            _actorId));

        var handler = CrearHandler(repo, new UnitOfWorkFake(), new PublicadorAuditoriaSpy(), new PublicadorEventosSpy(), new RegistradorFallosSpy());

        var accion = () => handler.EjecutarAsync(new ActualizarPeriodoAcademicoCommand(
            _periodoId,
            "2026-2",
            "Cambio a duplicado",
            1,
            new DateOnly(2026, 1, 15),
            new DateOnly(2026, 7, 15),
            null,
            Version: 1));

        await accion.Should().ThrowAsync<CodigoPeriodoDuplicadoException>();
        repo.Periodos.Single(p => p.Id == _periodoId).Codigo.Should().Be("2026-1");
    }

    [Fact]
    public async Task EjecutarAsync_EnProgramadoConOrdenSecuenciaDeOtroPeriodo_LanzaOrdenSecuenciaDuplicadoSinMutar()
    {
        var repo = new PeriodoAcademicoRepositoryFake();
        repo.Sembrar(CrearPeriodoProgramado());
        repo.Sembrar(PeriodoAcademico.Crear(
            _otroPeriodoId,
            "2026-2",
            "Segundo Semestre 2026",
            2,
            new DateOnly(2026, 6, 20),
            new DateOnly(2026, 12, 15),
            RelojFijo.InstantePorDefecto,
            _actorId));

        var handler = CrearHandler(repo, new UnitOfWorkFake(), new PublicadorAuditoriaSpy(), new PublicadorEventosSpy(), new RegistradorFallosSpy());

        var accion = () => handler.EjecutarAsync(new ActualizarPeriodoAcademicoCommand(
            _periodoId,
            "2026-1",
            "Cambio a secuencia duplicada",
            2,
            new DateOnly(2026, 1, 15),
            new DateOnly(2026, 7, 15),
            null,
            Version: 1));

        await accion.Should().ThrowAsync<OrdenSecuenciaPeriodoDuplicadoException>();
        repo.Periodos.Single(p => p.Id == _periodoId).OrdenSecuencia.Should().Be(1);
    }

    [Fact]
    public async Task EjecutarAsync_EnProgramadoConservandoMismoCodigoYSecuencia_PermiteEditarNombreYFechas()
    {
        var repo = new PeriodoAcademicoRepositoryFake();
        repo.Sembrar(CrearPeriodoProgramado());
        var uow = new UnitOfWorkFake();
        var handler = CrearHandler(repo, uow, new PublicadorAuditoriaSpy(), new PublicadorEventosSpy(), new RegistradorFallosSpy());

        var dto = await handler.EjecutarAsync(new ActualizarPeriodoAcademicoCommand(
            _periodoId,
            "2026-1",
            "Nombre ajustado",
            1,
            new DateOnly(2026, 1, 20),
            new DateOnly(2026, 7, 25),
            null,
            Version: 1));

        dto.Codigo.Should().Be("2026-1");
        dto.Nombre.Should().Be("Nombre ajustado");
        dto.Version.Should().Be(2);
        uow.Guardados.Should().Be(1);
    }

    [Fact]
    public async Task EjecutarAsync_EnVigenteAlterandoCodigo_LanzaPeriodoInmutable()
    {
        var periodo = CrearPeriodoProgramado();
        periodo.MarcarComoVigente(RelojFijo.InstantePorDefecto.AddDays(1), _actorId);

        var repo = new PeriodoAcademicoRepositoryFake();
        repo.Sembrar(periodo);
        var handler = CrearHandler(repo, new UnitOfWorkFake(), new PublicadorAuditoriaSpy(), new PublicadorEventosSpy(), new RegistradorFallosSpy());

        var accion = () => handler.EjecutarAsync(new ActualizarPeriodoAcademicoCommand(
            _periodoId,
            "2026-X",
            "Primer Semestre 2026",
            1,
            new DateOnly(2026, 1, 15),
            new DateOnly(2026, 8, 15),
            "Motivo",
            Version: 2));

        await accion.Should().ThrowAsync<PeriodoInmutableException>();
    }

    [Fact]
    public async Task EjecutarAsync_EnVigenteSinMotivo_LanzaMotivoExtensionPeriodoRequerido()
    {
        var periodo = CrearPeriodoProgramado();
        periodo.MarcarComoVigente(RelojFijo.InstantePorDefecto.AddDays(1), _actorId);

        var repo = new PeriodoAcademicoRepositoryFake();
        repo.Sembrar(periodo);
        var handler = CrearHandler(repo, new UnitOfWorkFake(), new PublicadorAuditoriaSpy(), new PublicadorEventosSpy(), new RegistradorFallosSpy());

        var accion = () => handler.EjecutarAsync(new ActualizarPeriodoAcademicoCommand(
            _periodoId,
            "2026-1",
            "Primer Semestre 2026",
            1,
            new DateOnly(2026, 1, 15),
            new DateOnly(2026, 8, 15),
            "   ",
            Version: 2));

        await accion.Should().ThrowAsync<MotivoExtensionPeriodoRequeridoException>();
    }

    [Fact]
    public async Task EjecutarAsync_ConPeriodoInexistente_LanzaPeriodoAcademicoNoEncontrado()
    {
        var handler = CrearHandler(
            new PeriodoAcademicoRepositoryFake(),
            new UnitOfWorkFake(),
            new PublicadorAuditoriaSpy(),
            new PublicadorEventosSpy(),
            new RegistradorFallosSpy());

        var accion = () => handler.EjecutarAsync(new ActualizarPeriodoAcademicoCommand(
            _periodoId,
            "2026-1",
            "No existe",
            1,
            new DateOnly(2026, 1, 15),
            new DateOnly(2026, 7, 15),
            null,
            Version: 1));

        await accion.Should().ThrowAsync<PeriodoAcademicoNoEncontradoException>();
    }

    [Fact]
    public async Task EjecutarAsync_SiFallaAuditoriaYBusPostCommit_MantieneActualizacionYRegistraFallos()
    {
        var repo = new PeriodoAcademicoRepositoryFake();
        repo.Sembrar(CrearPeriodoProgramado());
        var uow = new UnitOfWorkFake();
        var auditoria = new PublicadorAuditoriaSpy { ExcepcionASimular = new InvalidOperationException("AUD error") };
        var bus = new PublicadorEventosSpy { ExcepcionASimular = new InvalidOperationException("Bus error") };
        var fallos = new RegistradorFallosSpy();
        var handler = CrearHandler(repo, uow, auditoria, bus, fallos);

        var dto = await handler.EjecutarAsync(new ActualizarPeriodoAcademicoCommand(
            _periodoId,
            "2026-1",
            "Renombrado",
            1,
            new DateOnly(2026, 1, 15),
            new DateOnly(2026, 7, 20),
            null,
            Version: 1));

        dto.Nombre.Should().Be("Renombrado");
        uow.Guardados.Should().Be(1);
        fallos.Fallos.Should().HaveCount(2);
    }

    private static PeriodoAcademico CrearPeriodoProgramado()
        => PeriodoAcademico.Crear(
            _periodoId,
            "2026-1",
            "Primer Semestre 2026",
            1,
            new DateOnly(2026, 1, 15),
            new DateOnly(2026, 7, 15),
            RelojFijo.InstantePorDefecto,
            _actorId);

    private static ActualizarPeriodoAcademicoCommandHandler CrearHandler(
        PeriodoAcademicoRepositoryFake repo,
        UnitOfWorkFake uow,
        PublicadorAuditoriaSpy auditoria,
        PublicadorEventosSpy bus,
        RegistradorFallosSpy fallos)
        => new(
            repo,
            uow,
            new UsuarioActualStub(_actorId),
            auditoria,
            bus,
            fallos,
            new ActualizarPeriodoAcademicoCommandValidator(),
            new RelojFijo(RelojFijo.InstantePorDefecto.AddDays(5)));
}
