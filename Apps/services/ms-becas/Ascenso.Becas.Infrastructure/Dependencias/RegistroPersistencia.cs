using Ascenso.Becas.Application.Idempotencia;
using Ascenso.Becas.Application.Otorgamiento.Puertos;
using Ascenso.Becas.Application.Otorgamiento.Servicios;
using Ascenso.Becas.Application.Renovacion.Puertos;
using Ascenso.Becas.Application.Renovacion.Servicios;
using Ascenso.Becas.Application.SeguimientoAcademico.Puertos;
using Ascenso.Becas.Domain.Ports;
using Ascenso.Becas.Infrastructure.Adapters.Clientes;
using Ascenso.Becas.Infrastructure.Adapters.Persistence;
using Ascenso.Becas.Infrastructure.Adapters.Persistence.Consultas;
using Ascenso.Becas.Infrastructure.Adapters.Persistence.Repositorios;
using Ascenso.Becas.Infrastructure.Adapters.Persistence.UnidadDeTrabajo;
using Ascenso.Becas.Infrastructure.Adapters.Seguridad;
using Ascenso.Becas.Infrastructure.Adapters.Tiempo;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Becas.Infrastructure.Dependencias;

/// <summary>
/// Registro de la persistencia PostgreSQL y de los almacenes transversales.
/// </summary>
public static class RegistroPersistencia
{
    public static IServiceCollection AgregarPersistencia(
        this IServiceCollection servicios,
        string cadenaConexion)
    {
        ArgumentNullException.ThrowIfNull(servicios);
        ArgumentException.ThrowIfNullOrWhiteSpace(cadenaConexion);

        servicios.AddDbContext<BecasDbContext>(opciones =>
            opciones.UseNpgsql(
                cadenaConexion,
                npgsql => npgsql.MigrationsHistoryTable(
                    "__ef_migrations_history",
                    BecasDbContext.Esquema)));

        servicios.AddScoped<IAlmacenIdempotencia, AlmacenIdempotencia>();
        servicios.AddScoped<IBecaRepository, BecaRepository>();
        servicios.AddScoped<IIntencionEmisionOfertaStore, IntencionEmisionOfertaStore>();
        servicios.AddScoped<FinalizadorEmisionOferta>();
        servicios.AddScoped<IIntencionAceptacionOfertaStore, IntencionAceptacionOfertaStore>();
        servicios.AddScoped<IIntencionAprobacionRenovacionStore, IntencionAprobacionRenovacionStore>();
        servicios.AddScoped<IIntencionMovimientoFinancieroStore, IntencionMovimientoFinancieroStore>();
        servicios.AddScoped<IIntentoRevocacionAcademicaStore, IntentoRevocacionAcademicaStore>();
        servicios.AddScoped<FinalizadorAceptacionOferta>();
        servicios.AddScoped<IReporteAcademicoRepository, ReporteAcademicoRepository>();
        servicios.AddScoped<ISolicitudRenovacionRepository, SolicitudRenovacionRepository>();
        servicios.AddScoped<IPausaAplazamientoRepository, PausaAplazamientoRepository>();
        servicios.AddScoped<IConsultasRenovacion, ConsultasRenovacion>();
        servicios.AddScoped<ICalendarioAcademicoPrograma, CalendarioAcademicoProgramaNoDisponible>();
        servicios.AddScoped<IVentanaRenovacionPrograma, VentanaRenovacionProgramaNoDisponible>();
        servicios.AddScoped<IPeriodoSiguienteRenovacionPrograma,
            PeriodoSiguienteRenovacionProgramaNoDisponible>();
        servicios.AddScoped<IPresupuestoRenovacionPrograma, PresupuestoRenovacionProgramaNoDisponible>();
        servicios.AddScoped<IPlanNuevoPeriodoPrograma, PlanNuevoPeriodoProgramaNoDisponible>();
        servicios.AddScoped<IPlanDesembolsoPrograma, PlanDesembolsoProgramaNoDisponible>();
        servicios.AddScoped<ILiberacionCupoPrograma, LiberacionCupoProgramaNoDisponible>();
        servicios.AddScoped<ICuentaInstitucionalPrograma, CuentaInstitucionalProgramaNoDisponible>();
        servicios.AddScoped<EvaluadorElegibilidadRenovacion>();
        servicios.AddScoped<ICalendarioDesembolsoRepository, CalendarioDesembolsoRepository>();
        servicios.AddScoped<IDatosPagoBecarioRepository, DatosPagoBecarioRepository>();
        servicios.AddScoped<IOfertaBecaRepository, OfertaBecaRepository>();
        servicios.AddScoped<ICompromisoBecarioRepository, CompromisoBecarioRepository>();
        servicios.AddScoped<IUnitOfWork, UnidadDeTrabajo>();
        servicios.AddScoped<IdempotencyRepository>();
        servicios.AddScoped<IConsultasBeca, ConsultasBeca>();
        servicios.AddSingleton<IClock, RelojSistema>();
        servicios.AddSingleton<ICifradorCuentaBancaria>(_ =>
            CifradorCuentaBancariaAesGcm.DesdeSecretoDeEntorno("BECAS_CUENTAS_AES_KEY_B64"));

        return servicios;
    }
}
