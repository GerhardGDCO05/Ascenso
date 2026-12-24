using System.Net;
using System.Text;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Infrastructure;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Postulaciones.IntegrationTests.Adapters;

public sealed class FirebaseStorageEmulatorTests
{
    [FirebaseStorageEmulatorFact]
    public async Task Debe_SubirLeerYEliminarUnArchivo_ContraElEmuladorConfigurado()
    {
        var host = Environment.GetEnvironmentVariable("FIREBASE_STORAGE_EMULATOR_HOST");
        var bucket = Environment.GetEnvironmentVariable("FIREBASE_STORAGE_BUCKET");

        if (string.IsNullOrWhiteSpace(host))
        {
            throw new InvalidOperationException(
                "FIREBASE_STORAGE_EMULATOR_HOST es obligatorio para probar Firebase Storage Emulator.");
        }

        if (string.IsNullOrWhiteSpace(bucket))
        {
            throw new InvalidOperationException(
                "FIREBASE_STORAGE_BUCKET es obligatorio para probar Firebase Storage Emulator.");
        }

        var publicHost = Environment.GetEnvironmentVariable("FIREBASE_STORAGE_EMULATOR_PUBLIC_HOST");
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Almacenamiento:Proveedor"] = "Firebase",
                ["Almacenamiento:Firebase:Bucket"] = bucket,
                ["Almacenamiento:Firebase:EmulatorHost"] = host,
                ["Almacenamiento:Firebase:EmulatorPublicHost"] = publicHost
            })
            .Build();
        var servicios = new ServiceCollection();
        servicios.AgregarInfraestructuraPostulaciones(
            "Host=localhost;Database=ascenso_postulaciones;Username=postgres;Password=postgres",
            configuracion);

        using var proveedor = servicios.BuildServiceProvider();
        var almacenamiento = proveedor.GetRequiredService<IAlmacenamientoArchivosBorrador>();
        var ruta = $"pruebas-emulador/{Guid.NewGuid():N}/comprobante.pdf";
        var contenido = Encoding.UTF8.GetBytes("%PDF-1.7 Firebase Storage Emulator");
        var archivo = await almacenamiento.SubirAsync(
            new MemoryStream(contenido),
            "application/pdf",
            ruta);
        var urlLectura = await almacenamiento.GenerarUrlFirmadaLecturaAsync(
            archivo.RutaAlmacenamiento,
            TimeSpan.FromMinutes(15));

        using var clienteHttp = new HttpClient();
        var contenidoLeido = await clienteHttp.GetByteArrayAsync(urlLectura.Url);
        contenidoLeido.Should().Equal(contenido);

        var lectura = await almacenamiento.AbrirLecturaAsync(archivo.RutaAlmacenamiento);
        lectura.Should().NotBeNull();
        await using (lectura!.Contenido)
        {
            using var memoria = new MemoryStream();
            await lectura.Contenido.CopyToAsync(memoria);
            memoria.ToArray().Should().Equal(contenido);
        }

        await almacenamiento.EliminarAsync(archivo.RutaAlmacenamiento);
        using var respuestaTrasEliminar = await clienteHttp.GetAsync(urlLectura.Url);
        respuestaTrasEliminar.StatusCode.Should().NotBe(HttpStatusCode.OK);
    }
}

public sealed class FirebaseStorageEmulatorFactAttribute : FactAttribute
{
    public FirebaseStorageEmulatorFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(
                Environment.GetEnvironmentVariable("FIREBASE_STORAGE_EMULATOR_HOST")))
        {
            Skip = "Configura FIREBASE_STORAGE_EMULATOR_HOST para ejecutar la prueba contra Firebase Storage Emulator.";
        }
    }
}
