using Ascenso.Postulaciones.Domain.Enums;
using FluentAssertions;

namespace Ascenso.Postulaciones.Domain.Tests.Borradores;

public sealed class EnumsBorradorTests
{
    [Theory]
    [InlineData(EstadoBorrador.EnProgreso, "EN_PROGRESO")]
    [InlineData(EstadoBorrador.Enviado, "ENVIADO")]
    [InlineData(EstadoBorrador.Descartado, "DESCARTADO")]
    public void Debe_TraducirEstadoBorrador_Cuando_CodigoEsValido(
        EstadoBorrador estado,
        string codigoEsperado)
    {
        estado.ACodigo().Should().Be(codigoEsperado);
        CodigoEnum.DesdeCodigo<EstadoBorrador>(codigoEsperado).Should().Be(estado);
    }

    [Theory]
    [InlineData(ModalidadCobertura.Total, "TOTAL")]
    [InlineData(ModalidadCobertura.Parcial, "PARCIAL")]
    [InlineData(ModalidadCobertura.MontoFijo, "MONTO_FIJO")]
    public void Debe_TraducirModalidadCobertura_Cuando_CodigoEsValido(
        ModalidadCobertura modalidad,
        string codigoEsperado)
    {
        modalidad.ACodigo().Should().Be(codigoEsperado);
        CodigoEnum.DesdeCodigo<ModalidadCobertura>(codigoEsperado).Should().Be(modalidad);
    }
}
