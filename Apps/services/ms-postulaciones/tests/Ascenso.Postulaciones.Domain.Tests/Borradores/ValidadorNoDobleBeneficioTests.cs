using Ascenso.Postulaciones.Domain.Borradores.Servicios;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces.Contratos;
using FluentAssertions;

namespace Ascenso.Postulaciones.Domain.Tests.Borradores;

public sealed class ValidadorNoDobleBeneficioTests
{
    [Fact]
    public void Debe_Permitir_Cuando_NoExistenBecasActivas()
    {
        var programa = new ProgramaBecaPolitica(Guid.NewGuid(), ModalidadCobertura.Total, false);

        var accion = () => ValidadorNoDobleBeneficio.Validar(programa, Guid.NewGuid(), []);

        accion.Should().NotThrow();
    }

    [Fact]
    public void Debe_IgnorarBecasQueNoEstanActivas()
    {
        var periodoId = Guid.NewGuid();
        var programa = new ProgramaBecaPolitica(Guid.NewGuid(), ModalidadCobertura.Total, false);
        var becas = new[]
        {
            new BecaActivaInformacion(Guid.NewGuid(), Guid.NewGuid(), periodoId, "CONCLUIDA", ModalidadCobertura.Total, false),
            new BecaActivaInformacion(Guid.NewGuid(), Guid.NewGuid(), periodoId, "REVOCADA", ModalidadCobertura.Parcial, false)
        };

        var accion = () => ValidadorNoDobleBeneficio.Validar(programa, periodoId, becas);

        accion.Should().NotThrow();
    }

    [Fact]
    public void Debe_LanzarDobleBeneficio_Cuando_TieneBecaTotalActivaYAplicaATotalEnOtroPeriodo()
    {
        var programa = new ProgramaBecaPolitica(Guid.NewGuid(), ModalidadCobertura.Total, true);
        var becas = new[]
        {
            new BecaActivaInformacion(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "ACTIVA", ModalidadCobertura.Total, true)
        };

        var accion = () => ValidadorNoDobleBeneficio.Validar(programa, Guid.NewGuid(), becas);

        accion.Should().Throw<DobleBeneficioException>()
            .Which.Message.Should().Contain("cobertura total");
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Debe_LanzarDobleBeneficio_Cuando_MismoPeriodoYSinAcumulacionMutua(
        bool acumulaBecaActiva,
        bool acumulaProgramaDestino)
    {
        var periodoId = Guid.NewGuid();
        var programa = new ProgramaBecaPolitica(Guid.NewGuid(), ModalidadCobertura.Parcial, acumulaProgramaDestino);
        var becas = new[]
        {
            new BecaActivaInformacion(Guid.NewGuid(), Guid.NewGuid(), periodoId, "ACTIVA", ModalidadCobertura.Parcial, acumulaBecaActiva)
        };

        var accion = () => ValidadorNoDobleBeneficio.Validar(programa, periodoId, becas);

        accion.Should().Throw<DobleBeneficioException>()
            .Which.Message.Should().Contain("acumulación");
    }

    [Fact]
    public void Debe_Permitir_Cuando_MismoPeriodoYAmbosPermitenAcumulacionYNoSonTotal()
    {
        var periodoId = Guid.NewGuid();
        var programa = new ProgramaBecaPolitica(Guid.NewGuid(), ModalidadCobertura.Parcial, true);
        var becas = new[]
        {
            new BecaActivaInformacion(Guid.NewGuid(), Guid.NewGuid(), periodoId, "ACTIVA", ModalidadCobertura.MontoFijo, true)
        };

        var accion = () => ValidadorNoDobleBeneficio.Validar(programa, periodoId, becas);

        accion.Should().NotThrow();
    }
}
