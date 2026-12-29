using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Interfaces;
using Ascenso.Plataforma.Infrastructure.Adapters.Programas;
using Ascenso.Plataforma.Infrastructure.Adapters.Referencias;
using Ascenso.Plataforma.Infrastructure.Adapters.Seguridad;

namespace Ascenso.Plataforma.Infrastructure.Adapters.Calendario;

/// <summary>RF-38. Solo dos respuestas negativas válidas permiten eliminar un periodo programado.</summary>
internal sealed class VerificadorUsoPeriodoAcademicoHttp(
    IHttpClientFactory clientes,
    ProveedorServiceTokenPlataforma tokens,
    IPeriodoAcademicoRepository periodos,
    OpcionesProgramasExternos programas,
    OpcionesReferenciasExternas referencias) : IVerificadorUsoPeriodoAcademico
{
    private const string Mensaje = "No se pudo verificar el uso del periodo en Programas y Becas. Inténtalo de nuevo más tarde.";

    public async Task<bool> TieneRegistrosAsociadosAsync(Guid periodoAcademicoId, CancellationToken ct = default)
    {
        var becas = referencias.Becas;
        if (!programas.Habilitado || !programas.UsaServiceToken || !becas.Habilitado || !becas.UsaServiceToken)
        {
            throw new DependenciaNoDisponibleException(Mensaje);
        }

        var periodo = await periodos.ObtenerPorIdSoloLecturaAsync(periodoAcademicoId, ct)
            ?? throw new DependenciaNoDisponibleException(Mensaje);
        var codigo = Uri.EscapeDataString(periodo.Codigo);
        try
        {
            var token = await tokens.ObtenerTokenAsync(ct);
            return await ConsultarAsync(programas.UrlBase, programas.TimeoutSegundos,
                    $"programas/periodos/{periodoAcademicoId:D}/uso?codigo={codigo}", periodoAcademicoId, token, ct)
                || await ConsultarAsync(becas.UrlBase, becas.TimeoutSegundos,
                    $"becas/periodos/{periodoAcademicoId:D}/uso", periodoAcademicoId, token, ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or NotSupportedException or FormatException
            || (ex is OperationCanceledException && !ct.IsCancellationRequested))
        {
            throw new DependenciaNoDisponibleException(Mensaje);
        }
    }

    private async Task<bool> ConsultarAsync(string urlBase, int segundos, string ruta, Guid id, string token, CancellationToken ct)
    {
        if (!Uri.TryCreate($"{urlBase.TrimEnd('/')}/internal/v1/{ruta}", UriKind.Absolute, out var uri)
            || uri.Scheme is not ("https" or "http"))
        {
            throw new DependenciaNoDisponibleException(Mensaje);
        }

        using var cliente = clientes.CreateClient(nameof(VerificadorUsoPeriodoAcademicoHttp));
        cliente.Timeout = TimeSpan.FromSeconds(segundos);
        using var solicitud = new HttpRequestMessage(HttpMethod.Get, uri);
        solicitud.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var respuesta = await cliente.SendAsync(solicitud, ct);
        if (respuesta.StatusCode == HttpStatusCode.Unauthorized)
        {
            tokens.Invalidar();
        }

        if (respuesta.StatusCode != HttpStatusCode.OK)
        {
            throw new DependenciaNoDisponibleException(Mensaje);
        }

        var uso = await respuesta.Content.ReadFromJsonAsync<UsoPeriodoDto>(ct);
        return uso?.PeriodoAcademicoId == id && uso.EnUso.HasValue
            ? uso.EnUso.Value
            : throw new DependenciaNoDisponibleException(Mensaje);
    }

    private sealed record UsoPeriodoDto(Guid PeriodoAcademicoId, bool? EnUso);
}
