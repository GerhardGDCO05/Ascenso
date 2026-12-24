using System.Net;
using System.Text;
using Ascenso.Becas.Domain.Ports;
using Ascenso.Becas.Infrastructure.Adapters.Archivos;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Becas.IntegrationTests.Archivos;

public sealed class FirebaseStorageEmulatorTests
{
    [FirebaseStorageEmulatorFact]
    public async Task Debe_SubirLeerYEliminarUnArchivo_ContraElEmuladorConfigurado()
    {
        var host = Environment.GetEnvironmentVariable("FIREBASE_STORAGE_EMULATOR_HOST");

        var bucket = Environment.GetEnvironmentVariable("FIREBASE_STORAGE_BUCKET");

        if (string.IsNullOrWhiteSpace(bucket))
        {
            throw new InvalidOperationException(
                "FIREBASE_STORAGE_BUCKET es obligatorio para probar Firebase Storage Emulator.");
        }

        var publicHost = Environment.GetEnvironmentVariable("FIREBASE_STORAGE_EMULATOR_PUBLIC_HOST");
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Storage:Provider"] = "Firebase",
                ["Storage:Firebase:Bucket"] = bucket,
                ["Storage:Firebase:EmulatorHost"] = host,
                ["Storage:Firebase:EmulatorPublicHost"] = publicHost
            })
            .Build();
        var servicios = new ServiceCollection();
        servicios.AgregarArchivos(configuracion);

        using var proveedor = servicios.BuildServiceProvider();
        var almacenamiento = proveedor.GetRequiredService<IAlmacenamientoArchivos>();
        var ruta = $"pruebas-emulador/{Guid.CreateVersion7():N}/comprobante.pdf";
        var contenido = Encoding.UTF8.GetBytes("%PDF-1.7 Firebase Storage Emulator");
        var archivo = await almacenamiento.SubirAsync(
            new MemoryStream(contenido),
            "application/pdf",
            ruta);
        var urlLectura = await almacenamiento.ResolverUrlLecturaAsync(archivo.Url);

        using var clienteHttp = new HttpClient();
        var contenidoLeido = await clienteHttp.GetByteArrayAsync(urlLectura);

        contenidoLeido.Should().Equal(contenido);

        await almacenamiento.EliminarAsync(archivo.Url);

        using var respuestaTrasEliminar = await clienteHttp.GetAsync(urlLectura);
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
