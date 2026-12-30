using System.Net;
using Ascenso.Becas.Application.Correlacion;
using Ascenso.Becas.Application.Otorgamiento.Puertos;
using Ascenso.Becas.Application.Pausas.Puertos;
using Ascenso.Becas.Application.Renovacion.Puertos;
using Ascenso.Becas.Application.SeguimientoAcademico.Puertos;
using Ascenso.Becas.Domain.Ports;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Becas.Infrastructure.Adapters.Clientes;

/// <summary>
/// Registro de los clientes HTTP internos. Cada cliente conserva un
/// <see cref="HttpClient"/> de larga vida con un único pool de conexiones y un
/// adaptador de ámbito de solicitud que propaga la correlación.
/// </summary>
public static class RegistroClientes
{
    private const int TimeoutMaximoSegundos = 3;
    private const string ClientePostulaciones = "postulaciones";
    private const string ClienteProgramas = "programas";
    private const string ClientePlataforma = "plataforma";

    public static IServiceCollection AgregarClientes(
        this IServiceCollection servicios,
        IConfiguration configuracion)
    {
        ArgumentNullException.ThrowIfNull(servicios);
        ArgumentNullException.ThrowIfNull(configuracion);

        var opciones = ClientesOptions.Leer(configuracion);
        var token = ServiceTokenOptions.Leer(configuracion);

        servicios.AddSingleton(opciones);
        servicios.AddSingleton(token);

        servicios.AddSingleton(proveedor => new ServiceTokenProvider(
            CrearClienteBase(token.TimeoutSegundos),
            token));

        servicios.AddKeyedSingleton<HttpClient>(
            ClientePostulaciones,
            (proveedor, _) => CrearClienteInterno(
                proveedor,
                opciones.Postulaciones,
                opciones.TimeoutSegundos));

        servicios.AddKeyedSingleton<HttpClient>(
            ClienteProgramas,
            (proveedor, _) => CrearClienteInterno(
                proveedor,
                opciones.Programas,
                opciones.TimeoutSegundos));

        servicios.AddKeyedSingleton<HttpClient>(
            ClientePlataforma,
            (proveedor, _) => CrearClienteInterno(
                proveedor,
                opciones.Plataforma,
                opciones.TimeoutSegundos));

        servicios.AddScoped<IPostulacionesClient>(proveedor =>
            new PostulacionesClient(
                proveedor.GetRequiredKeyedService<HttpClient>(ClientePostulaciones),
                proveedor.GetRequiredService<ICorrelacionContexto>()));

        servicios.AddScoped<IVinculoProgramaUniversidad>(proveedor =>
            new VinculoProgramaUniversidadClient(
                proveedor.GetRequiredKeyedService<HttpClient>(ClienteProgramas),
                proveedor.GetRequiredService<ICorrelacionContexto>(),
                opciones.Programas.UsaServiceToken && configuracion.GetValue<bool>(
                    "Clientes:Programas:VinculoUniversidadContratoConfirmado")));

        servicios.AddScoped<IProgramasClient>(proveedor =>
            new ProgramasClient(
                proveedor.GetRequiredKeyedService<HttpClient>(ClienteProgramas),
                proveedor.GetRequiredService<ICorrelacionContexto>()));

        if (configuracion.GetValue<bool>("Clientes:Programas:CuentaInstitucionalContratoConfirmado")
            && opciones.Programas.UsaServiceToken)
        {
            servicios.AddScoped<ICuentaInstitucionalPrograma>(proveedor =>
                new CuentaInstitucionalProgramaClient(
                    proveedor.GetRequiredKeyedService<HttpClient>(ClienteProgramas),
                    proveedor.GetRequiredService<ICorrelacionContexto>()));
        }
        else
        {
            servicios.AddScoped<ICuentaInstitucionalPrograma, CuentaInstitucionalProgramaNoDisponible>();
        }

        servicios.AddScoped<IMovimientoPresupuestoPrograma>(proveedor =>
            new MovimientosPresupuestoProgramaClient(
                proveedor.GetRequiredKeyedService<HttpClient>(ClienteProgramas),
                proveedor.GetRequiredService<ICorrelacionContexto>(),
                configuracion.GetValue<bool>("Clientes:Programas:MovimientosPresupuestoContratoConfirmado")));

        if (configuracion.GetValue<bool>(
                "Clientes:Programas:PoliticaPausaContratoConfirmado"))
        {
            servicios.AddScoped<IConfiguracionPausaPrograma>(proveedor =>
                new PoliticaPausaProgramaClient(
                    proveedor.GetRequiredKeyedService<HttpClient>(ClienteProgramas),
                    proveedor.GetRequiredService<ICorrelacionContexto>()));
        }
        else
        {
            servicios.AddScoped<IConfiguracionPausaPrograma,
                PoliticaPausaProgramaNoDisponible>();
        }

        // Contratos de consulta propuestos: los adaptadores solo se habilitan
        // después de la aceptación explícita del proveedor MS-PRG.
        if (opciones.Programas.UsaServiceToken
            && configuracion.GetValue<bool>("Clientes:Programas:CalendarioAcademicoContratoConfirmado"))
        {
            servicios.AddScoped<ICalendarioAcademicoPrograma>(proveedor =>
                new CalendarioAcademicoProgramaClient(
                    proveedor.GetRequiredKeyedService<HttpClient>(ClienteProgramas),
                    proveedor.GetRequiredService<ICorrelacionContexto>()));
        }

        if (configuracion.GetValue<bool>("Clientes:Programas:PlanDesembolsosContratoConfirmado")
            && configuracion.GetValue<bool>("Clientes:Plataforma:PeriodoPorIdContratoConfirmado"))
        {
            servicios.AddScoped<IPlanDesembolsoPrograma>(proveedor =>
                new PlanDesembolsoProgramaClient(
                    proveedor.GetRequiredKeyedService<HttpClient>(ClienteProgramas),
                    proveedor.GetRequiredKeyedService<HttpClient>(ClientePlataforma),
                    proveedor.GetRequiredService<ICorrelacionContexto>()));
        }

        if (configuracion.GetValue<bool>("Clientes:Programas:PlanRenovacionContratoConfirmado")
            && configuracion.GetValue<bool>("Clientes:Plataforma:PeriodoPorIdContratoConfirmado"))
        {
            servicios.AddScoped<IPlanNuevoPeriodoPrograma>(proveedor =>
                new PlanNuevoPeriodoProgramaClient(
                    proveedor.GetRequiredKeyedService<HttpClient>(ClienteProgramas),
                    proveedor.GetRequiredKeyedService<HttpClient>(ClientePlataforma),
                    proveedor.GetRequiredService<ICorrelacionContexto>()));
        }

        if (configuracion.GetValue<bool>("Clientes:Programas:VentanaRenovacionContratoConfirmado"))
        {
            servicios.AddScoped<IVentanaRenovacionPrograma>(proveedor =>
                new VentanaRenovacionProgramaClient(
                    proveedor.GetRequiredKeyedService<HttpClient>(ClienteProgramas),
                    proveedor.GetRequiredService<ICorrelacionContexto>()));
        }

        if (configuracion.GetValue<bool>("Clientes:Programas:PeriodoSiguienteContratoConfirmado"))
        {
            servicios.AddScoped<IPeriodoSiguienteRenovacionPrograma>(proveedor =>
                new PeriodoSiguienteRenovacionProgramaClient(
                    proveedor.GetRequiredKeyedService<HttpClient>(ClienteProgramas),
                    proveedor.GetRequiredService<ICorrelacionContexto>()));
        }

        if (configuracion.GetValue<bool>("Clientes:Programas:PresupuestoRenovacionContratoConfirmado"))
        {
            servicios.AddScoped<IPresupuestoRenovacionPrograma>(proveedor =>
                new PresupuestoRenovacionProgramaClient(
                    proveedor.GetRequiredKeyedService<HttpClient>(ClienteProgramas),
                    proveedor.GetRequiredService<ICorrelacionContexto>()));
        }

        if (configuracion.GetValue<bool>("Clientes:Programas:LiberacionCupoOcupadoContratoConfirmado"))
        {
            servicios.AddScoped<ILiberacionCupoPrograma>(proveedor =>
                new LiberacionCupoProgramaClient(
                    proveedor.GetRequiredKeyedService<HttpClient>(ClienteProgramas),
                    proveedor.GetRequiredService<ICorrelacionContexto>()));
        }

        servicios.AddScoped<IPeriodosAcademicosClient>(proveedor =>
            new PeriodosAcademicosClient(
                proveedor.GetRequiredKeyedService<HttpClient>(ClientePlataforma),
                proveedor.GetRequiredService<ICorrelacionContexto>(),
                configuracion.GetValue<bool>("Clientes:Plataforma:PeriodoPorIdContratoConfirmado")));

        servicios.AddScoped<IOtpClient>(proveedor =>
            new OtpClient(
                proveedor.GetRequiredKeyedService<HttpClient>(ClientePlataforma),
                proveedor.GetRequiredService<ICorrelacionContexto>(),
                configuracion.GetValue<bool>(
                    "Clientes:Plataforma:ConciliacionOtpContratoConfirmado")));

        return servicios;
    }

    private static HttpClient CrearClienteInterno(
        IServiceProvider proveedor,
        ClienteHttpOptions opciones,
        int timeoutSegundos)
    {
        ArgumentNullException.ThrowIfNull(opciones);

        var baseAddress = ObtenerBase(opciones.BaseUrl);
        HttpMessageHandler handler = CrearHandler();

        if (opciones.UsaServiceToken)
        {
            handler = new TokenServicioDelegatingHandler(
                proveedor.GetRequiredService<ServiceTokenProvider>())
            {
                InnerHandler = handler
            };
        }

        return new HttpClient(handler)
        {
            BaseAddress = baseAddress,
            Timeout = TimeSpan.FromSeconds(
                Math.Min(timeoutSegundos, TimeoutMaximoSegundos))
        };
    }

    private static HttpClient CrearClienteBase(int timeoutSegundos)
        => new(CrearHandler())
        {
            Timeout = TimeSpan.FromSeconds(
                Math.Min(timeoutSegundos, TimeoutMaximoSegundos))
        };

    private static SocketsHttpHandler CrearHandler()
        => new()
        {
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
            PooledConnectionIdleTimeout = TimeSpan.FromMinutes(1),
            ConnectTimeout = TimeSpan.FromSeconds(3),
            AutomaticDecompression = DecompressionMethods.All
        };

    private static Uri ObtenerBase(string baseUrl)
    {
        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var direccion))
        {
            throw new InvalidOperationException(
                $"La URL base '{baseUrl}' de un cliente interno no es válida.");
        }

        return direccion;
    }
}
