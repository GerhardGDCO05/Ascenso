using Ascenso.Plataforma.Domain.Calendario.Enums;
using Ascenso.Plataforma.Domain.Calendario.Servicios;
using Ascenso.Plataforma.Domain.Excepciones;
using FluentAssertions;

namespace Ascenso.Plataforma.Domain.Tests.Calendario;

public sealed class MaquinaEstadosPeriodoAcademicoTests
{
    [Theory]
    [InlineData(EstadoPeriodo.Programado, EstadoPeriodo.Vigente, true)]
    [InlineData(EstadoPeriodo.Vigente, EstadoPeriodo.Finalizado, true)]
    [InlineData(EstadoPeriodo.Programado, EstadoPeriodo.Finalizado, false)]
    [InlineData(EstadoPeriodo.Vigente, EstadoPeriodo.Programado, false)]
    [InlineData(EstadoPeriodo.Finalizado, EstadoPeriodo.Programado, false)]
    [InlineData(EstadoPeriodo.Finalizado, EstadoPeriodo.Vigente, false)]
    [InlineData(EstadoPeriodo.Programado, EstadoPeriodo.Programado, false)]
    [InlineData(EstadoPeriodo.Vigente, EstadoPeriodo.Vigente, false)]
    [InlineData(EstadoPeriodo.Finalizado, EstadoPeriodo.Finalizado, false)]
    public void MatrizTransiciones_ValidaTodosLosPares(
        EstadoPeriodo origen,
        EstadoPeriodo destino,
        bool esperadoValido)
    {
        MaquinaEstadosPeriodoAcademico.EsTransicionValida(origen, destino)
            .Should().Be(esperadoValido);

        var accion = () => MaquinaEstadosPeriodoAcademico.ValidarTransicion(origen, destino, "2026-1");
        if (esperadoValido)
        {
            accion.Should().NotThrow();
        }
        else
        {
            accion.Should().Throw<TransicionPeriodoInvalidaException>();
        }
    }
}
