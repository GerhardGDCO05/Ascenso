using Ascenso.Plataforma.Domain.Calendario.Eventos;
using Ascenso.Plataforma.Domain.Identidad.Eventos;
using Ascenso.Plataforma.Domain.Interfaces;
using Ascenso.Plataforma.Domain.Mensajeria.Eventos;
using Ascenso.Plataforma.Domain.Rbac.Eventos;
using Ascenso.Plataforma.Domain.SeguridadOtp.Eventos;

namespace Ascenso.Plataforma.Infrastructure.Adapters.Mensajeria;

/// <summary>
/// Implementación nula utilizada cuando el bus de mensajería está deshabilitado en el entorno.
/// </summary>
internal sealed class PublicadorEventosPlataformaSinOperacion : IPublicadorEventosPlataforma
{
    public Task PublicarRolPermisosActualizadoAsync(
        RolPermisosActualizadoEvento evento,
        CancellationToken ct = default)
        => Task.CompletedTask;

    public Task PublicarUsuarioInternoCreadoAsync(
        UsuarioInternoCreadoEvento evento,
        CancellationToken ct = default)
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

    public Task PublicarConsultaCreadaAsync(
        ConsultaCreadaEvento evento,
        CancellationToken ct = default)
        => Task.CompletedTask;

    public Task PublicarMensajeConsultaEnviadoAsync(
        MensajeConsultaEnviadoEvento evento,
        CancellationToken ct = default)
        => Task.CompletedTask;

    public Task PublicarConsultaCerradaAsync(
        ConsultaCerradaEvento evento,
        CancellationToken ct = default)
        => Task.CompletedTask;

    public Task PublicarPeriodoAcademicoCreadoAsync(
        PeriodoAcademicoCreadoEvento evento,
        CancellationToken ct = default)
        => Task.CompletedTask;

    public Task PublicarPeriodoAcademicoActualizadoAsync(
        PeriodoAcademicoActualizadoEvento evento,
        CancellationToken ct = default)
        => Task.CompletedTask;

    public Task PublicarPeriodoAcademicoActivadoAsync(
        PeriodoAcademicoActivadoEvento evento,
        CancellationToken ct = default)
        => Task.CompletedTask;

    public Task PublicarEventoSeguridadOtpAsync(
        EventoSeguridadOtpRegistrado evento,
        CancellationToken ct = default)
        => Task.CompletedTask;
}
