using Ascenso.Plataforma.Application.Calendario.Comandos.ActivarPeriodoAcademico;
using Ascenso.Plataforma.Application.Calendario.Comandos.ActualizarPeriodoAcademico;
using Ascenso.Plataforma.Application.Calendario.Comandos.CrearPeriodoAcademico;
using Ascenso.Plataforma.Application.Calendario.Comandos.EliminarPeriodoAcademico;
using Ascenso.Plataforma.Application.Calendario.Consultas.ListarPeriodosAcademicos;
using Ascenso.Plataforma.Application.Calendario.Consultas.ObtenerEstadoActivacionCalendario;
using Ascenso.Plataforma.Application.Calendario.Consultas.ObtenerPeriodoAcademicoActual;
using Ascenso.Plataforma.Application.Calendario.Consultas.ObtenerPeriodoAcademicoPorId;
using Ascenso.Plataforma.Application.Comunicaciones.Comandos.ConfigurarRecordatoriosComite;
using Ascenso.Plataforma.Application.Comunicaciones.Comandos.EnviarRecordatoriosPlazosBecario;
using Ascenso.Plataforma.Application.Comunicaciones.Comandos.EnviarRecordatoriosPreventivos;
using Ascenso.Plataforma.Application.Comunicaciones.Comandos.MarcarNotificacionLeida;
using Ascenso.Plataforma.Application.Comunicaciones.Comandos.MarcarPlazoComiteCumplido;
using Ascenso.Plataforma.Application.Comunicaciones.Comandos.NotificarAsignacionEvaluadores;
using Ascenso.Plataforma.Application.Comunicaciones.Comandos.ProcesarAlertaReporteAcademicoTardio;
using Ascenso.Plataforma.Application.Comunicaciones.Comandos.ProcesarConsecuenciaPermanenciaAplicada;
using Ascenso.Plataforma.Application.Comunicaciones.Comandos.ProcesarEvaluacionPermanenciaRegistrada;
using Ascenso.Plataforma.Application.Comunicaciones.Comandos.ProcesarHitosPostulante;
using Ascenso.Plataforma.Application.Comunicaciones.Comandos.ProcesarReporteAcademicoEntregado;
using Ascenso.Plataforma.Application.Comunicaciones.Consultas.ListarMisNotificaciones;
using Ascenso.Plataforma.Application.Comunicaciones.Consultas.ObtenerConfiguracionRecordatoriosComite;
using Ascenso.Plataforma.Application.Comunicaciones.Opciones;
using Ascenso.Plataforma.Application.Comunicaciones.Servicios;
using Ascenso.Plataforma.Application.Identidad.Comandos.ActivarUsuarioInterno;
using Ascenso.Plataforma.Application.Identidad.Comandos.ActualizarAsignacionesUsuario;
using Ascenso.Plataforma.Application.Identidad.Comandos.DesactivarUsuarioInterno;
using Ascenso.Plataforma.Application.Identidad.Comandos.ProcesarBecaActivada;
using Ascenso.Plataforma.Application.Identidad.Comandos.RegistrarUsuarioInterno;
using Ascenso.Plataforma.Application.Identidad.Consultas.ListarUsuariosInternos;
using Ascenso.Plataforma.Application.Identidad.Consultas.ObtenerUsuarioInterno;
using Ascenso.Plataforma.Application.Mensajeria.Comandos.CerrarConsulta;
using Ascenso.Plataforma.Application.Mensajeria.Comandos.CrearConsulta;
using Ascenso.Plataforma.Application.Mensajeria.Comandos.EnviarMensajeConsulta;
using Ascenso.Plataforma.Application.Mensajeria.Comandos.ResponderConsultaEquipo;
using Ascenso.Plataforma.Application.Mensajeria.Consultas.ListarBandejaConsultasEquipo;
using Ascenso.Plataforma.Application.Mensajeria.Consultas.ListarMisConsultas;
using Ascenso.Plataforma.Application.Mensajeria.Consultas.ObtenerConsulta;
using Ascenso.Plataforma.Application.Mensajeria.Consultas.ObtenerConsultaEquipo;
using Ascenso.Plataforma.Application.Mensajeria.Consultas.SincronizarMensajesConsulta;
using Ascenso.Plataforma.Application.Mensajeria.Opciones;
using Ascenso.Plataforma.Application.Rbac.Comandos.ActualizarRol;
using Ascenso.Plataforma.Application.Rbac.Comandos.CrearRol;
using Ascenso.Plataforma.Application.Rbac.Comandos.EliminarRol;
using Ascenso.Plataforma.Application.Rbac.Consultas.ListarPermisos;
using Ascenso.Plataforma.Application.Rbac.Consultas.ListarRoles;
using Ascenso.Plataforma.Application.Rbac.Consultas.ObtenerRol;
using Ascenso.Plataforma.Application.SeguridadOtp.Comandos.ConsumirOtp;
using Ascenso.Plataforma.Application.SeguridadOtp.Comandos.SolicitarOtp;
using Ascenso.Plataforma.Application.SeguridadOtp.Consultas.ObtenerConsumoOtp;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Ascenso.Plataforma.Application;

public static class DependencyInjection
{
    public static IServiceCollection AgregarAplicacionPlataforma(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);
        services.TryAddSingleton(TimeProvider.System);

        services.AddScoped<ListarPermisosQueryHandler>();
        services.AddScoped<ListarRolesQueryHandler>();
        services.AddScoped<ObtenerRolQueryHandler>();
        services.AddScoped<CrearRolCommandHandler>();
        services.AddScoped<ActualizarRolCommandHandler>();
        services.AddScoped<EliminarRolCommandHandler>();

        services.AddScoped<ListarUsuariosInternosQueryHandler>();
        services.AddScoped<ObtenerUsuarioInternoQueryHandler>();
        services.AddScoped<RegistrarUsuarioInternoCommandHandler>();
        services.AddScoped<ActualizarAsignacionesUsuarioCommandHandler>();
        services.AddScoped<DesactivarUsuarioInternoCommandHandler>();
        services.AddScoped<ActivarUsuarioInternoCommandHandler>();
        services.AddScoped<ProcesarBecaActivadaCommandHandler>();

        services.TryAddSingleton(new OpcionesComunicaciones());
        services.TryAddSingleton<ConstructorMensajeComite>();
        services.AddScoped<NotificarAsignacionEvaluadoresCommandHandler>();
        services.AddScoped<MarcarPlazoComiteCumplidoCommandHandler>();
        services.AddScoped<EnviarRecordatoriosPreventivosCommandHandler>();
        services.AddScoped<ConfigurarRecordatoriosComiteCommandHandler>();
        services.AddScoped<ObtenerConfiguracionRecordatoriosComiteQueryHandler>();
        services.AddScoped<ListarMisNotificacionesQueryHandler>();
        services.AddScoped<MarcarNotificacionLeidaCommandHandler>();
        services.AddScoped<ProcesarReporteAcademicoEntregadoCommandHandler>();
        services.AddScoped<ProcesarAlertaReporteAcademicoTardioCommandHandler>();
        services.AddScoped<ProcesarEvaluacionPermanenciaRegistradaCommandHandler>();
        services.AddScoped<ProcesarConsecuenciaPermanenciaAplicadaCommandHandler>();
        services.AddScoped<ProcesarHitosPostulanteCommandHandler>();
        services.AddScoped<EnviarRecordatoriosPlazosBecarioCommandHandler>();

        services.TryAddSingleton(new OpcionesMensajeriaConsultas());
        services.AddScoped<CrearConsultaCommandHandler>();
        services.AddScoped<EnviarMensajeConsultaCommandHandler>();
        services.AddScoped<ListarMisConsultasQueryHandler>();
        services.AddScoped<ObtenerConsultaQueryHandler>();
        services.AddScoped<SincronizarMensajesConsultaQueryHandler>();
        services.AddScoped<ListarBandejaConsultasEquipoQueryHandler>();
        services.AddScoped<ObtenerConsultaEquipoQueryHandler>();
        services.AddScoped<ResponderConsultaEquipoCommandHandler>();
        services.AddScoped<CerrarConsultaCommandHandler>();

        services.AddScoped<CrearPeriodoAcademicoCommandHandler>();
        services.AddScoped<ActualizarPeriodoAcademicoCommandHandler>();
        services.AddScoped<ActivarPeriodoAcademicoCommandHandler>();
        services.AddScoped<EliminarPeriodoAcademicoCommandHandler>();
        services.AddScoped<ListarPeriodosAcademicosQueryHandler>();
        services.AddScoped<ObtenerEstadoActivacionCalendarioQueryHandler>();
        services.AddScoped<ObtenerPeriodoAcademicoPorIdQueryHandler>();
        services.AddScoped<ObtenerPeriodoAcademicoActualQueryHandler>();

        services.AddScoped<SolicitarOtpCommandHandler>();
        services.AddScoped<ConsumirOtpCommandHandler>();
        services.AddScoped<ObtenerConsumoOtpQueryHandler>();

        return services;
    }
}
