using System.Security.Claims;
using System.Text.Encodings.Web;
using Ascenso.Plataforma.Application.Auditoria.Interfaces;
using Ascenso.Plataforma.Application.Comunicaciones.Interfaces;
using Ascenso.Plataforma.Application.Mensajeria.Interfaces;
using Ascenso.Plataforma.Application.SeguridadOtp.Interfaces;
using Ascenso.Plataforma.Domain.Interfaces;
using Ascenso.Plataforma.Domain.Mensajeria.Enums;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Ascenso.Plataforma.IntegrationTests.Compartido;

/// <summary>
/// Reloj determinista reutilizable en pruebas de integración de MS-PLT.
/// </summary>
public sealed class FakeTimeProvider : TimeProvider
{
    public static readonly DateTimeOffset InstantePorDefecto = new(2026, 12, 15, 22, 0, 0, TimeSpan.Zero);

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
/// Fábrica reutilizable de <see cref="WebApplicationFactory{TEntryPoint}"/> para pruebas HTTP
/// y PBAC+2FA de <c>ms-plt</c>.
/// </summary>
public sealed class PlataformaWebApplicationFactory : WebApplicationFactory<Program>
{
    public const string EsquemaAutenticacionPrueba = "TestJwt";
    public const string HeaderSub = "X-Test-Sub";
    public const string HeaderRol = "X-Test-Rol";
    public const string HeaderPermiso = "X-Test-Permission";
    public const string HeaderScope = "X-Test-Scope";
    public const string HeaderClaim = "X-Test-Claim";

    private readonly string? _cadenaConexionPostgreSql;
    private readonly Action<IServiceCollection>? _configurarServicios;

    public PlataformaWebApplicationFactory()
        : this(cadenaConexionPostgreSql: null, reloj: null, configurarServicios: null)
    {
    }

    private PlataformaWebApplicationFactory(
        string? cadenaConexionPostgreSql,
        FakeTimeProvider? reloj,
        Action<IServiceCollection>? configurarServicios)
    {
        _cadenaConexionPostgreSql = cadenaConexionPostgreSql;
        Reloj = reloj ?? new FakeTimeProvider();
        _configurarServicios = configurarServicios;
    }

    public FakeTimeProvider Reloj { get; }

    public static PlataformaWebApplicationFactory Crear(
        string? cadenaConexionPostgreSql = null,
        FakeTimeProvider? reloj = null,
        Action<IServiceCollection>? configurarServicios = null)
        => new(cadenaConexionPostgreSql, reloj, configurarServicios);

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

    public static HttpClient CrearClienteConClaims(
        WebApplicationFactory<Program> fabrica,
        Guid usuarioId,
        IEnumerable<string>? roles = null,
        IEnumerable<string>? permisos = null,
        IEnumerable<string>? scopes = null,
        IEnumerable<KeyValuePair<string, string>>? claimsAdicionales = null)
    {
        ArgumentNullException.ThrowIfNull(fabrica);

        var cliente = fabrica.CreateClient();
        cliente.DefaultRequestHeaders.Add(HeaderSub, usuarioId.ToString());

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

        return cliente;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.UseSetting("Hangfire:Habilitado", "false");
        builder.UseSetting("Smtp:Habilitado", "false");
        builder.UseSetting("Mensajeria:Habilitada", "false");

        if (!string.IsNullOrWhiteSpace(_cadenaConexionPostgreSql))
        {
            builder.UseSetting("ConnectionStrings:Plataforma", _cadenaConexionPostgreSql);
        }

        builder.ConfigureTestServices(servicios =>
        {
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
        ReemplazarServicio(servicios, Substitute.For<IPublicadorAuditoria>());
        ReemplazarServicio(servicios, Substitute.For<IRegistradorFalloAuditoria>());
        ReemplazarServicio(servicios, Substitute.For<IRolRepository>());
        ReemplazarServicio(servicios, Substitute.For<IPermisoRepository>());
        ReemplazarServicio(servicios, Substitute.For<IUsuarioRepository>());
        ReemplazarServicio(servicios, Substitute.For<ISincronizadorRolesKeycloak>());

        var keycloakUsuarios = Substitute.For<ISincronizadorUsuariosKeycloak>();
        keycloakUsuarios.CrearUsuarioAsync(Arg.Any<SolicitudCreacionUsuarioKeycloak>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => new ResultadoUsuarioKeycloak(
                $"kc-sub-{callInfo.Arg<SolicitudCreacionUsuarioKeycloak>().UsuarioPlataformaId:N}"));
        ReemplazarServicio(servicios, keycloakUsuarios);

        ReemplazarServicio(servicios, Substitute.For<IValidadorProgramasClient>());
        ReemplazarServicio(servicios, Substitute.For<IPublicadorEventosPlataforma>());
        ReemplazarServicio(servicios, Substitute.For<INotificacionRepository>());
        ReemplazarServicio(servicios, Substitute.For<IConfiguracionRecordatorioRepository>());
        ReemplazarServicio(servicios, Substitute.For<IPlazoVigiladoRepository>());
        ReemplazarServicio(servicios, Substitute.For<IExpedienteDestinatarioRepository>());
        ReemplazarServicio(servicios, Substitute.For<IResolvedorUsuarioPostulante>());
        ReemplazarServicio(servicios, Substitute.For<IDirectorioPostulantesClient>());
        ReemplazarServicio(servicios, Substitute.For<ICalendarioProgramaClient>());
        ReemplazarServicio(servicios, Substitute.For<IRegistroRecordatorioRepository>());
        ReemplazarServicio(servicios, Substitute.For<IEventoIntegracionProcesadoRepository>());
        ReemplazarServicio(servicios, Substitute.For<IResolvedorDestinatarioCorreo>());
        ReemplazarServicio(servicios, Substitute.For<IResolvedorCoordinadoresPrograma>());
        ReemplazarServicio(servicios, Substitute.For<IServicioCorreoElectronico>());
        ReemplazarServicio(servicios, Substitute.For<IConsultaRepository>());
        ReemplazarServicio(servicios, Substitute.For<IDespachadorAvisoRespuestaOffline>());
        ReemplazarServicio(servicios, Substitute.For<IPeriodoAcademicoRepository>());
        ReemplazarServicio(servicios, Substitute.For<IVerificadorUsoPeriodoAcademico>());
        ReemplazarServicio(servicios, Substitute.For<IAutorizacionOtpRepository>());
        ReemplazarServicio(servicios, Substitute.For<IProveedorCodigoOtp>());

        var verificadorTitularidad = Substitute.For<IVerificadorTitularidadReferenciaClient>();
        verificadorTitularidad
            .VerificarTitularidadAsync(
                Arg.Any<TipoReferenciaConsulta>(),
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>())
            .Returns(new ResultadoVerificacionTitularidad(Existe: true, EsTitular: true, ProgramaId: Guid.Empty));
        ReemplazarServicio(servicios, verificadorTitularidad);

        var unitOfWork = Substitute.For<IUnitOfWork>();
        unitOfWork
            .EjecutarEnTransaccionAsync(Arg.Any<Func<CancellationToken, Task>>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => callInfo.Arg<Func<CancellationToken, Task>>()(callInfo.Arg<CancellationToken>()));
        ReemplazarServicio(servicios, unitOfWork);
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
