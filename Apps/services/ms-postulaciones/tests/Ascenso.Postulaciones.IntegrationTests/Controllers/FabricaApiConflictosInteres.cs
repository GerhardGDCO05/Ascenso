using System.Net;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Ascenso.Postulaciones.Application.Auditoria.Interfaces;
using Ascenso.Postulaciones.Application.ListaEspera.Interfaces;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.IntegrationTests.Persistencia;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Ascenso.Postulaciones.IntegrationTests.Controllers;

/// <summary>
/// Fábrica reutilizable de <see cref="WebApplicationFactory{TEntryPoint}"/> respaldada por
/// PostgreSQL real (Testcontainers), con autenticación de prueba por encabezados e inyección
/// controlada de <see cref="Microsoft.AspNetCore.Http.ConnectionInfo.RemoteIpAddress"/>.
/// </summary>
internal static class FabricaApiConflictosInteres
{
    public const string EsquemaPrueba = "TestJwtConflictos";
    public const string HeaderSub = "X-Test-Sub";
    public const string HeaderRol = "X-Test-Rol";
    public const string HeaderIpRemota = "X-Test-Remote-Ip";

    public static WebApplicationFactory<Program> Crear(
        WebApplicationFactory<Program> fabricaBase,
        PostgreSqlFixture fixture,
        TimeProvider? timeProvider = null,
        IConvocatoriaEvaluacionClient? convocatoriaClient = null,
        IDisponibilidadRankingClient? disponibilidadClient = null,
        IProveedorMontoEstimadoBeca? proveedorMonto = null,
        IGeneradorListaEsperaRanking? generadorListaEspera = null,
        IPublicadorAuditoria? publicadorAuditoria = null)
    {
        return fabricaBase.WithWebHostBuilder(constructor =>
        {
            constructor.UseSetting("ConnectionStrings:Postulaciones", fixture.CadenaConexion);

            constructor.ConfigureTestServices(servicios =>
            {
                servicios.AddSingleton<IStartupFilter, FiltroIpRemotaPrueba>();

                if (timeProvider is not null)
                {
                    servicios.RemoveAll<TimeProvider>();
                    servicios.AddSingleton(timeProvider);
                }

                if (convocatoriaClient is not null)
                {
                    servicios.RemoveAll<IConvocatoriaEvaluacionClient>();
                    servicios.AddSingleton(convocatoriaClient);
                }

                if (disponibilidadClient is not null)
                {
                    servicios.RemoveAll<IDisponibilidadRankingClient>();
                    servicios.AddSingleton(disponibilidadClient);
                }

                if (proveedorMonto is not null)
                {
                    servicios.RemoveAll<IProveedorMontoEstimadoBeca>();
                    servicios.AddSingleton(proveedorMonto);
                }

                if (generadorListaEspera is not null)
                {
                    servicios.RemoveAll<IGeneradorListaEsperaRanking>();
                    servicios.AddSingleton(generadorListaEspera);
                }

                if (publicadorAuditoria is not null)
                {
                    servicios.RemoveAll<IPublicadorAuditoria>();
                    servicios.AddSingleton(publicadorAuditoria);
                }

                servicios.AddAuthentication(opciones =>
                    {
                        opciones.DefaultAuthenticateScheme = EsquemaPrueba;
                        opciones.DefaultChallengeScheme = EsquemaPrueba;
                        opciones.DefaultScheme = EsquemaPrueba;
                    })
                    .AddScheme<AuthenticationSchemeOptions, ManejadorAutenticacionPrueba>(
                        EsquemaPrueba,
                        _ => { });
            });
        });
    }

    public static HttpClient CrearClienteAutenticado(
        WebApplicationFactory<Program> fabrica,
        Guid usuarioId,
        string[] roles,
        string? ipRemota = null)
    {
        var cliente = fabrica.CreateClient();
        cliente.DefaultRequestHeaders.Add(HeaderSub, usuarioId.ToString());
        foreach (var rol in roles)
        {
            cliente.DefaultRequestHeaders.Add(HeaderRol, rol);
        }

        if (!string.IsNullOrWhiteSpace(ipRemota))
        {
            cliente.DefaultRequestHeaders.Add(HeaderIpRemota, ipRemota);
        }

        return cliente;
    }

    private sealed class FiltroIpRemotaPrueba : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next)
            => app =>
            {
                app.Use(async (contexto, siguiente) =>
                {
                    if (contexto.Request.Headers.TryGetValue(HeaderIpRemota, out var valoresIp)
                        && IPAddress.TryParse(valoresIp.FirstOrDefault(), out var ip))
                    {
                        contexto.Connection.RemoteIpAddress = ip;
                    }

                    await siguiente();
                });

                next(app);
            };
    }

    private sealed class ManejadorAutenticacionPrueba : AuthenticationHandler<AuthenticationSchemeOptions>
    {
        public ManejadorAutenticacionPrueba(
            IOptionsMonitor<AuthenticationSchemeOptions> options,
            ILoggerFactory logger,
            UrlEncoder encoder)
            : base(options, logger, encoder)
        {
        }

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue(HeaderSub, out var valoresSub))
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }

            var claims = new List<Claim>
            {
                new("sub", valoresSub.FirstOrDefault() ?? string.Empty)
            };

            if (Request.Headers.TryGetValue(HeaderRol, out var valoresRol))
            {
                foreach (var rol in valoresRol.Where(valor => !string.IsNullOrWhiteSpace(valor)))
                {
                    claims.Add(new Claim("roles", rol!));
                }
            }

            var identidad = new ClaimsIdentity(claims, EsquemaPrueba, "sub", "roles");
            return Task.FromResult(AuthenticateResult.Success(
                new AuthenticationTicket(new ClaimsPrincipal(identidad), EsquemaPrueba)));
        }
    }
}
