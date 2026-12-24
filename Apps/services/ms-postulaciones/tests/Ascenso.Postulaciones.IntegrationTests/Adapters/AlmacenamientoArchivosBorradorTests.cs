using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Infrastructure;
using Ascenso.Postulaciones.Infrastructure.Adapters.Almacenamiento;
using Ascenso.Postulaciones.IntegrationTests.Compartido;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Ascenso.Postulaciones.IntegrationTests.Adapters;

public sealed class AlmacenamientoArchivosBorradorTests : IDisposable
{
    private readonly string _directorioTemporal = Path.Combine(
        Path.GetTempPath(),
        $"ascenso-pos-tests-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_directorioTemporal))
        {
            Directory.Delete(_directorioTemporal, recursive: true);
        }
    }

    [Fact]
    public async Task AlmacenamientoLocal_SubirPrevisualizarYEliminar_OperaSobreDiscoConUrlTemporal()
    {
        var ahora = new DateTimeOffset(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);
        var adaptador = new AlmacenamientoLocalArchivosBorrador(
            new OpcionesAlmacenamientoBorrador
            {
                Proveedor = OpcionesAlmacenamientoBorrador.ProveedorLocal,
                Local = new OpcionesAlmacenamientoLocalBorrador
                {
                    RutaBase = _directorioTemporal,
                    UrlBase = "https://files.ascenso.local"
                }
            },
            new FakeTimeProvider(ahora));

        using var contenido = new MemoryStream("%PDF-1.7 test"u8.ToArray());
        var almacenado = await adaptador.SubirAsync(contenido, "application/pdf", "borradores/1/notas.pdf");

        almacenado.RutaAlmacenamiento.Should().Be("borradores/1/notas.pdf");
        almacenado.TamanioBytes.Should().Be(13);
        almacenado.HashSha256.Should().HaveLength(64);
        File.Exists(Path.Combine(_directorioTemporal, "borradores", "1", "notas.pdf")).Should().BeTrue();

        var url = await adaptador.GenerarUrlFirmadaLecturaAsync(
            almacenado.RutaAlmacenamiento,
            TimeSpan.FromMinutes(15));
        url.Url.Should().StartWith("https://files.ascenso.local/borradores/1/notas.pdf?exp=");
        url.ExpiraEn.Should().Be(new DateTimeOffset(2026, 12, 5, 12, 15, 0, TimeSpan.Zero));

        var lectura = await adaptador.AbrirLecturaAsync(almacenado.RutaAlmacenamiento);
        lectura.Should().NotBeNull();
        using (var lector = new StreamReader(lectura!.Contenido))
        {
            (await lector.ReadToEndAsync()).Should().Be("%PDF-1.7 test");
        }
        lectura.TamanioBytes.Should().Be(13);

        var inexistente = await adaptador.AbrirLecturaAsync("borradores/no-existe.pdf");
        inexistente.Should().BeNull();

        await adaptador.EliminarAsync(almacenado.RutaAlmacenamiento);
        File.Exists(Path.Combine(_directorioTemporal, "borradores", "1", "notas.pdf")).Should().BeFalse();
    }

    [Fact]
    public async Task AlmacenamientoFirebase_SubirPrevisualizarYEliminar_UsaBucketPrivadoYUrlFirmada()
    {
        var ahora = new DateTimeOffset(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);
        var objetos = Substitute.For<IAlmacenObjetosFirebaseBorrador>();
        objetos.CrearUrlFirmadaLecturaAsync(
                "ascenso-bucket",
                "borradores/1/notas.pdf",
                TimeSpan.FromMinutes(15),
                Arg.Any<CancellationToken>())
            .Returns("https://storage.googleapis.com/ascenso-bucket/borradores/1/notas.pdf?X-Goog-Signature=abc");

        var adaptador = new AlmacenamientoFirebaseArchivosBorrador(
            objetos,
            new OpcionesAlmacenamientoBorrador
            {
                Proveedor = OpcionesAlmacenamientoBorrador.ProveedorFirebase,
                Firebase = new OpcionesAlmacenamientoFirebaseBorrador { Bucket = "ascenso-bucket" }
            },
            new FakeTimeProvider(ahora));

        using var contenido = new MemoryStream("%PDF-1.7 test"u8.ToArray());
        var almacenado = await adaptador.SubirAsync(contenido, "application/pdf", "borradores/1/notas.pdf");

        almacenado.RutaAlmacenamiento.Should().Be("gs://ascenso-bucket/borradores/1/notas.pdf");
        almacenado.TamanioBytes.Should().Be(13);

        var url = await adaptador.GenerarUrlFirmadaLecturaAsync(
            almacenado.RutaAlmacenamiento,
            TimeSpan.FromMinutes(15));
        url.Url.Should().Contain("X-Goog-Signature=abc");
        url.ExpiraEn.Should().Be(new DateTimeOffset(2026, 12, 5, 12, 15, 0, TimeSpan.Zero));

        objetos.DescargarAsync(
                "ascenso-bucket",
                "borradores/1/notas.pdf",
                Arg.Any<Stream>(),
                Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                var destino = callInfo.Arg<Stream>();
                destino.Write("%PDF-1.7 firebase"u8);
                return Task.FromResult(true);
            });

        var lectura = await adaptador.AbrirLecturaAsync(almacenado.RutaAlmacenamiento);
        lectura.Should().NotBeNull();
        using (var lector = new StreamReader(lectura!.Contenido))
        {
            (await lector.ReadToEndAsync()).Should().Be("%PDF-1.7 firebase");
        }

        await adaptador.EliminarAsync(almacenado.RutaAlmacenamiento);
        await objetos.Received(1).EliminarAsync(
            "ascenso-bucket",
            "borradores/1/notas.pdf",
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AlmacenamientoFirebaseConEmulador_UsaUrlLocalSinFirmar()
    {
        var objetos = Substitute.For<IAlmacenObjetosFirebaseBorrador>();
        var adaptador = new AlmacenamientoFirebaseArchivosBorrador(
            objetos,
            new OpcionesAlmacenamientoBorrador
            {
                Proveedor = OpcionesAlmacenamientoBorrador.ProveedorFirebase,
                Firebase = new OpcionesAlmacenamientoFirebaseBorrador
                {
                    Bucket = "ascenso-dev.firebasestorage.app",
                    EmulatorHost = "127.0.0.1:9199",
                    EmulatorPublicHost = "localhost:9199"
                }
            },
            new FakeTimeProvider(new DateTimeOffset(2026, 12, 5, 12, 0, 0, TimeSpan.Zero)));

        var url = await adaptador.GenerarUrlFirmadaLecturaAsync(
            "gs://ascenso-dev.firebasestorage.app/borradores/1/notas.pdf",
            TimeSpan.FromMinutes(15));

        url.Url.Should().Be(
            "http://localhost:9199/v0/b/ascenso-dev.firebasestorage.app/o/borradores%2F1%2Fnotas.pdf?alt=media");
        url.ExpiraEn.Should().Be(new DateTimeOffset(2026, 12, 5, 12, 15, 0, TimeSpan.Zero));
        await objetos.DidNotReceive().CrearUrlFirmadaLecturaAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<TimeSpan>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public void InfraestructuraDI_ConProveedorLocal_ResuelveAlmacenamientoLocal()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Almacenamiento:Proveedor"] = "Local",
                ["Almacenamiento:Local:RutaBase"] = _directorioTemporal
            })
            .Build();

        var servicios = new ServiceCollection();
        servicios.AddSingleton<TimeProvider>(new FakeTimeProvider());
        servicios.AgregarInfraestructuraPostulaciones(
            "Host=localhost;Database=ascenso_postulaciones;Username=postgres;Password=postgres",
            config);

        using var provider = servicios.BuildServiceProvider();
        provider.GetRequiredService<IAlmacenamientoArchivosBorrador>()
            .Should().BeOfType<AlmacenamientoLocalArchivosBorrador>();
    }

    [Fact]
    public void InfraestructuraDI_ConHostPublicoSinEmulador_FallaExplicitamente()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Almacenamiento:Proveedor"] = "Firebase",
                ["Almacenamiento:Firebase:Bucket"] = "bucket-pruebas",
                ["Almacenamiento:Firebase:EmulatorPublicHost"] = "127.0.0.1:9199"
            })
            .Build();

        var servicios = new ServiceCollection();

        var accion = () => servicios.AgregarInfraestructuraPostulaciones(
            "Host=localhost;Database=ascenso_postulaciones;Username=postgres;Password=postgres",
            config);

        accion.Should()
            .Throw<InvalidOperationException>()
            .WithMessage("*requiere configurar también el host del emulador*");
    }
}
