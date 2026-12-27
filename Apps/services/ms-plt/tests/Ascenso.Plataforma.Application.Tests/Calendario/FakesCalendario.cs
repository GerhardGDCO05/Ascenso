using Ascenso.Plataforma.Application.Auditoria.Eventos;
using Ascenso.Plataforma.Application.Auditoria.Interfaces;
using Ascenso.Plataforma.Application.Interfaces;
using Ascenso.Plataforma.Domain.Calendario.Agregados;
using Ascenso.Plataforma.Domain.Calendario.Enums;
using Ascenso.Plataforma.Domain.Calendario.Eventos;
using Ascenso.Plataforma.Domain.Identidad.Eventos;
using Ascenso.Plataforma.Domain.Interfaces;
using Ascenso.Plataforma.Domain.Mensajeria.Eventos;
using Ascenso.Plataforma.Domain.Rbac.Eventos;

namespace Ascenso.Plataforma.Application.Tests.Calendario;

internal sealed class RelojFijo : TimeProvider
{
    public static readonly DateTimeOffset InstantePorDefecto = new(2026, 1, 10, 12, 0, 0, TimeSpan.Zero);

    private DateTimeOffset _ahoraUtc;

    public RelojFijo(DateTimeOffset? instanteUtc = null)
    {
        _ahoraUtc = instanteUtc ?? InstantePorDefecto;
    }

    public override DateTimeOffset GetUtcNow() => _ahoraUtc;

    public void Fijar(DateTimeOffset instanteUtc) => _ahoraUtc = instanteUtc;
}

internal sealed class UsuarioActualStub : IUsuarioActual
{
    public UsuarioActualStub(Guid usuarioId)
    {
        UsuarioId = usuarioId;
    }

    public bool EstaAutenticado => UsuarioId != Guid.Empty;

    public Guid UsuarioId { get; }

    public IReadOnlyCollection<string> Roles => [];

    public IReadOnlyCollection<string> Permisos => [];

    public IReadOnlyCollection<Guid> ProgramaIds => [];

    public Guid? PostulanteId => null;
}

internal sealed class PeriodoAcademicoRepositoryFake : IPeriodoAcademicoRepository
{
    private readonly List<PeriodoAcademico> _periodos = [];

    public IReadOnlyList<PeriodoAcademico> Periodos => _periodos;

    public void Sembrar(params PeriodoAcademico[] periodos)
        => _periodos.AddRange(periodos);

    public Task<PeriodoAcademico?> ObtenerPorIdAsync(Guid periodoAcademicoId, CancellationToken ct = default)
        => Task.FromResult(_periodos.FirstOrDefault(p => p.Id == periodoAcademicoId));

    public Task<PeriodoAcademico?> ObtenerPorIdSoloLecturaAsync(Guid periodoAcademicoId, CancellationToken ct = default)
        => Task.FromResult(_periodos.FirstOrDefault(p => p.Id == periodoAcademicoId));

    public Task<PeriodoAcademico?> ObtenerActualAsync(CancellationToken ct = default)
        => Task.FromResult(_periodos.FirstOrDefault(p => p.EsActual));

    public Task<IReadOnlyList<PeriodoAcademico>> ListarAsync(EstadoPeriodo? estado = null, CancellationToken ct = default)
    {
        IEnumerable<PeriodoAcademico> consulta = _periodos;
        if (estado.HasValue)
        {
            consulta = consulta.Where(p => p.Estado == estado.Value);
        }

        IReadOnlyList<PeriodoAcademico> resultado = consulta
            .OrderBy(p => p.OrdenSecuencia)
            .ToArray();

        return Task.FromResult(resultado);
    }

    public Task<bool> ExisteCodigoAsync(
        string codigoNormalizado,
        Guid? excluirId = null,
        CancellationToken ct = default)
    {
        var existe = _periodos.Any(p =>
            string.Equals(p.Codigo, codigoNormalizado, StringComparison.Ordinal)
            && (!excluirId.HasValue || p.Id != excluirId.Value));
        return Task.FromResult(existe);
    }

    public Task<bool> ExisteOrdenSecuenciaAsync(
        int ordenSecuencia,
        Guid? excluirId = null,
        CancellationToken ct = default)
    {
        var existe = _periodos.Any(p =>
            p.OrdenSecuencia == ordenSecuencia
            && (!excluirId.HasValue || p.Id != excluirId.Value));
        return Task.FromResult(existe);
    }

    public Task AgregarAsync(PeriodoAcademico periodo, CancellationToken ct = default)
    {
        _periodos.Add(periodo);
        return Task.CompletedTask;
    }

    public void Eliminar(PeriodoAcademico periodo)
        => _periodos.Remove(periodo);
}

internal sealed class UnitOfWorkFake : IUnitOfWork
{
    public int Guardados { get; private set; }

    public int TransaccionesIniciadas { get; private set; }

    public Action<int>? AlGuardar { get; set; }

    public Task<int> GuardarCambiosAsync(CancellationToken cancellationToken = default)
    {
        Guardados++;
        AlGuardar?.Invoke(Guardados);
        return Task.FromResult(1);
    }

    public async Task EjecutarEnTransaccionAsync(
        Func<CancellationToken, Task> operacion,
        CancellationToken cancellationToken = default)
    {
        TransaccionesIniciadas++;
        await operacion(cancellationToken);
    }
}

internal sealed class VerificadorUsoStub : IVerificadorUsoPeriodoAcademico
{
    private readonly bool _enUso;

    public VerificadorUsoStub(bool enUso)
    {
        _enUso = enUso;
    }

    public Task<bool> TieneRegistrosAsociadosAsync(Guid periodoAcademicoId, CancellationToken ct = default)
        => Task.FromResult(_enUso);
}

internal sealed class PublicadorAuditoriaSpy : IPublicadorAuditoria
{
    public List<EventoAuditoriaPlataforma> Eventos { get; } = [];

    public Exception? ExcepcionASimular { get; set; }

    public Task PublicarEventoAsync(EventoAuditoriaPlataforma evento, CancellationToken cancellationToken = default)
    {
        if (ExcepcionASimular is not null)
        {
            throw ExcepcionASimular;
        }

        Eventos.Add(evento);
        return Task.CompletedTask;
    }
}

internal sealed class PublicadorEventosSpy : IPublicadorEventosPlataforma
{
    public List<PeriodoAcademicoCreadoEvento> Creados { get; } = [];

    public List<PeriodoAcademicoActualizadoEvento> Actualizados { get; } = [];

    public List<PeriodoAcademicoActivadoEvento> Activados { get; } = [];

    public Exception? ExcepcionASimular { get; set; }

    public Task PublicarRolPermisosActualizadoAsync(RolPermisosActualizadoEvento evento, CancellationToken ct = default)
        => Task.CompletedTask;

    public Task PublicarUsuarioInternoCreadoAsync(UsuarioInternoCreadoEvento evento, CancellationToken ct = default)
        => Task.CompletedTask;

    public Task PublicarUsuarioInternoRolesActualizadosAsync(
        UsuarioInternoRolesActualizadosEvento evento,
        CancellationToken ct = default)
        => Task.CompletedTask;

    public Task PublicarUsuarioInternoDesactivadoAsync(
        UsuarioInternoDesactivadoEvento evento,
        CancellationToken ct = default)
        => Task.CompletedTask;

    public Task PublicarUsuarioInternoActivadoAsync(
        UsuarioInternoActivadoEvento evento,
        CancellationToken ct = default)
        => Task.CompletedTask;

    public Task PublicarConsultaCreadaAsync(ConsultaCreadaEvento evento, CancellationToken ct = default)
        => Task.CompletedTask;

    public Task PublicarMensajeConsultaEnviadoAsync(MensajeConsultaEnviadoEvento evento, CancellationToken ct = default)
        => Task.CompletedTask;

    public Task PublicarConsultaCerradaAsync(ConsultaCerradaEvento evento, CancellationToken ct = default)
        => Task.CompletedTask;

    public Task PublicarPeriodoAcademicoCreadoAsync(
        PeriodoAcademicoCreadoEvento evento,
        CancellationToken ct = default)
    {
        if (ExcepcionASimular is not null)
        {
            throw ExcepcionASimular;
        }

        Creados.Add(evento);
        return Task.CompletedTask;
    }

    public Task PublicarPeriodoAcademicoActualizadoAsync(
        PeriodoAcademicoActualizadoEvento evento,
        CancellationToken ct = default)
    {
        if (ExcepcionASimular is not null)
        {
            throw ExcepcionASimular;
        }

        Actualizados.Add(evento);
        return Task.CompletedTask;
    }

    public Task PublicarPeriodoAcademicoActivadoAsync(
        PeriodoAcademicoActivadoEvento evento,
        CancellationToken ct = default)
    {
        if (ExcepcionASimular is not null)
        {
            throw ExcepcionASimular;
        }

        Activados.Add(evento);
        return Task.CompletedTask;
    }
}

internal sealed class RegistradorFallosSpy : IRegistradorFalloAuditoria
{
    public List<(string Accion, Guid EntidadId, Exception Excepcion)> Fallos { get; } = [];

    public void RegistrarErrorPublicacion(string accion, Guid entidadId, Exception excepcion)
        => Fallos.Add((accion, entidadId, excepcion));
}
