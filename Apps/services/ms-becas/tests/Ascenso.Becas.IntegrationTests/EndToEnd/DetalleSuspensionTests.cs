using System.Net;
using System.Net.Http.Json;
using Ascenso.Becas.Application.Otorgamiento.Dtos;
using Ascenso.Becas.Domain.Enums;
using Ascenso.Becas.Domain.Otorgamiento.ValueObjects;
using Ascenso.Becas.IntegrationTests.Persistencia;

namespace Ascenso.Becas.IntegrationTests.EndToEnd;

[Collection(ColeccionExtremoAExtremo.Nombre)]
public sealed class DetalleSuspensionTests(ExtremoAExtremoFixture fixture)
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SoloElTitularPuedeConsultarEntreBecariosLasCondicionesVigentes(bool indefinida)
    {
        var contexto = DatosPrueba.CrearContextoOperacion();
        var beca = DatosPrueba.CrearBecaActiva(DatosPrueba.CrearDatosBeca(), contexto);
        var inicio = DateOnly.FromDateTime(contexto.Fecha.UtcDateTime);
        DateOnly? revision = indefinida ? null : inicio.AddDays(30);
        var suspension = beca.Suspender(TipoSuspensionBeca.Manual,
            "Falta constancia de inscripción", "Entregar la constancia vigente",
            inicio, revision, indefinida, new ContextoOperacion(contexto.UsuarioAutorId,
                Guid.CreateVersion7(), contexto.Fecha, "Suspensión autorizada"));
        await using var db = fixture.CrearContexto();
        db.Becas.Add(beca);
        await db.SaveChangesAsync();

        using var fabrica = new FabricaApiExtremoAExtremo(fixture);
        using var titular = CrearBecario(beca.PostulanteEstudianteId);
        using var ajeno = CrearBecario(Guid.CreateVersion7());
        var ruta = $"/api/v1/becas/{beca.Id}";
        using var denegada = await ajeno.GetAsync(ruta);
        Assert.Equal(HttpStatusCode.Forbidden, denegada.StatusCode);
        Assert.DoesNotContain(suspension.MotivoSuspension, await denegada.Content.ReadAsStringAsync());

        using var respuesta = await titular.GetAsync(ruta);
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.True(respuesta.Headers.CacheControl?.NoStore);
        var detalle = await respuesta.Content.ReadFromJsonAsync<BecaDto>();
        Assert.Equal(new SuspensionVigenteDto(suspension.Id, suspension.MotivoSuspension,
            suspension.RequisitosParaReanudar, inicio, revision, indefinida, "MANUAL"), detalle?.SuspensionVigente);

        beca.Reactivar(new ContextoOperacion(contexto.UsuarioAutorId, Guid.CreateVersion7(),
            contexto.Fecha.AddDays(1), "Constancia comprobada"));
        await db.SaveChangesAsync();
        var reanudada = await titular.GetFromJsonAsync<BecaDto>(ruta);
        Assert.NotNull(reanudada);
        Assert.Null(reanudada.SuspensionVigente);

        HttpClient CrearBecario(Guid postulanteId)
        {
            var cliente = fabrica.CreateClient();
            cliente.DefaultRequestHeaders.Add("X-Test-Roles", "BECARIO");
            cliente.DefaultRequestHeaders.Add("X-Test-Postulante", postulanteId.ToString());
            return cliente;
        }
    }
}
