using Ascenso.Plataforma.Application.Calendario.Comandos.CrearPeriodoAcademico;
using Ascenso.Plataforma.Domain.Calendario.Agregados;
using Ascenso.Plataforma.Domain.Excepciones;
using FluentAssertions;
using FluentValidation;

namespace Ascenso.Plataforma.Application.Tests.Calendario;

public sealed class CrearPeriodoAcademicoCommandHandlerTests
{
    private static readonly Guid _actorId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid _existenteId = Guid.Parse("01950000-0000-7000-8000-000000003801");

    [Fact]
    public async Task EjecutarAsync_ConSolapamientoDeFechas_CreaPeriodoProgramadoYPublicaEventos()
    {
        var repo = new PeriodoAcademicoRepositoryFake();
        var existente = PeriodoAcademico.Crear(
            _existenteId,
            "2026-1",
            "Primer Semestre 2026",
            1,
            new DateOnly(2026, 1, 15),
            new DateOnly(2026, 7, 15),
            RelojFijo.InstantePorDefecto,
            _actorId);
        repo.Sembrar(existente);

        var uow = new UnitOfWorkFake();
        var auditoria = new PublicadorAuditoriaSpy();
        var bus = new PublicadorEventosSpy();
        var fallos = new RegistradorFallosSpy();
        var handler = CrearHandler(repo, uow, auditoria, bus, fallos);

        var dto = await handler.EjecutarAsync(new CrearPeriodoAcademicoCommand(
            "  2026-2 ",
            "  Segundo Semestre 2026  ",
            2,
            new DateOnly(2026, 6, 20),
            new DateOnly(2026, 12, 15)));

        dto.Codigo.Should().Be("2026-2");
        dto.Nombre.Should().Be("Segundo Semestre 2026");
        dto.OrdenSecuencia.Should().Be(2);
        dto.FechaInicio.Should().Be(new DateOnly(2026, 6, 20));
        dto.FechaFin.Should().Be(new DateOnly(2026, 12, 15));
        dto.Estado.Should().Be("PROGRAMADO");
        dto.EsActual.Should().BeFalse();
        dto.Version.Should().Be(1);
        dto.FechaCreacionUtc.Should().Be(RelojFijo.InstantePorDefecto);

        uow.Guardados.Should().Be(1);
        repo.Periodos.Should().HaveCount(2);
        auditoria.Eventos.Should().ContainSingle(e => e.Accion == "PERIODO_ACADEMICO_CREADO");
        bus.Creados.Should().ContainSingle(e => e.Codigo == "2026-2");
        fallos.Fallos.Should().BeEmpty();
    }

    [Fact]
    public async Task EjecutarAsync_ConCodigoDuplicadoConDistintaCapitalizacion_LanzaCodigoPeriodoDuplicado()
    {
        var repo = new PeriodoAcademicoRepositoryFake();
        repo.Sembrar(PeriodoAcademico.Crear(
            _existenteId,
            "2026-I",
            "Primer Semestre",
            1,
            new DateOnly(2026, 1, 15),
            new DateOnly(2026, 7, 15),
            RelojFijo.InstantePorDefecto,
            _actorId));

        var uow = new UnitOfWorkFake();
        var bus = new PublicadorEventosSpy();
        var handler = CrearHandler(repo, uow, new PublicadorAuditoriaSpy(), bus, new RegistradorFallosSpy());

        var accion = () => handler.EjecutarAsync(new CrearPeriodoAcademicoCommand(
            "  2026-i  ",
            "Duplicado",
            2,
            new DateOnly(2026, 8, 1),
            new DateOnly(2026, 12, 15)));

        await accion.Should().ThrowAsync<CodigoPeriodoDuplicadoException>();
        uow.Guardados.Should().Be(0);
        bus.Creados.Should().BeEmpty();
    }

    [Fact]
    public async Task EjecutarAsync_ConOrdenSecuenciaDuplicado_LanzaOrdenSecuenciaPeriodoDuplicado()
    {
        var repo = new PeriodoAcademicoRepositoryFake();
        repo.Sembrar(PeriodoAcademico.Crear(
            _existenteId,
            "2026-1",
            "Primer Semestre",
            1,
            new DateOnly(2026, 1, 15),
            new DateOnly(2026, 7, 15),
            RelojFijo.InstantePorDefecto,
            _actorId));

        var uow = new UnitOfWorkFake();
        var handler = CrearHandler(repo, uow, new PublicadorAuditoriaSpy(), new PublicadorEventosSpy(), new RegistradorFallosSpy());

        var accion = () => handler.EjecutarAsync(new CrearPeriodoAcademicoCommand(
            "2026-2",
            "Segundo Semestre",
            1,
            new DateOnly(2026, 8, 1),
            new DateOnly(2026, 12, 15)));

        await accion.Should().ThrowAsync<OrdenSecuenciaPeriodoDuplicadoException>();
        uow.Guardados.Should().Be(0);
    }

    [Fact]
    public async Task EjecutarAsync_ConFechaInicioIgualAFechaFin_LanzaRangoFechasPeriodoInvalido()
    {
        var repo = new PeriodoAcademicoRepositoryFake();
        var uow = new UnitOfWorkFake();
        var handler = CrearHandler(repo, uow, new PublicadorAuditoriaSpy(), new PublicadorEventosSpy(), new RegistradorFallosSpy());

        var accion = () => handler.EjecutarAsync(new CrearPeriodoAcademicoCommand(
            "2026-1",
            "Rango inválido",
            1,
            new DateOnly(2026, 5, 1),
            new DateOnly(2026, 5, 1)));

        await accion.Should().ThrowAsync<RangoFechasPeriodoInvalidoException>();
        uow.Guardados.Should().Be(0);
    }

    [Fact]
    public async Task EjecutarAsync_ConOrdenSecuenciaCero_LanzaValidationException()
    {
        var handler = CrearHandler(
            new PeriodoAcademicoRepositoryFake(),
            new UnitOfWorkFake(),
            new PublicadorAuditoriaSpy(),
            new PublicadorEventosSpy(),
            new RegistradorFallosSpy());

        var accion = () => handler.EjecutarAsync(new CrearPeriodoAcademicoCommand(
            "2026-1",
            "Secuencia inválida",
            0,
            new DateOnly(2026, 1, 15),
            new DateOnly(2026, 7, 15)));

        await accion.Should().ThrowAsync<ValidationException>();
    }

    [Fact]
    public async Task EjecutarAsync_SiFallaPublicacionPostCommit_MantienePersistenciaYRegistraFallos()
    {
        var repo = new PeriodoAcademicoRepositoryFake();
        var uow = new UnitOfWorkFake();
        var auditoria = new PublicadorAuditoriaSpy { ExcepcionASimular = new InvalidOperationException("AUD caída") };
        var bus = new PublicadorEventosSpy { ExcepcionASimular = new InvalidOperationException("Broker caído") };
        var fallos = new RegistradorFallosSpy();
        var handler = CrearHandler(repo, uow, auditoria, bus, fallos);

        var dto = await handler.EjecutarAsync(new CrearPeriodoAcademicoCommand(
            "2026-1",
            "Primer Semestre 2026",
            1,
            new DateOnly(2026, 1, 15),
            new DateOnly(2026, 7, 15)));

        dto.Codigo.Should().Be("2026-1");
        uow.Guardados.Should().Be(1);
        fallos.Fallos.Should().HaveCount(2);
    }

    private static CrearPeriodoAcademicoCommandHandler CrearHandler(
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
            new CrearPeriodoAcademicoCommandValidator(),
            new RelojFijo());
}
