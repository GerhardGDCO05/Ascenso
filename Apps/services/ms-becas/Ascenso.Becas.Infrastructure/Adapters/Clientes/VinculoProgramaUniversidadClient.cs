using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using Ascenso.Becas.Application.Correlacion;
using Ascenso.Becas.Application.Excepciones;
using Ascenso.Becas.Application.SeguimientoAcademico.Puertos;

namespace Ascenso.Becas.Infrastructure.Adapters.Clientes;

public sealed class VinculoProgramaUniversidadClient(
    HttpClient cliente, ICorrelacionContexto correlacion, bool habilitado) : IVinculoProgramaUniversidad
{
    public async Task<bool> VerificarAsync(Guid programaId, Guid universidadId, Guid usuarioId,
        CancellationToken cancellationToken = default)
    {
        if (!habilitado || programaId == Guid.Empty || universidadId == Guid.Empty || usuarioId == Guid.Empty)
            return false;

        using var solicitud = SolicitudIntegracion.Crear(HttpMethod.Get,
            $"internal/v1/programas/{programaId}/universidades/{universidadId}/vinculo", correlacion);
        try
        {
            using var respuesta = await cliente.SendAsync(solicitud, cancellationToken);
            if (respuesta.StatusCode == HttpStatusCode.NotFound)
                return false;
            if (respuesta.StatusCode != HttpStatusCode.OK)
                throw new DependenciaNoDisponibleException("MS-PRG: vínculo universitario");

            var cuerpo = await SolicitudIntegracion.LeerCuerpoAsync(respuesta, cancellationToken);
            var datos = JsonSerializer.Deserialize<Vinculo>(cuerpo, SolicitudIntegracion.OpcionesJson);
            return datos is
            {
                ProgramaEstado: "ACTIVO", UniversidadActiva: true,
                TieneConvenioVigente: true, VinculadaAlPrograma: true
            }
                && datos.ProgramaBecaId == programaId
                && datos.UniversidadAliadaId == universidadId
                && (datos.UsuarioEnlaceId is null || datos.UsuarioEnlaceId == usuarioId);
        }
        catch (Exception error) when (error is JsonException or HttpRequestException
            || error is OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            throw new DependenciaNoDisponibleException("MS-PRG: vínculo universitario", error);
        }
    }

    // Un null explícito permite enlaces de la institución. Omitir el campo no acredita esa política.
    private sealed record Vinculo(Guid ProgramaBecaId, Guid UniversidadAliadaId,
        string ProgramaEstado, bool UniversidadActiva, bool TieneConvenioVigente,
        bool VinculadaAlPrograma, [property: JsonRequired] Guid? UsuarioEnlaceId);
}
