using System.Globalization;
using Ascenso.Postulaciones.Application.Consolidacion.Comandos.ConfirmarRankingConvocatoria;
using Ascenso.Postulaciones.Application.Consolidacion.Comandos.ConsolidarPostulacion;
using Ascenso.Postulaciones.Application.Consolidacion.Comandos.ResolverCasoLimiteRanking;
using Ascenso.Postulaciones.Application.Consolidacion.Comandos.RevisarDiscrepanciaConsolidacion;
using Ascenso.Postulaciones.Application.Evaluaciones.Comandos.EnviarEvaluacionDefinitiva;
using Ascenso.Postulaciones.Application.Evaluaciones.Comandos.GuardarBorradorEvaluacion;
using Ascenso.Postulaciones.Application.Evaluaciones.Consultas.ObtenerEvaluacionesCoevaluadoresPostulacion;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Ascenso.Postulaciones.Api.Desarrollo;

/// <summary>Simula el calendario de revisión sin sustituir el reloj global de ASP.NET ni el de los trabajos.</summary>
public sealed class RelojRevision : TimeProvider
{
    private readonly DateTimeOffset _inicioUtc;
    private readonly long _inicioReal = System.GetTimestamp();

    private RelojRevision(DateOnly fecha)
    {
        var horaLocal = fecha.ToDateTime(new TimeOnly(9, 0));
        _inicioUtc = TimeZoneInfo.ConvertTimeToUtc(horaLocal, TimeZoneInfo.FindSystemTimeZoneById("America/Caracas"));
    }

    public override DateTimeOffset GetUtcNow() => _inicioUtc + System.GetElapsedTime(_inicioReal);

    public static RelojRevision? Configurar(IServiceCollection servicios, IHostEnvironment entorno, string? fecha)
    {
        ArgumentNullException.ThrowIfNull(servicios);
        ArgumentNullException.ThrowIfNull(entorno);
        if (!entorno.IsDevelopment() || string.IsNullOrWhiteSpace(fecha))
        {
            return null;
        }

        if (!DateOnly.TryParseExact(fecha, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dia))
        {
            throw new InvalidOperationException("La fecha de revisión debe tener formato AAAA-MM-DD.");
        }

        var reloj = new RelojRevision(dia);
        Registrar<GuardarBorradorEvaluacionCommandHandler>();
        Registrar<EnviarEvaluacionDefinitivaCommandHandler>();
        Registrar<ObtenerEvaluacionesCoevaluadoresPostulacionQueryHandler>();
        Registrar<ConsolidarPostulacionCommandHandler>();
        Registrar<RevisarDiscrepanciaConsolidacionCommandHandler>();
        Registrar<ResolverCasoLimiteRankingCommandHandler>();
        Registrar<ConfirmarRankingConvocatoriaCommandHandler>();
        return reloj;

        void Registrar<T>() where T : class
        {
            servicios.Replace(ServiceDescriptor.Scoped<T>(sp => ActivatorUtilities.CreateInstance<T>(sp, reloj)));
        }
    }
}
