using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Becas.Application.Correlacion;
using Ascenso.Becas.Application.Excepciones;
using Ascenso.Becas.Application.Otorgamiento.Puertos;
using Ascenso.Becas.Domain.Desembolsos.Entidades;

namespace Ascenso.Becas.Infrastructure.Adapters.Clientes;

/// <summary>Contrato propuesto de MS-PRG para la cuenta de la universidad de la matrícula.</summary>
public sealed class CuentaInstitucionalProgramaClient(
    HttpClient cliente, ICorrelacionContexto correlacion) : ICuentaInstitucionalPrograma
{
    public async Task<string?> ObtenerSnapshotCifradoAsync(Guid programaBecaId,
        Guid periodoAcademicoId, Guid costoMatriculaReferenciaId, CancellationToken cancellationToken = default)
    {
        if (programaBecaId == Guid.Empty || periodoAcademicoId == Guid.Empty || costoMatriculaReferenciaId == Guid.Empty)
            throw NoDisponible();

        using var solicitud = SolicitudIntegracion.Crear(HttpMethod.Get,
            $"internal/v1/programas/{programaBecaId}/periodos/{periodoAcademicoId}/cuenta-institucional" +
            $"?costoMatriculaReferenciaId={costoMatriculaReferenciaId}", correlacion);
        try
        {
            using var respuesta = await cliente.SendAsync(solicitud, cancellationToken);
            if (respuesta.StatusCode != HttpStatusCode.OK)
                throw NoDisponible();

            var cuenta = await respuesta.Content.ReadFromJsonAsync<Respuesta>(
                SolicitudIntegracion.OpcionesJson, cancellationToken);
            if (cuenta is null || cuenta.ProgramaBecaId != programaBecaId
                || cuenta.PeriodoAcademicoId != periodoAcademicoId
                || cuenta.CostoMatriculaReferenciaId != costoMatriculaReferenciaId
                || cuenta.UniversidadAliadaId == Guid.Empty || !cuenta.Vigente
                || !Desembolso.EsSnapshotCifrado(cuenta.NumeroCuentaCifrado))
                throw NoDisponible();

            return cuenta.NumeroCuentaCifrado;
        }
        catch (Exception error) when (error is HttpRequestException or JsonException or InvalidOperationException
            || error is OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            throw NoDisponible();
        }
    }

    private static DependenciaNoDisponibleException NoDisponible()
        => new("MS-PRG: cuenta institucional");

    private sealed record Respuesta(Guid ProgramaBecaId, Guid PeriodoAcademicoId,
        Guid CostoMatriculaReferenciaId, Guid UniversidadAliadaId, bool Vigente, string? NumeroCuentaCifrado);
}
