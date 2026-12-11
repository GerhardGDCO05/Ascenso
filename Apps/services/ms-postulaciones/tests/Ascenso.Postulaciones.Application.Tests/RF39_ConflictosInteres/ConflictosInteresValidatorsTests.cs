using Ascenso.Postulaciones.Application.ConflictosInteres.Comandos.AsignarDelegadoConflictoInteres;
using Ascenso.Postulaciones.Application.ConflictosInteres.Comandos.RegistrarConflictoInteres;
using Ascenso.Postulaciones.Application.ConflictosInteres.Consultas.ListarConflictosInteres;
using Ascenso.Postulaciones.Application.ConflictosInteres.Consultas.ObtenerConflictosInteresPostulacion;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.ConflictosInteres.Agregados;
using Ascenso.Postulaciones.Domain.Enums;
using FluentAssertions;

namespace Ascenso.Postulaciones.Application.Tests.RF39_ConflictosInteres;

// RF-39 (HU 39.1 y HU 39.2): Validadores FluentValidation de comandos y consultas de conflictos de interés.
public sealed class ConflictosInteresValidatorsTests
{
    private const string CodigoValidacionFallida = "VALIDACION_FALLIDA";

    // HU 39.1 (RF-39): Un comando de registro con motivo en límites válidos, rol válido e IP dentro de 45 caracteres es válido.
    [Theory]
    [InlineData(ConflictoInteres.LongitudMinimaMotivo, null, null)]
    [InlineData(ConflictoInteres.LongitudMaximaMotivo, RolConflicto.Evaluador, "203.0.113.7")]
    [InlineData(30, RolConflicto.Coordinador, "   ")]
    public void RegistrarValidator_ConComandoValido_ApruebaValidacion(
        int longitudMotivo,
        RolConflicto? rolSolicitado,
        string? ipOrigen)
    {
        // Arrange
        var validator = new RegistrarConflictoInteresCommandValidator();
        var comando = new RegistrarConflictoInteresCommand(
            UuidV7.Nuevo(),
            new string('m', longitudMotivo),
            rolSolicitado,
            ipOrigen);

        // Act
        var resultado = validator.Validate(comando);

        // Assert
        resultado.IsValid.Should().BeTrue();
    }

    // HU 39.1 (RF-39): Registrar con PostulacionId vacío falla con VALIDACION_FALLIDA.
    [Fact]
    public void RegistrarValidator_ConPostulacionVacia_FallaConValidacionFallida()
    {
        // Arrange
        var validator = new RegistrarConflictoInteresCommandValidator();
        var comando = new RegistrarConflictoInteresCommand(
            Guid.Empty,
            "Motivo justificado suficientemente largo.");

        // Act
        var resultado = validator.Validate(comando);

        // Assert
        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().Contain(e =>
            e.PropertyName == nameof(RegistrarConflictoInteresCommand.PostulacionId)
            && e.ErrorCode == CodigoValidacionFallida);
    }

    // HU 39.1 (RF-39 / RN-POS-06): Motivo vacío, solo espacios o menor a 10 caracteres tras trim falla con VALIDACION_FALLIDA.
    [Theory]
    [InlineData("")]
    [InlineData("         ")]
    [InlineData("123456789")]
    [InlineData("   corto   ")]
    public void RegistrarValidator_ConMotivoVacioOCorto_FallaConValidacionFallida(string motivoInvalido)
    {
        // Arrange
        var validator = new RegistrarConflictoInteresCommandValidator();
        var comando = new RegistrarConflictoInteresCommand(UuidV7.Nuevo(), motivoInvalido);

        // Act
        var resultado = validator.Validate(comando);

        // Assert
        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().Contain(e =>
            e.PropertyName == nameof(RegistrarConflictoInteresCommand.MotivoJustificado)
            && e.ErrorCode == CodigoValidacionFallida);
    }

    // HU 39.1 (RF-39 / RN-POS-06): Motivo mayor a 1000 caracteres falla con VALIDACION_FALLIDA.
    [Fact]
    public void RegistrarValidator_ConMotivoMayorA1000Caracteres_FallaConValidacionFallida()
    {
        // Arrange
        var validator = new RegistrarConflictoInteresCommandValidator();
        var comando = new RegistrarConflictoInteresCommand(
            UuidV7.Nuevo(),
            new string('a', ConflictoInteres.LongitudMaximaMotivo + 1));

        // Act
        var resultado = validator.Validate(comando);

        // Assert
        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().Contain(e =>
            e.PropertyName == nameof(RegistrarConflictoInteresCommand.MotivoJustificado)
            && e.ErrorCode == CodigoValidacionFallida);
    }

    // HU 39.1 (RF-39): Un rol declarante fuera del enum ((RolConflicto)(-1)) falla con VALIDACION_FALLIDA.
    [Fact]
    public void RegistrarValidator_ConRolDeclaranteFueraDeEnum_FallaConValidacionFallida()
    {
        // Arrange
        var validator = new RegistrarConflictoInteresCommandValidator();
        var comando = new RegistrarConflictoInteresCommand(
            UuidV7.Nuevo(),
            "Motivo justificado suficientemente largo.",
            (RolConflicto)(-1));

        // Act
        var resultado = validator.Validate(comando);

        // Assert
        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().Contain(e =>
            e.PropertyName == nameof(RegistrarConflictoInteresCommand.RolDeclaranteSolicitado)
            && e.ErrorCode == CodigoValidacionFallida);
    }

    // HU 39.1 (RF-39): Una dirección IP de origen mayor a 45 caracteres falla con VALIDACION_FALLIDA.
    [Fact]
    public void RegistrarValidator_ConIpOrigenMayorA45Caracteres_FallaConValidacionFallida()
    {
        // Arrange
        var validator = new RegistrarConflictoInteresCommandValidator();
        var comando = new RegistrarConflictoInteresCommand(
            UuidV7.Nuevo(),
            "Motivo justificado suficientemente largo.",
            IpOrigen: new string('1', ConflictoInteres.LongitudMaximaIpOrigen + 1));

        // Act
        var resultado = validator.Validate(comando);

        // Assert
        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().Contain(e =>
            e.PropertyName == nameof(RegistrarConflictoInteresCommand.IpOrigen)
            && e.ErrorCode == CodigoValidacionFallida);
    }

    // HU 39.2 (RF-39): Comando de delegación con identificadores válidos, TipoDelegado válido e IP válida aprueba validación.
    [Theory]
    [InlineData(TipoDelegado.Direccion, "198.51.100.10")]
    [InlineData(TipoDelegado.Coordinador, null)]
    [InlineData(TipoDelegado.Coordinador, "   ")]
    public void AsignarDelegadoValidator_ConComandoValido_ApruebaValidacion(
        TipoDelegado tipoDelegado,
        string? ipOrigen)
    {
        // Arrange
        var validator = new AsignarDelegadoConflictoInteresCommandValidator();
        var comando = new AsignarDelegadoConflictoInteresCommand(
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            tipoDelegado,
            ipOrigen);

        // Act
        var resultado = validator.Validate(comando);

        // Assert
        resultado.IsValid.Should().BeTrue();
    }

    // HU 39.2 (RF-39): PostulacionId, ConflictoInteresId o UsuarioDelegadoId vacíos fallan con VALIDACION_FALLIDA.
    [Theory]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    public void AsignarDelegadoValidator_ConIdentificadoresVacios_FallaConValidacionFallida(
        bool postulacionVacia,
        bool conflictoVacio,
        bool delegadoVacio)
    {
        // Arrange
        var validator = new AsignarDelegadoConflictoInteresCommandValidator();
        var comando = new AsignarDelegadoConflictoInteresCommand(
            postulacionVacia ? Guid.Empty : UuidV7.Nuevo(),
            conflictoVacio ? Guid.Empty : UuidV7.Nuevo(),
            delegadoVacio ? Guid.Empty : UuidV7.Nuevo(),
            TipoDelegado.Direccion);

        // Act
        var resultado = validator.Validate(comando);

        // Assert
        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().Contain(e => e.ErrorCode == CodigoValidacionFallida);
    }

    // HU 39.2 (RF-39): TipoDelegado fuera de enum ((TipoDelegado)(-1)) falla con VALIDACION_FALLIDA.
    [Fact]
    public void AsignarDelegadoValidator_ConTipoDelegadoFueraDeEnum_FallaConValidacionFallida()
    {
        // Arrange
        var validator = new AsignarDelegadoConflictoInteresCommandValidator();
        var comando = new AsignarDelegadoConflictoInteresCommand(
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            (TipoDelegado)(-1));

        // Act
        var resultado = validator.Validate(comando);

        // Assert
        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().Contain(e =>
            e.PropertyName == nameof(AsignarDelegadoConflictoInteresCommand.TipoDelegado)
            && e.ErrorCode == CodigoValidacionFallida);
    }

    // HU 39.2 (RF-39): IpOrigen mayor a 45 caracteres en delegación falla con VALIDACION_FALLIDA.
    [Fact]
    public void AsignarDelegadoValidator_ConIpOrigenMayorA45Caracteres_FallaConValidacionFallida()
    {
        // Arrange
        var validator = new AsignarDelegadoConflictoInteresCommandValidator();
        var comando = new AsignarDelegadoConflictoInteresCommand(
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            TipoDelegado.Coordinador,
            new string('2', ConflictoInteres.LongitudMaximaIpOrigen + 1));

        // Act
        var resultado = validator.Validate(comando);

        // Assert
        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().Contain(e =>
            e.PropertyName == nameof(AsignarDelegadoConflictoInteresCommand.IpOrigen)
            && e.ErrorCode == CodigoValidacionFallida);
    }

    // HU 39.1 y HU 39.2 (RF-39): Listado paginado con filtros opcionales y límites 1..100 aprueba validación.
    [Theory]
    [InlineData(1, 1, null)]
    [InlineData(2, 100, EstadoSeguimientoConflictoInteres.ReemplazoPendiente)]
    public void ListarValidator_ConParametrosValidos_ApruebaValidacion(
        int pagina,
        int tamano,
        EstadoSeguimientoConflictoInteres? estado)
    {
        // Arrange
        var validator = new ListarConflictosInteresQueryValidator();
        var query = new ListarConflictosInteresQuery(UuidV7.Nuevo(), estado, pagina, tamano);

        // Act
        var resultado = validator.Validate(query);

        // Assert
        resultado.IsValid.Should().BeTrue();
    }

    // HU 39.1 (RF-39): Paginación fuera de rango (pagina < 1 o tamano fuera de 1..100) falla con VALIDACION_FALLIDA.
    [Theory]
    [InlineData(0, 20)]
    [InlineData(-1, 20)]
    [InlineData(1, 0)]
    [InlineData(1, 101)]
    public void ListarValidator_ConPaginacionFueraDeRango_FallaConValidacionFallida(int pagina, int tamano)
    {
        // Arrange
        var validator = new ListarConflictosInteresQueryValidator();
        var query = new ListarConflictosInteresQuery(null, null, pagina, tamano);

        // Act
        var resultado = validator.Validate(query);

        // Assert
        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().Contain(e => e.ErrorCode == CodigoValidacionFallida);
    }

    // HU 39.1 (RF-39): ConvocatoriaId vacía o EstadoSeguimiento fuera del enum ((EstadoSeguimientoConflictoInteres)(-1)) fallan con VALIDACION_FALLIDA.
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void ListarValidator_ConConvocatoriaVaciaOEstadoFueraDeEnum_FallaConValidacionFallida(
        bool convocatoriaVacia,
        bool estadoInvalido)
    {
        // Arrange
        var validator = new ListarConflictosInteresQueryValidator();
        Guid? convocatoriaId = convocatoriaVacia ? Guid.Empty : UuidV7.Nuevo();
        EstadoSeguimientoConflictoInteres? estado = estadoInvalido
            ? (EstadoSeguimientoConflictoInteres)(-1)
            : EstadoSeguimientoConflictoInteres.DelegacionPendiente;
        var query = new ListarConflictosInteresQuery(convocatoriaId, estado, 1, 20);

        // Act
        var resultado = validator.Validate(query);

        // Assert
        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().Contain(e => e.ErrorCode == CodigoValidacionFallida);
    }

    // HU 39.1 (RF-39): Consulta por postulación aprueba un identificador válido y rechaza Guid.Empty con VALIDACION_FALLIDA.
    [Fact]
    public void ObtenerPorPostulacionValidator_ConPostulacionValida_ApruebaValidacion()
    {
        // Arrange
        var validator = new ObtenerConflictosInteresPostulacionQueryValidator();
        var query = new ObtenerConflictosInteresPostulacionQuery(UuidV7.Nuevo());

        // Act
        var resultado = validator.Validate(query);

        // Assert
        resultado.IsValid.Should().BeTrue();
    }

    // HU 39.1 (RF-39): Consulta por postulación con PostulacionId vacío falla con VALIDACION_FALLIDA.
    [Fact]
    public void ObtenerPorPostulacionValidator_ConPostulacionVacia_FallaConValidacionFallida()
    {
        // Arrange
        var validator = new ObtenerConflictosInteresPostulacionQueryValidator();
        var query = new ObtenerConflictosInteresPostulacionQuery(Guid.Empty);

        // Act
        var resultado = validator.Validate(query);

        // Assert
        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().Contain(e =>
            e.PropertyName == nameof(ObtenerConflictosInteresPostulacionQuery.PostulacionId)
            && e.ErrorCode == CodigoValidacionFallida);
    }
}
