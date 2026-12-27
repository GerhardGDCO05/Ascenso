using Ascenso.Programas.Application.Convocatorias;
using Ascenso.Programas.Application.Convocatorias.Abstracciones;
using Ascenso.Programas.Application.Convocatorias.Comandos.AgregarDocumentoRequerido;
using Ascenso.Programas.Application.Convocatorias.Comandos.CancelarConvocatoria;
using Ascenso.Programas.Application.Convocatorias.Comandos.CerrarConvocatoriaManual;
using Ascenso.Programas.Application.Convocatorias.Comandos.CerrarConvocatoriasVencidas;
using Ascenso.Programas.Application.Convocatorias.Comandos.CrearConvocatoriaBorrador;
using Ascenso.Programas.Application.Convocatorias.Comandos.EditarConvocatoriaBorrador;
using Ascenso.Programas.Application.Convocatorias.Comandos.EditarDocumentoRequerido;
using Ascenso.Programas.Application.Convocatorias.Comandos.EliminarDocumentoRequerido;
using Ascenso.Programas.Application.Convocatorias.Comandos.PublicarConvocatoria;
using Ascenso.Programas.Application.Convocatorias.Consultas.ConsultarConvocatorias;
using Ascenso.Programas.Application.Convocatorias.Consultas.ConsultarConvocatoriasAbiertas;
using Ascenso.Programas.Application.Convocatorias.Consultas.ConsultarDocumentosRequeridos;
using Ascenso.Programas.Application.Convocatorias.Consultas.ObtenerConvocatoriaPorId;
using Ascenso.Programas.Application.Convocatorias.Servicios;
using Ascenso.Programas.Application.Donantes.Comandos.ActualizarContactoDonante;
using Ascenso.Programas.Application.Donantes.Comandos.DesactivarDonante;
using Ascenso.Programas.Application.Donantes.Comandos.ReactivarDonante;
using Ascenso.Programas.Application.Donantes.Comandos.RegistrarAporteDonante;
using Ascenso.Programas.Application.Donantes.Comandos.RegistrarDonante;
using Ascenso.Programas.Application.Donantes.Consultas.ConsultarDonantes;
using Ascenso.Programas.Application.Donantes.Consultas.ConsultarHistorialAportes;
using Ascenso.Programas.Application.Donantes.Consultas.ObtenerDonantePorId;
using Ascenso.Programas.Application.Programas.Comandos.ActivarReservaInterna;
using Ascenso.Programas.Application.Programas.Comandos.AsignarPresupuestoDonantes;
using Ascenso.Programas.Application.Programas.Comandos.CerrarPeriodoPrograma;
using Ascenso.Programas.Application.Programas.Comandos.ConfigurarCalendarioAcademico;
using Ascenso.Programas.Application.Programas.Comandos.ConfigurarCriteriosElegibilidad;
using Ascenso.Programas.Application.Programas.Comandos.ConfigurarPlanDesembolsos;
using Ascenso.Programas.Application.Programas.Comandos.ConfirmarReservaInterna;
using Ascenso.Programas.Application.Programas.Comandos.ConfirmarReservaPresupuesto;
using Ascenso.Programas.Application.Programas.Comandos.CrearProgramaBeca;
using Ascenso.Programas.Application.Programas.Comandos.ExpirarReservasPendientes;
using Ascenso.Programas.Application.Programas.Comandos.LiberarCupoOcupadoInterno;
using Ascenso.Programas.Application.Programas.Comandos.LiberarReservaInterna;
using Ascenso.Programas.Application.Programas.Comandos.LiberarReservaPresupuesto;
using Ascenso.Programas.Application.Programas.Comandos.ReajustarPresupuestoDonante;
using Ascenso.Programas.Application.Programas.Comandos.RegistrarMovimientoPresupuestoInterno;
using Ascenso.Programas.Application.Programas.Comandos.ReservarPresupuestoInterno;
using Ascenso.Programas.Application.Programas.Comandos.ReservarPresupuestoPrograma;
using Ascenso.Programas.Application.Programas.Consultas.ConsultarMovimientosPresupuestarios;
using Ascenso.Programas.Application.Programas.Consultas.ConsultarProgramas;
using Ascenso.Programas.Application.Programas.Consultas.ObtenerBalancePrograma;
using Ascenso.Programas.Application.Programas.Consultas.ObtenerCalendarioAcademicoInterno;
using Ascenso.Programas.Application.Programas.Consultas.ObtenerCondicionesProgramaInterno;
using Ascenso.Programas.Application.Programas.Consultas.ObtenerDisponibilidadProgramaInterno;
using Ascenso.Programas.Application.Programas.Consultas.ObtenerDisponibilidadRenovacionInterna;
using Ascenso.Programas.Application.Programas.Consultas.ObtenerMovimientoPresupuestoPorClave;
using Ascenso.Programas.Application.Programas.Consultas.ObtenerPeriodoSiguienteRenovacionInterno;
using Ascenso.Programas.Application.Programas.Consultas.ObtenerPlanDesembolsosInterno;
using Ascenso.Programas.Application.Programas.Consultas.ObtenerPlanRenovacionInterno;
using Ascenso.Programas.Application.Programas.Consultas.ObtenerPoliticaPausaInterna;
using Ascenso.Programas.Application.Programas.Consultas.ObtenerProgramaPorId;
using Ascenso.Programas.Application.Programas.Consultas.ObtenerVentanaRenovacionInterna;
using Ascenso.Programas.Application.Programas.Consultas.ObtenerVinculoProgramaUniversidadInterno;
using Ascenso.Programas.Application.Universidades.Comandos.ActualizarCostoMatricula;
using Ascenso.Programas.Application.Universidades.Comandos.AgregarCarreraElegible;
using Ascenso.Programas.Application.Universidades.Comandos.MarcarConvenioVencido;
using Ascenso.Programas.Application.Universidades.Comandos.RegistrarNuevoConvenio;
using Ascenso.Programas.Application.Universidades.Comandos.RegistrarUniversidadConvenio;
using Ascenso.Programas.Application.Universidades.Consultas.ConsultarHistorialCostosCarrera;
using Ascenso.Programas.Application.Universidades.Consultas.ConsultarUniversidades;
using Ascenso.Programas.Application.Universidades.Consultas.ConsultarUniversidadesActivasInterno;
using Ascenso.Programas.Application.Universidades.Consultas.ObtenerUniversidadPorId;
using Ascenso.Programas.Application.Universidades.Consultas.ValidarUniversidadInterno;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Programas.Application;

public static class DependencyInjection
{
    public static IServiceCollection AgregarAplicacionProgramas(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);

        services.AddScoped<RegistrarDonanteCommandHandler>();
        services.AddScoped<ActualizarContactoDonanteCommandHandler>();
        services.AddScoped<DesactivarDonanteCommandHandler>();
        services.AddScoped<ReactivarDonanteCommandHandler>();
        services.AddScoped<RegistrarAporteDonanteCommandHandler>();

        services.AddScoped<ConsultarDonantesQueryHandler>();
        services.AddScoped<ObtenerDonantePorIdQueryHandler>();
        services.AddScoped<ConsultarHistorialAportesQueryHandler>();

        services.AddScoped<RegistrarUniversidadConvenioCommandHandler>();
        services.AddScoped<RegistrarNuevoConvenioCommandHandler>();
        services.AddScoped<MarcarConvenioVencidoCommandHandler>();
        services.AddScoped<AgregarCarreraElegibleCommandHandler>();
        services.AddScoped<ActualizarCostoMatriculaCommandHandler>();

        services.AddScoped<ConsultarUniversidadesQueryHandler>();
        services.AddScoped<ObtenerUniversidadPorIdQueryHandler>();
        services.AddScoped<ConsultarHistorialCostosCarreraQueryHandler>();
        services.AddScoped<ConsultarUniversidadesActivasInternoQueryHandler>();
        services.AddScoped<ValidarUniversidadInternoQueryHandler>();

        services.AddScoped<CrearProgramaBecaCommandHandler>();
        services.AddScoped<AsignarPresupuestoDonantesCommandHandler>();
        services.AddScoped<ReajustarPresupuestoDonanteCommandHandler>();
        services.AddScoped<ConfigurarCriteriosElegibilidadCommandHandler>();
        services.AddScoped<ConfigurarCalendarioAcademicoCommandHandler>();
        services.AddScoped<ConfigurarPlanDesembolsosCommandHandler>();
        services.AddScoped<ReservarPresupuestoProgramaCommandHandler>();
        services.AddScoped<ConfirmarReservaPresupuestoCommandHandler>();
        services.AddScoped<LiberarReservaPresupuestoCommandHandler>();
        services.AddScoped<CerrarPeriodoProgramaCommandHandler>();
        services.AddScoped<ReservarPresupuestoInternoCommandHandler>();
        services.AddScoped<ConfirmarReservaInternaCommandHandler>();
        services.AddScoped<ActivarReservaInternaCommandHandler>();
        services.AddScoped<LiberarReservaInternaCommandHandler>();
        services.AddScoped<LiberarCupoOcupadoInternoCommandHandler>();
        services.AddScoped<RegistrarMovimientoPresupuestoInternoCommandHandler>();
        services.AddScoped<ExpirarReservasPendientesCommandHandler>();

        services.AddScoped<ConsultarProgramasQueryHandler>();
        services.AddScoped<ObtenerProgramaPorIdQueryHandler>();
        services.AddScoped<ObtenerBalanceProgramaQueryHandler>();
        services.AddScoped<ConsultarMovimientosPresupuestariosQueryHandler>();
        services.AddScoped<ObtenerCondicionesProgramaInternoQueryHandler>();
        services.AddScoped<ObtenerDisponibilidadProgramaInternoQueryHandler>();
        services.AddScoped<ObtenerCalendarioAcademicoInternoQueryHandler>();
        services.AddScoped<ObtenerPlanDesembolsosInternoQueryHandler>();
        services.AddScoped<ObtenerVentanaRenovacionInternaQueryHandler>();
        services.AddScoped<ObtenerPeriodoSiguienteRenovacionInternoQueryHandler>();
        services.AddScoped<ObtenerPlanRenovacionInternoQueryHandler>();
        services.AddScoped<ObtenerDisponibilidadRenovacionInternaQueryHandler>();
        services.AddScoped<ObtenerPoliticaPausaInternaQueryHandler>();
        services.AddScoped<ObtenerVinculoProgramaUniversidadInternoQueryHandler>();
        services.AddScoped<ObtenerMovimientoPresupuestoPorClaveQueryHandler>();

        services.AddSingleton<IRelojConvocatorias, RelojSistema>();
        services.AddScoped<ValidadorDisponibilidadConvocatoria>();

        services.AddScoped<CrearConvocatoriaBorradorCommandHandler>();
        services.AddScoped<EditarConvocatoriaBorradorCommandHandler>();
        services.AddScoped<PublicarConvocatoriaCommandHandler>();
        services.AddScoped<AgregarDocumentoRequeridoCommandHandler>();
        services.AddScoped<EditarDocumentoRequeridoCommandHandler>();
        services.AddScoped<EliminarDocumentoRequeridoCommandHandler>();
        services.AddScoped<CerrarConvocatoriaManualCommandHandler>();
        services.AddScoped<CancelarConvocatoriaCommandHandler>();
        services.AddScoped<CerrarConvocatoriasVencidasCommandHandler>();

        services.AddScoped<ConsultarConvocatoriasQueryHandler>();
        services.AddScoped<ObtenerConvocatoriaPorIdQueryHandler>();
        services.AddScoped<ConsultarConvocatoriasAbiertasQueryHandler>();
        services.AddScoped<ConsultarDocumentosRequeridosQueryHandler>();

        return services;
    }
}
