using System.Net;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Ascenso.Postulaciones.Application.Auditoria.Interfaces;
using Ascenso.Postulaciones.Application.IntegracionEventos;
using Ascenso.Postulaciones.Domain.Interfaces;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Ascenso.Postulaciones.IntegrationTests.Compartido;

/// <summary>
/// Reloj determinista reutilizable en pruebas de integración para evitar cualquier
/// dependencia de <see cref="DateTimeOffset.UtcNow"/> o <see cref="TimeProvider.System"/>.
/// </summary>
public sealed class FakeTimeProvider : TimeProvider
{
    public static readonly DateTimeOffset InstantePorDefecto = new(2026, 11, 29, 15, 0, 0, TimeSpan.Zero);

    private DateTimeOffset _ahoraUtc;

    public FakeTimeProvider(DateTimeOffset? instanteInicialUtc = null)
    {
        _ahoraUtc = instanteInicialUtc ?? InstantePorDefecto;
    }

    public override DateTimeOffset GetUtcNow() => _ahoraUtc;

    public void FijarUtcNow(DateTimeOffset instanteUtc)
        => _ahoraUtc = instanteUtc;

    public void Avanzar(TimeSpan incremento)
        => _ahoraUtc = _ahoraUtc.Add(incremento);
}

/// <summary>
/// Fábrica reutilizable y configurable de <see cref="WebApplicationFactory{TEntryPoint}"/>
/// para pruebas HTTP y RBAC/PBAC de <c>ms-postulaciones</c>. Inyecta un
/// <see cref="FakeTimeProvider"/> determinista, dobles de frontera por defecto (o PostgreSQL real
/// si se entrega cadena de conexión) y autenticación de prueba configurable por roles/claims.
/// </summary>
public sealed class PostulacionesWebApplicationFactory : WebApplicationFactory<Program>
{
    public const string EsquemaAutenticacionPrueba = "TestJwt";
    public const string HeaderSub = "X-Test-Sub";
    public const string HeaderRol = "X-Test-Rol";
    public const string HeaderPermiso = "X-Test-Permission";
    public const string HeaderScope = "X-Test-Scope";
    public const string HeaderClaim = "X-Test-Claim";
    public const string HeaderIpRemota = "X-Test-Remote-Ip";

    private readonly string? _cadenaConexionPostgreSql;
    private readonly Action<IServiceCollection>? _configurarServicios;

    public PostulacionesWebApplicationFactory()
        : this(cadenaConexionPostgreSql: null, reloj: null, configurarServicios: null)
    {
    }

    private PostulacionesWebApplicationFactory(
        string? cadenaConexionPostgreSql,
        FakeTimeProvider? reloj,
        Action<IServiceCollection>? configurarServicios)
    {
        _cadenaConexionPostgreSql = cadenaConexionPostgreSql;
        Reloj = reloj ?? new FakeTimeProvider();
        _configurarServicios = configurarServicios;
    }

    public static PostulacionesWebApplicationFactory Crear(
        string? cadenaConexionPostgreSql = null,
        FakeTimeProvider? reloj = null,
        Action<IServiceCollection>? configurarServicios = null)
        => new(cadenaConexionPostgreSql, reloj, configurarServicios);

    public FakeTimeProvider Reloj { get; }

    public WebApplicationFactory<Program> ConConfiguracion(
        Action<IServiceCollection>? configurarServicios = null,
        FakeTimeProvider? reloj = null)
    {
        return WithWebHostBuilder(constructor =>
        {
            constructor.ConfigureTestServices(servicios =>
            {
                if (reloj is not null)
                {
                    ReemplazarServicio<TimeProvider>(servicios, reloj);
                }

                configurarServicios?.Invoke(servicios);
            });
        });
    }

    public HttpClient CrearClienteAnonimo()
        => CrearClienteAnonimo(this);

    public HttpClient CrearClienteAutenticado(Guid usuarioId, params string[] roles)
        => CrearClienteAutenticado(this, usuarioId, roles);

    public HttpClient CrearClienteConClaims(
        Guid usuarioId,
        IEnumerable<string>? roles = null,
        IEnumerable<string>? permisos = null,
        IEnumerable<string>? scopes = null,
        IEnumerable<KeyValuePair<string, string>>? claimsAdicionales = null,
        string? ipRemota = null)
        => CrearClienteConClaims(this, usuarioId, roles, permisos, scopes, claimsAdicionales, ipRemota);

    public HttpClient CrearClienteTokenServicio(
        IEnumerable<string>? scopes = null,
        IEnumerable<string>? permisos = null,
        IEnumerable<KeyValuePair<string, string>>? claimsAdicionales = null)
        => CrearClienteTokenServicio(this, scopes, permisos, claimsAdicionales);

    public static void ReemplazarServicio<TServicio>(
        IServiceCollection servicios,
        TServicio implementacion)
        where TServicio : class
    {
        ArgumentNullException.ThrowIfNull(servicios);
        ArgumentNullException.ThrowIfNull(implementacion);

        servicios.RemoveAll<TServicio>();
        servicios.AddSingleton(implementacion);
    }

    public static HttpClient CrearClienteAnonimo(WebApplicationFactory<Program> fabrica)
    {
        ArgumentNullException.ThrowIfNull(fabrica);
        return fabrica.CreateClient();
    }

    public static HttpClient CrearClienteAutenticado(
        WebApplicationFactory<Program> fabrica,
        Guid usuarioId,
        params string[] roles)
        => CrearClienteConClaims(fabrica, usuarioId, roles: roles);

    public static HttpClient CrearClienteTokenServicio(
        WebApplicationFactory<Program> fabrica,
        IEnumerable<string>? scopes = null,
        IEnumerable<string>? permisos = null,
        IEnumerable<KeyValuePair<string, string>>? claimsAdicionales = null)
        => CrearClienteInterno(fabrica, usuarioId: null, roles: null, permisos: permisos, scopes: scopes, claimsAdicionales: claimsAdicionales, ipRemota: null);

    public static HttpClient CrearClienteConClaims(
        WebApplicationFactory<Program> fabrica,
        Guid usuarioId,
        IEnumerable<string>? roles = null,
        IEnumerable<string>? permisos = null,
        IEnumerable<string>? scopes = null,
        IEnumerable<KeyValuePair<string, string>>? claimsAdicionales = null,
        string? ipRemota = null)
        => CrearClienteInterno(fabrica, usuarioId, roles, permisos, scopes, claimsAdicionales, ipRemota);

    private static HttpClient CrearClienteInterno(
        WebApplicationFactory<Program> fabrica,
        Guid? usuarioId,
        IEnumerable<string>? roles,
        IEnumerable<string>? permisos,
        IEnumerable<string>? scopes,
        IEnumerable<KeyValuePair<string, string>>? claimsAdicionales,
        string? ipRemota)
    {
        ArgumentNullException.ThrowIfNull(fabrica);

        var cliente = fabrica.CreateClient();
        if (usuarioId.HasValue)
        {
            cliente.DefaultRequestHeaders.Add(HeaderSub, usuarioId.Value.ToString());
        }

        if (roles is not null)
        {
            foreach (var rol in roles.Where(valor => !string.IsNullOrWhiteSpace(valor)))
            {
                cliente.DefaultRequestHeaders.Add(HeaderRol, rol);
            }
        }

        if (permisos is not null)
        {
            foreach (var permiso in permisos.Where(valor => !string.IsNullOrWhiteSpace(valor)))
            {
                cliente.DefaultRequestHeaders.Add(HeaderPermiso, permiso);
            }
        }

        if (scopes is not null)
        {
            foreach (var scope in scopes.Where(valor => !string.IsNullOrWhiteSpace(valor)))
            {
                cliente.DefaultRequestHeaders.Add(HeaderScope, scope);
            }
        }

        if (claimsAdicionales is not null)
        {
            foreach (var (tipo, valor) in claimsAdicionales)
            {
                if (!string.IsNullOrWhiteSpace(tipo) && !string.IsNullOrWhiteSpace(valor))
                {
                    cliente.DefaultRequestHeaders.Add(HeaderClaim, $"{tipo}={valor}");
                }
            }
        }

        if (!string.IsNullOrWhiteSpace(ipRemota))
        {
            cliente.DefaultRequestHeaders.Add(HeaderIpRemota, ipRemota);
        }

        return cliente;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.UseSetting("SubsanacionDocumentos:JobHabilitado", "false");

        if (!string.IsNullOrWhiteSpace(_cadenaConexionPostgreSql))
        {
            builder.UseSetting("ConnectionStrings:Postulaciones", _cadenaConexionPostgreSql);
        }

        builder.ConfigureTestServices(servicios =>
        {
            servicios.AddSingleton<IStartupFilter, FiltroIpRemotaPrueba>();

            if (string.IsNullOrWhiteSpace(_cadenaConexionPostgreSql))
            {
                RegistrarDoblesInfraestructuraPorDefecto(servicios);
            }

            ReemplazarServicio<TimeProvider>(servicios, Reloj);

            servicios.AddAuthentication(opciones =>
                {
                    opciones.DefaultAuthenticateScheme = EsquemaAutenticacionPrueba;
                    opciones.DefaultChallengeScheme = EsquemaAutenticacionPrueba;
                    opciones.DefaultScheme = EsquemaAutenticacionPrueba;
                })
                .AddScheme<AuthenticationSchemeOptions, ManejadorAutenticacionPrueba>(
                    EsquemaAutenticacionPrueba,
                    _ => { });

            _configurarServicios?.Invoke(servicios);
        });
    }

    private static void RegistrarDoblesInfraestructuraPorDefecto(IServiceCollection servicios)
    {
        ReemplazarServicio(servicios, Substitute.For<IPostulanteRepository>());
        ReemplazarServicio(servicios, Substitute.For<IBorradorPostulacionRepository>());
        ReemplazarServicio(servicios, Substitute.For<IPostulacionRepository>());
        ReemplazarServicio(servicios, Substitute.For<IPublicadorEventosPostulacion>());
        ReemplazarServicio(servicios, Substitute.For<IConsultaCodigoExpedientePostulacion>());
        ReemplazarServicio(servicios, Substitute.For<IPublicadorEventosComite>());
        ReemplazarServicio(servicios, Substitute.For<IAlmacenamientoArchivosBorrador>());
        ReemplazarServicio(servicios, Substitute.For<IRubricaRepository>());
        ReemplazarServicio(servicios, Substitute.For<IComiteEvaluadorRepository>());
        ReemplazarServicio(servicios, Substitute.For<IAsignacionEvaluacionRepository>());
        ReemplazarServicio(servicios, Substitute.For<IExcepcionEvaluadorUnicoRepository>());
        ReemplazarServicio(servicios, Substitute.For<IEvaluacionRepository>());
        ReemplazarServicio(servicios, Substitute.For<IConsultaAsignacionParaEvaluacionRepository>());
        ReemplazarServicio(servicios, Substitute.For<IConsultaRubricaParaEvaluacionRepository>());
        ReemplazarServicio(servicios, Substitute.For<IConsultaEvaluacionesCoevaluadoresRepository>());
        ReemplazarServicio(servicios, Substitute.For<IResultadoConsolidadoRepository>());
        ReemplazarServicio(servicios, Substitute.For<IConsultaDatosConsolidacionRepository>());
        ReemplazarServicio(servicios, Substitute.For<IProveedorParametrosConsolidacion>());
        ReemplazarServicio(servicios, Substitute.For<IRankingConvocatoriaRepository>());
        ReemplazarServicio(servicios, Substitute.For<IConsultaEstadoEvaluacionesConvocatoriaRepository>());
        ReemplazarServicio(servicios, Substitute.For<IConsultaJefaturaComiteRepository>());
        ReemplazarServicio(servicios, Substitute.For<IVerificadorConflictoInteresDecisor>());
        ReemplazarServicio(servicios, Substitute.For<IEntradaListaEsperaRepository>());
        ReemplazarServicio(servicios, Substitute.For<IGestorConcurrenciaListaEspera>());
        ReemplazarServicio(servicios, Substitute.For<IConflictoInteresRepository>());
        ReemplazarServicio(servicios, Substitute.For<IConsultaContextoConflictoInteresRepository>());
        ReemplazarServicio(servicios, Substitute.For<IPublicadorAuditoria>());
        ReemplazarServicio(servicios, Substitute.For<IRegistradorFalloAuditoria>());
        ReemplazarServicio(servicios, Substitute.For<IDisponibilidadRankingClient>());
        ReemplazarServicio(servicios, Substitute.For<IProveedorMontoEstimadoBeca>());
        ReemplazarServicio(servicios, Substitute.For<IPeriodoAcademicoClient>());
        ReemplazarServicio(servicios, Substitute.For<ICatalogoAcademicoClient>());
        ReemplazarServicio(servicios, Substitute.For<IConvocatoriasClient>());
        ReemplazarServicio(servicios, Substitute.For<IProgramasClient>());
        ReemplazarServicio(servicios, Substitute.For<IBecasActivasClient>());
        ReemplazarServicio(servicios, Substitute.For<IConvocatoriaEvaluacionClient>());
        var unitOfWork = Substitute.For<IUnitOfWork>();
        unitOfWork
            .EjecutarEnTransaccionAsync(Arg.Any<Func<CancellationToken, Task>>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => callInfo.Arg<Func<CancellationToken, Task>>()(callInfo.Arg<CancellationToken>()));
        ReemplazarServicio(servicios, unitOfWork);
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
            var tieneSub = Request.Headers.TryGetValue(HeaderSub, out var valoresSub);
            var tieneRol = Request.Headers.ContainsKey(HeaderRol);
            var tienePermiso = Request.Headers.ContainsKey(HeaderPermiso);
            var tieneScope = Request.Headers.ContainsKey(HeaderScope);
            var tieneClaim = Request.Headers.ContainsKey(HeaderClaim);

            if (!tieneSub && !tieneRol && !tienePermiso && !tieneScope && !tieneClaim)
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }

            var claims = new List<Claim>();
            if (tieneSub)
            {
                claims.Add(new Claim("sub", valoresSub.FirstOrDefault() ?? string.Empty));
            }

            AgregarClaimsDesdeHeader(HeaderRol, "roles", claims);
            AgregarClaimsDesdeHeader(HeaderPermiso, "permissions", claims);
            AgregarClaimsDesdeHeader(HeaderScope, "scope", claims);

            if (Request.Headers.TryGetValue(HeaderClaim, out var valoresClaim))
            {
                foreach (var entrada in valoresClaim.Where(valor => !string.IsNullOrWhiteSpace(valor)))
                {
                    var separador = entrada!.IndexOf('=', StringComparison.Ordinal);
                    if (separador > 0 && separador < entrada.Length - 1)
                    {
                        claims.Add(new Claim(entrada[..separador], entrada[(separador + 1)..]));
                    }
                }
            }

            var identidad = new ClaimsIdentity(claims, EsquemaAutenticacionPrueba, "sub", "roles");
            return Task.FromResult(AuthenticateResult.Success(
                new AuthenticationTicket(new ClaimsPrincipal(identidad), EsquemaAutenticacionPrueba)));
        }

        private void AgregarClaimsDesdeHeader(string nombreHeader, string tipoClaim, List<Claim> destino)
        {
            if (!Request.Headers.TryGetValue(nombreHeader, out var valores))
            {
                return;
            }

            foreach (var valor in valores.Where(texto => !string.IsNullOrWhiteSpace(texto)))
            {
                destino.Add(new Claim(tipoClaim, valor!));
            }
        }
    }
}
