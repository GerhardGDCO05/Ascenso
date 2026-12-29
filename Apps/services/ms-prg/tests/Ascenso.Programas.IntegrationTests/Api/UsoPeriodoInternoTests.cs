using System.Security.Claims;
using Ascenso.Programas.Api.Controllers.internalv1;
using Ascenso.Programas.Application.Programas.Abstracciones;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;

namespace Ascenso.Programas.IntegrationTests.Api;

public sealed class UsoPeriodoInternoTests
{
    [Theory]
    [InlineData("ms-plt-internal", "ascenso-api", true)]
    [InlineData("ms-bec-internal", "ascenso-api", false)]
    [InlineData("ascenso-web", "ascenso-api", false)]
    [InlineData("ms-plt-internal", "ms-bec", false)]
    public async Task SoloPlataformaConAudienciaValidaPuedeConsultar(string cliente, string audiencia, bool permitido)
    {
        var periodo = Guid.NewGuid();
        var lector = Substitute.For<IProgramaInternoReader>();
        lector.PeriodoEnUsoAsync(periodo, "2027-1", default).Returns(true);
        var controlador = new UsoPeriodoInternoController(lector)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(
                        [new Claim("client_id", cliente), new Claim("aud", audiencia)], "Prueba"))
                }
            }
        };

        var resultado = await controlador.Obtener(periodo, "2027-1", default);

        if (permitido)
        {
            resultado.Result.Should().BeOfType<OkObjectResult>().Which.Value.Should()
                .Be(new UsoPeriodoInternoController.UsoPeriodoDto(periodo, true));
        }
        else
        {
            resultado.Result.Should().BeOfType<ForbidResult>();
            await lector.DidNotReceiveWithAnyArgs().PeriodoEnUsoAsync(default, string.Empty, default);
        }
    }
}
