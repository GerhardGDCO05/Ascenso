using Ascenso.Plataforma.Application.Calendario.Comandos.EliminarPeriodoAcademico;
using Ascenso.Plataforma.Domain.Calendario.Agregados;
using Ascenso.Plataforma.Domain.Excepciones;
using FluentAssertions;

namespace Ascenso.Plataforma.Application.Tests.Calendario;

public sealed class EliminarPeriodoAcademicoCommandHandlerTests
{
    private static readonly Guid _actorId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid _periodoId = Guid.Parse("01950000-0000-7000-8000-000000003801");

    [Fact]
    public async Task EjecutarAsync_ConProgramadoSinUso_EliminaYRegistraAuditoria()
    {
        var repo = new PeriodoAcademicoRepositoryFake();
        repo.Sembrar(CrearPeriodoProgramado());
        var uow = new UnitOfWorkFake();
        var auditoria = new PublicadorAuditoriaSpy();
        var handler = new EliminarPeriodoAcademicoCommandHandler(
            repo,
            new VerificadorUsoStub(enUso: false),
            uow,
            new UsuarioActualStub(_actorId),
            auditoria,
            new RegistradorFallosSpy(),
            new RelojFijo());

        await handler.EjecutarAsync(new EliminarPeriodoAcademicoCommand(_periodoId));

        repo.Periodos.Should().BeEmpty();
        uow.Guardados.Should().Be(1);
        auditoria.Eventos.Should().ContainSingle(e => e.Accion == "PERIODO_ACADEMICO_ELIMINADO");
    }

    [Fact]
    public async Task EjecutarAsync_ConProgramadoEnUsoExterno_RechazaConPeriodoEnUso()
    {
        var repo = new PeriodoAcademicoRepositoryFake();
        repo.Sembrar(CrearPeriodoProgramado());
        var uow = new UnitOfWorkFake();
        var handler = new EliminarPeriodoAcademicoCommandHandler(
            repo,
            new VerificadorUsoStub(enUso: true),
            uow,
            new UsuarioActualStub(_actorId),
            new PublicadorAuditoriaSpy(),
            new RegistradorFallosSpy(),
            new RelojFijo());

        var accion = () => handler.EjecutarAsync(new EliminarPeriodoAcademicoCommand(_periodoId));

        await accion.Should().ThrowAsync<PeriodoEnUsoException>();
        repo.Periodos.Should().ContainSingle();
        uow.Guardados.Should().Be(0);
    }

    [Fact]
    public async Task EjecutarAsync_ConVigente_RechazaConPeriodoEnUso()
    {
        var periodo = CrearPeriodoProgramado();
        periodo.MarcarComoVigente(RelojFijo.InstantePorDefecto.AddDays(1), _actorId);

        var repo = new PeriodoAcademicoRepositoryFake();
        repo.Sembrar(periodo);
        var uow = new UnitOfWorkFake();
        var handler = new EliminarPeriodoAcademicoCommandHandler(
            repo,
            new VerificadorUsoStub(enUso: false),
            uow,
            new UsuarioActualStub(_actorId),
            new PublicadorAuditoriaSpy(),
            new RegistradorFallosSpy(),
            new RelojFijo());

        var accion = () => handler.EjecutarAsync(new EliminarPeriodoAcademicoCommand(_periodoId));

        await accion.Should().ThrowAsync<PeriodoEnUsoException>();
        repo.Periodos.Should().ContainSingle();
        uow.Guardados.Should().Be(0);
    }

    [Fact]
    public async Task EjecutarAsync_ConFinalizado_RechazaConPeriodoEnUso()
    {
        var periodo = CrearPeriodoProgramado();
        periodo.MarcarComoVigente(RelojFijo.InstantePorDefecto.AddDays(1), _actorId);
        periodo.MarcarComoFinalizado(RelojFijo.InstantePorDefecto.AddDays(180), _actorId);

        var repo = new PeriodoAcademicoRepositoryFake();
        repo.Sembrar(periodo);
        var uow = new UnitOfWorkFake();
        var handler = new EliminarPeriodoAcademicoCommandHandler(
            repo,
            new VerificadorUsoStub(enUso: false),
            uow,
            new UsuarioActualStub(_actorId),
            new PublicadorAuditoriaSpy(),
            new RegistradorFallosSpy(),
            new RelojFijo());

        var accion = () => handler.EjecutarAsync(new EliminarPeriodoAcademicoCommand(_periodoId));

        await accion.Should().ThrowAsync<PeriodoEnUsoException>();
        repo.Periodos.Should().ContainSingle();
        uow.Guardados.Should().Be(0);
    }

    [Fact]
    public async Task EjecutarAsync_SiFallaAuditoriaPostCommit_MantieneEliminacionYRegistraFallo()
    {
        var repo = new PeriodoAcademicoRepositoryFake();
        repo.Sembrar(CrearPeriodoProgramado());
        var uow = new UnitOfWorkFake();
        var auditoria = new PublicadorAuditoriaSpy { ExcepcionASimular = new InvalidOperationException("AUD error") };
        var fallos = new RegistradorFallosSpy();
        var handler = new EliminarPeriodoAcademicoCommandHandler(
            repo,
            new VerificadorUsoStub(enUso: false),
            uow,
            new UsuarioActualStub(_actorId),
            auditoria,
            fallos,
            new RelojFijo());

        await handler.EjecutarAsync(new EliminarPeriodoAcademicoCommand(_periodoId));

        repo.Periodos.Should().BeEmpty();
        uow.Guardados.Should().Be(1);
        fallos.Fallos.Should().ContainSingle();
    }

    [Fact]
    public async Task EjecutarAsync_ConInexistente_RechazaConPeriodoAcademicoNoEncontrado()
    {
        var handler = new EliminarPeriodoAcademicoCommandHandler(
            new PeriodoAcademicoRepositoryFake(),
            new VerificadorUsoStub(enUso: false),
            new UnitOfWorkFake(),
            new UsuarioActualStub(_actorId),
            new PublicadorAuditoriaSpy(),
            new RegistradorFallosSpy(),
            new RelojFijo());

        var accion = () => handler.EjecutarAsync(new EliminarPeriodoAcademicoCommand(_periodoId));

        await accion.Should().ThrowAsync<PeriodoAcademicoNoEncontradoException>();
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
}
