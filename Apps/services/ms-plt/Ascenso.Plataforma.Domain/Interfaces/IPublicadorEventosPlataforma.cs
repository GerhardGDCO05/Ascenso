using Ascenso.Plataforma.Domain.Calendario.Eventos;
using Ascenso.Plataforma.Domain.Identidad.Eventos;
using Ascenso.Plataforma.Domain.Mensajeria.Eventos;
using Ascenso.Plataforma.Domain.Rbac.Eventos;
using Ascenso.Plataforma.Domain.SeguridadOtp.Eventos;

namespace Ascenso.Plataforma.Domain.Interfaces;

/// <summary>
/// Puerto saliente para publicar eventos de integración de plataforma hacia el bus de mensajería.
/// </summary>
public interface IPublicadorEventosPlataforma
{
    Task PublicarRolPermisosActualizadoAsync(RolPermisosActualizadoEvento evento, CancellationToken ct = default);

    Task PublicarUsuarioInternoCreadoAsync(UsuarioInternoCreadoEvento evento, CancellationToken ct = default);

    Task PublicarUsuarioInternoRolesActualizadosAsync(
        UsuarioInternoRolesActualizadosEvento evento,
        CancellationToken ct = default);

    Task PublicarUsuarioInternoDesactivadoAsync(UsuarioInternoDesactivadoEvento evento, CancellationToken ct = default);

    Task PublicarUsuarioInternoActivadoAsync(UsuarioInternoActivadoEvento evento, CancellationToken ct = default);

    Task PublicarConsultaCreadaAsync(ConsultaCreadaEvento evento, CancellationToken ct = default);

    Task PublicarMensajeConsultaEnviadoAsync(MensajeConsultaEnviadoEvento evento, CancellationToken ct = default);

    Task PublicarConsultaCerradaAsync(ConsultaCerradaEvento evento, CancellationToken ct = default);

    Task PublicarPeriodoAcademicoCreadoAsync(PeriodoAcademicoCreadoEvento evento, CancellationToken ct = default);

    Task PublicarPeriodoAcademicoActualizadoAsync(
        PeriodoAcademicoActualizadoEvento evento,
        CancellationToken ct = default);

    Task PublicarPeriodoAcademicoActivadoAsync(
        PeriodoAcademicoActivadoEvento evento,
        CancellationToken ct = default);

    Task PublicarEventoSeguridadOtpAsync(
        EventoSeguridadOtpRegistrado evento,
        CancellationToken ct = default)
        => Task.CompletedTask;
}
