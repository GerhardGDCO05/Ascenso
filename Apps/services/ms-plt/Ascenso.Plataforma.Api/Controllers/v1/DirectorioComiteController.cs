using System.ComponentModel.DataAnnotations;
using Ascenso.Plataforma.Api.Seguridad;
using Ascenso.Plataforma.Application.Identidad.Servicios;
using Ascenso.Plataforma.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Plataforma.Api.Controllers.v1;

[ApiController]
[Route("api/v1/directorio-comite")]
[Authorize(Policy = PoliticasPermisosPlataforma.DirectorioComite)]
[TypeFilter(typeof(FiltroSegundoFactorRequerido))]
public sealed class DirectorioComiteController(IDirectorioComite directorio, IUsuarioActual usuario) : ControllerBase
{
    public sealed record Consulta(Guid ProgramaId, [MaxLength(40)] string? Documento);

    [HttpPost("consultar")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<IReadOnlyList<PersonaComiteDto>>> Consultar(Consulta consulta, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(consulta);
        if (consulta.ProgramaId == Guid.Empty || !usuario.ProgramaIds.Contains(consulta.ProgramaId))
        {
            return Forbid();
        }

        return Ok(await directorio.ConsultarAsync(consulta.ProgramaId, consulta.Documento?.Trim(), ct));
    }
}
