using Ascenso.Postulaciones.Domain.Consolidacion.Servicios;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Tests.ObjectMothers;
using FluentAssertions;

namespace Ascenso.Postulaciones.Domain.Tests.RF09_Consolidacion;

// RF-09 / RF-10 / RF-15: Regla pura compartida de adjudicabilidad de postulaciones.
public sealed class EvaluadorAdjudicabilidadTests
{
    // RF-15: Sin resultado consolidado la postulación no es adjudicable ni requiere lista de espera.
    [Fact]
    public void EsAdjudicable_CuandoResultadoEsNulo_RetornaFalse()
    {
        // Act
        var adjudicable = EvaluadorAdjudicabilidad.EsAdjudicable(null);
        var requiereLista = EvaluadorAdjudicabilidad.RequiereConsultarListaEspera(null);

        // Assert
        adjudicable.Should().BeFalse();
        requiereLista.Should().BeFalse();
    }

    // RF-09 / RF-15: Un ranking provisional nunca es adjudicable.
    [Fact]
    public void EsAdjudicable_CuandoRankingEsProvisional_RetornaFalse()
    {
        // Arrange
        var resultado = ResultadoConsolidadoMother.Provisional();

        // Act
        var adjudicable = EvaluadorAdjudicabilidad.EsAdjudicable(resultado);
        var requiereLista = EvaluadorAdjudicabilidad.RequiereConsultarListaEspera(resultado);

        // Assert
        adjudicable.Should().BeFalse();
        requiereLista.Should().BeFalse();
    }

    // RF-09 / RF-15: Ranking confirmado dentro de cupo es adjudicable sin consultar lista de espera.
    [Fact]
    public void EsAdjudicable_CuandoConfirmadoDentroDeCupo_RetornaTrue()
    {
        // Arrange
        var resultado = ResultadoConsolidadoMother.Confirmado(clasificacion: ClasificacionRanking.DentroDeCupo);

        // Act
        var adjudicable = EvaluadorAdjudicabilidad.EsAdjudicable(resultado);
        var requiereLista = EvaluadorAdjudicabilidad.RequiereConsultarListaEspera(resultado);

        // Assert
        adjudicable.Should().BeTrue();
        requiereLista.Should().BeFalse();
    }

    // RF-10 / RF-15: Lista de espera confirmada sin entrada promovida no es adjudicable.
    [Fact]
    public void EsAdjudicable_CuandoListaDeEsperaNoEstaPromovida_RetornaFalse()
    {
        // Arrange
        var resultado = ResultadoConsolidadoMother.Confirmado(clasificacion: ClasificacionRanking.ListaDeEspera);
        var enEspera = EntradaListaEsperaMother.EnEspera(resultado.ConvocatoriaId, postulacionId: resultado.PostulacionId);
        var elegiblePorVacante = EntradaListaEsperaMother.ElegiblePorVacante(resultado.ConvocatoriaId, postulacionId: resultado.PostulacionId);

        // Act & Assert
        EvaluadorAdjudicabilidad.RequiereConsultarListaEspera(resultado).Should().BeTrue();
        EvaluadorAdjudicabilidad.EsAdjudicable(resultado, entradaListaEspera: null).Should().BeFalse();
        EvaluadorAdjudicabilidad.EsAdjudicable(resultado, enEspera).Should().BeFalse();
        EvaluadorAdjudicabilidad.EsAdjudicable(resultado, elegiblePorVacante).Should().BeFalse();
    }

    // RF-10 / RF-15: Lista de espera confirmada y promovida sí es adjudicable.
    [Fact]
    public void EsAdjudicable_CuandoListaDeEsperaEstaPromovida_RetornaTrue()
    {
        // Arrange
        var resultado = ResultadoConsolidadoMother.Confirmado(clasificacion: ClasificacionRanking.ListaDeEspera);
        var promovida = EntradaListaEsperaMother.Promovida(resultado.ConvocatoriaId, postulacionId: resultado.PostulacionId);

        // Act
        var adjudicable = EvaluadorAdjudicabilidad.EsAdjudicable(resultado, promovida);

        // Assert
        adjudicable.Should().BeTrue();
    }
}
