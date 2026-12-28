using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using Ascenso.Plataforma.Application.Comunicaciones.Comandos.EnviarRecordatoriosPlazosBecario;
using Ascenso.Plataforma.Application.Comunicaciones.Comandos.EnviarRecordatoriosPreventivos;
using Ascenso.Plataforma.Application.Comunicaciones.Interfaces;
using Ascenso.Plataforma.Application.Comunicaciones.Opciones;
using Ascenso.Plataforma.Application.Comunicaciones.Servicios;
using Ascenso.Plataforma.Domain.Comunicaciones.Entidades;
using Ascenso.Plataforma.Domain.Comunicaciones.Enums;
using Ascenso.Plataforma.Domain.Interfaces;
using Ascenso.Plataforma.Infrastructure.Adapters.Correo;
using Ascenso.Plataforma.Infrastructure.Trabajos;
using Ascenso.Plataforma.IntegrationTests.Compartido;
using FluentAssertions;
using Hangfire;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Ascenso.Plataforma.IntegrationTests.RF31_ComunicacionComite;

// RF-31 (HU 31.1 / HU 31.2): Adaptador SMTP sobre servidor falso en proceso, fallback no-op y job Hangfire.
public sealed class SmtpYTrabajoRecordatoriosTests
{
    // HU 31.1 (RF-31): ConstruirMensaje arma remitente, destinatario, asunto y cuerpo UTF-8 y rechaza correo vacío.
    [Fact]
    public void ServicioCorreoSmtp_ConstruirMensaje_ConfiguraCabecerasYRechazaDestinatarioVacio()
    {
        // Arrange
        var opciones = new OpcionesSmtp
        {
            RemitenteDireccion = "alertas@ascenso.edu",
            RemitenteNombre = "Comité ASCENSO"
        };

        // Act
        using var mensaje = ServicioCorreoSmtp.ConstruirMensaje(
            opciones,
            "evaluador@ascenso.edu",
            "Nuevas postulaciones asignadas",
            "Expedientes: EXP-001.");
        var accionVacio = () => ServicioCorreoSmtp.ConstruirMensaje(opciones, " ", "Asunto", "Cuerpo");

        // Assert
        mensaje.From!.Address.Should().Be("alertas@ascenso.edu");
        mensaje.From.DisplayName.Should().Be("Comité ASCENSO");
        mensaje.To.Should().ContainSingle(t => t.Address == "evaluador@ascenso.edu");
        mensaje.Subject.Should().Be("Nuevas postulaciones asignadas");
        mensaje.Body.Should().Be("Expedientes: EXP-001.");
        mensaje.IsBodyHtml.Should().BeFalse();
        accionVacio.Should().Throw<ArgumentException>();
    }

    // HU 31.1 (RF-31): ServicioCorreoSmtp envía correctamente un correo a un servidor SMTP TCP mínimo en loopback.
    [Fact]
    public async Task ServicioCorreoSmtp_EnviarAsync_CompletaTransaccionConServidorSmtpEnProceso()
    {
        // Arrange (servidor SMTP mínimo en loopback sin puertos fijos)
        using var servidorSmtp = ServidorSmtpFalso.Iniciar();

        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Smtp:Habilitado"] = "true",
                ["Smtp:Host"] = "127.0.0.1",
                ["Smtp:Puerto"] = servidorSmtp.Puerto.ToString(CultureInfo.InvariantCulture),
                ["Smtp:UsarSsl"] = "false",
                ["Smtp:RemitenteDireccion"] = "no-reply@ascenso.edu",
                ["Smtp:RemitenteNombre"] = "ASCENSO"
            })
            .Build();
        var opciones = OpcionesSmtp.Leer(configuracion);
        var sut = new ServicioCorreoSmtp(opciones, NullLogger<ServicioCorreoSmtp>.Instance);

        // Act
        await sut.EnviarAsync("evaluador@ascenso.edu", "Recordatorio comité", "Tiene 2 pendientes.");
        await servidorSmtp.EsperarFinalizacionAsync(TimeSpan.FromSeconds(5));

        // Assert
        servidorSmtp.ComandosRecibidos.Should().Contain(c => c.Contains("MAIL FROM:<no-reply@ascenso.edu>", StringComparison.OrdinalIgnoreCase));
        servidorSmtp.ComandosRecibidos.Should().Contain(c => c.Contains("RCPT TO:<evaluador@ascenso.edu>", StringComparison.OrdinalIgnoreCase));
        servidorSmtp.ComandosRecibidos.Should().Contain("DATA");
    }

    // HU 31.1 (RF-31): ServicioCorreoSinOperacion completa sin fallar cuando Smtp:Habilitado=false.
    [Fact]
    public async Task ServicioCorreoSinOperacion_EnviarAsync_CompletaSinError()
    {
        // Arrange
        var sut = new ServicioCorreoSinOperacion(NullLogger<ServicioCorreoSinOperacion>.Instance);

        // Act
        var accion = () => sut.EnviarAsync("evaluador@ascenso.edu", "Asunto", "Cuerpo");

        // Assert
        await accion.Should().NotThrowAsync();
    }

    // HU 31.2 (RF-31) y HU-30A (RF-30): EnviarRecordatoriosPreventivosJob usa la cola background-low y delega
    // al handler del comité y al de plazos del postulante y becario.
    [Fact]
    public async Task EnviarRecordatoriosPreventivosJob_EjecutarAsync_DelegaAlHandlerEnColaBackgroundLow()
    {
        // Arrange
        var plazoRepo = Substitute.For<IPlazoVigiladoRepository>();
        plazoRepo.ListarPendientesVigentesAsync(Arg.Any<TipoPlazoVencimiento>(), Arg.Any<DateOnly>(), Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<PlazoVigilado>)[]);

        var servicios = new ServiceCollection();
        servicios.AddScoped(_ => plazoRepo);
        servicios.AddScoped(_ => Substitute.For<IConfiguracionRecordatorioRepository>());
        servicios.AddScoped(_ => Substitute.For<IRegistroRecordatorioRepository>());
        servicios.AddScoped(_ => Substitute.For<INotificacionRepository>());
        servicios.AddScoped(_ => Substitute.For<IUnitOfWork>());
        servicios.AddScoped(_ => Substitute.For<IResolvedorDestinatarioCorreo>());
        servicios.AddScoped(_ => Substitute.For<IServicioCorreoElectronico>());
        servicios.AddScoped(_ => Substitute.For<IResolvedorUsuarioPostulante>());
        servicios.AddSingleton(new OpcionesComunicaciones());
        servicios.AddSingleton<ConstructorMensajeComite>();
        servicios.AddSingleton<TimeProvider>(new FakeTimeProvider(new DateTimeOffset(2026, 11, 10, 12, 0, 0, TimeSpan.Zero)));
        servicios.AddScoped<EnviarRecordatoriosPreventivosCommandHandler>();
        servicios.AddScoped<EnviarRecordatoriosPlazosBecarioCommandHandler>();
        servicios.AddScoped<EnviarRecordatoriosPreventivosJob>();

        await using var provider = servicios.BuildServiceProvider();
        var job = provider.GetRequiredService<EnviarRecordatoriosPreventivosJob>();
        var queueAttr = typeof(EnviarRecordatoriosPreventivosJob)
            .GetMethod(nameof(EnviarRecordatoriosPreventivosJob.EjecutarAsync))!
            .GetCustomAttribute<QueueAttribute>();

        // Act
        var resumen = await job.EjecutarAsync(CancellationToken.None);

        // Assert
        queueAttr.Should().NotBeNull();
        queueAttr!.Queue.Should().Be("background-low");
        resumen.Enviados.Should().Be(0);
        resumen.OmitidosPorIdempotencia.Should().Be(0);
        await plazoRepo.Received(1).ListarPendientesVigentesAsync(
            TipoPlazoVencimiento.EvaluacionComite, Arg.Any<DateOnly>(), Arg.Any<CancellationToken>());
        await plazoRepo.Received(1).ListarPendientesVigentesAsync(
            TipoPlazoVencimiento.SolicitudRenovacion, Arg.Any<DateOnly>(), Arg.Any<CancellationToken>());
    }

    private sealed class ServidorSmtpFalso : IDisposable
    {
        private readonly TcpListener _listener;
        private readonly Task _tareaServidor;

        private ServidorSmtpFalso(TcpListener listener, List<string> comandosRecibidos, Task tareaServidor)
        {
            _listener = listener;
            ComandosRecibidos = comandosRecibidos;
            _tareaServidor = tareaServidor;
            Puerto = ((IPEndPoint)listener.LocalEndpoint).Port;
        }

        public int Puerto { get; }

        public IReadOnlyList<string> ComandosRecibidos { get; }

        public static ServidorSmtpFalso Iniciar()
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            var comandos = new List<string>();
            var tarea = Task.Run(() => AtenderSesionAsync(listener, comandos));
            return new ServidorSmtpFalso(listener, comandos, tarea);
        }

        public Task EsperarFinalizacionAsync(TimeSpan timeout) => _tareaServidor.WaitAsync(timeout);

        public void Dispose() => _listener.Dispose();

        private static async Task AtenderSesionAsync(TcpListener listener, List<string> comandosRecibidos)
        {
            using var cliente = await listener.AcceptTcpClientAsync();
            await using var stream = cliente.GetStream();
            using var lector = new StreamReader(stream, Encoding.ASCII, leaveOpen: true);
            await using var escritor = new StreamWriter(stream, Encoding.ASCII, leaveOpen: true)
            {
                NewLine = "\r\n",
                AutoFlush = true
            };

            await escritor.WriteLineAsync("220 localhost SMTP fake");
            while (await lector.ReadLineAsync() is { } linea)
            {
                comandosRecibidos.Add(linea);
                if (linea.StartsWith("EHLO", StringComparison.OrdinalIgnoreCase)
                    || linea.StartsWith("HELO", StringComparison.OrdinalIgnoreCase)
                    || linea.StartsWith("MAIL FROM", StringComparison.OrdinalIgnoreCase)
                    || linea.StartsWith("RCPT TO", StringComparison.OrdinalIgnoreCase))
                {
                    await escritor.WriteLineAsync("250 OK");
                }
                else if (linea.Equals("DATA", StringComparison.OrdinalIgnoreCase))
                {
                    await escritor.WriteLineAsync("354 End data with <CR><LF>.<CR><LF>");
                    while (await lector.ReadLineAsync() is { } cuerpo && cuerpo != ".")
                    {
                    }

                    await escritor.WriteLineAsync("250 Queued");
                }
                else if (linea.Equals("QUIT", StringComparison.OrdinalIgnoreCase))
                {
                    await escritor.WriteLineAsync("221 Bye");
                    break;
                }
            }
        }
    }
}
