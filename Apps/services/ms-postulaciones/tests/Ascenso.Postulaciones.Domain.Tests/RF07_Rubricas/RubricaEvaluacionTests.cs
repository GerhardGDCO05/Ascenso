using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Rubricas.Agregados;
using Ascenso.Postulaciones.Domain.Tests.ObjectMothers;
using FluentAssertions;

namespace Ascenso.Postulaciones.Domain.Tests.RF07_Rubricas;

// RF-07 (HU 7.1 y HU 7.2): Agregado raíz RubricaEvaluacion — creación, ciclo de vida, pesos, publicación, bloqueo, inmutabilidad y precedencia.
public sealed class RubricaEvaluacionTests
{
    private static readonly DateTimeOffset _fechaOperacion = new(2026, 11, 29, 15, 0, 0, TimeSpan.Zero);

    // HU 7.1 (RF-07 / RN-POS-05): Una rúbrica válida nace en BORRADOR con UUIDv7, nombre normalizado y suma de pesos cero.
    [Fact]
    public void Crear_ConDatosValidosYEspaciosLaterales_NaceEnBorradorConNombreNormalizadoYSumaCero()
    {
        // Arrange
        var programaBecaId = UuidV7.Nuevo();
        var convocatoriaId = UuidV7.Nuevo();
        var usuarioId = UuidV7.Nuevo();

        // Act
        var rubrica = RubricaEvaluacion.Crear(
            programaBecaId,
            convocatoriaId,
            "  Rúbrica General 2026-II  ",
            _fechaOperacion,
            usuarioId);

        // Assert
        rubrica.Id.Should().NotBe(Guid.Empty);
        UuidV7.EsVersion7(rubrica.Id).Should().BeTrue();
        rubrica.ProgramaBecaId.Should().Be(programaBecaId);
        rubrica.ConvocatoriaId.Should().Be(convocatoriaId);
        rubrica.Nombre.Should().Be("Rúbrica General 2026-II");
        rubrica.Estado.Should().Be(EstadoRubrica.Borrador);
        rubrica.Criterios.Should().BeEmpty();
        rubrica.SumaPesos.Should().Be(0.00m);
        rubrica.DiferenciaPara100.Should().Be(100.00m);
        rubrica.FechaPublicacion.Should().BeNull();
        rubrica.MotivoBloqueo.Should().BeNull();
        rubrica.FechaBloqueo.Should().BeNull();
        rubrica.RubricaOrigenClonadaId.Should().BeNull();
        rubrica.FechaCreacion.Should().Be(_fechaOperacion);
        rubrica.UsuarioCreacionId.Should().Be(usuarioId);
        rubrica.Version.Should().Be(1);
    }

    // HU 7.1 (RF-07 / RN-POS-05): El nombre de la rúbrica admite exactamente el límite superior de 200 caracteres.
    [Fact]
    public void Crear_ConNombreEnLongitudMaxima200_CreaRubricaEnBorrador()
    {
        // Arrange
        var nombreLimite = new string('R', RubricaEvaluacion.LongitudMaximaNombre);

        // Act
        var rubrica = RubricaEvaluacion.Crear(
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            $"  {nombreLimite}  ",
            _fechaOperacion,
            UuidV7.Nuevo());

        // Assert
        rubrica.Nombre.Should().Be(nombreLimite);
        rubrica.Estado.Should().Be(EstadoRubrica.Borrador);
    }

    // HU 7.1 (RF-07 / RN-POS-05): Crear una rúbrica con programa de beca vacío lanza error de dominio.
    [Fact]
    public void Crear_ConProgramaBecaIdVacio_LanzaRubricaEvaluacionInvalida()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var usuarioId = UuidV7.Nuevo();

        // Act
        var accion = () => RubricaEvaluacion.Crear(
            Guid.Empty,
            convocatoriaId,
            "Rúbrica 2026",
            _fechaOperacion,
            usuarioId);

        // Assert
        var excepcion = accion.Should().Throw<RubricaEvaluacionInvalidaException>().Which;
        excepcion.Codigo.Should().Be(RubricaEvaluacionInvalidaException.CodigoError);
        excepcion.EstadoHttp.Should().Be(400);
    }

    // HU 7.1 (RF-07 / RN-POS-05): Crear una rúbrica con convocatoria vacía lanza error de dominio.
    [Fact]
    public void Crear_ConConvocatoriaIdVacia_LanzaRubricaEvaluacionInvalida()
    {
        // Arrange
        var programaBecaId = UuidV7.Nuevo();
        var usuarioId = UuidV7.Nuevo();

        // Act
        var accion = () => RubricaEvaluacion.Crear(
            programaBecaId,
            Guid.Empty,
            "Rúbrica 2026",
            _fechaOperacion,
            usuarioId);

        // Assert
        var excepcion = accion.Should().Throw<RubricaEvaluacionInvalidaException>().Which;
        excepcion.Codigo.Should().Be(RubricaEvaluacionInvalidaException.CodigoError);
        excepcion.EstadoHttp.Should().Be(400);
    }

    // HU 7.1 (RF-07 / RN-POS-05): Crear una rúbrica con nombre vacío o solo espacios lanza error de dominio.
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Crear_ConNombreVacioOEspacios_LanzaRubricaEvaluacionInvalida(string nombreInvalido)
    {
        // Arrange
        var programaBecaId = UuidV7.Nuevo();
        var convocatoriaId = UuidV7.Nuevo();
        var usuarioId = UuidV7.Nuevo();

        // Act
        var accion = () => RubricaEvaluacion.Crear(
            programaBecaId,
            convocatoriaId,
            nombreInvalido,
            _fechaOperacion,
            usuarioId);

        // Assert
        var excepcion = accion.Should().Throw<RubricaEvaluacionInvalidaException>().Which;
        excepcion.Codigo.Should().Be(RubricaEvaluacionInvalidaException.CodigoError);
        excepcion.EstadoHttp.Should().Be(400);
    }

    // HU 7.1 (RF-07 / RN-POS-05): Crear una rúbrica con más de 200 caracteres en el nombre lanza error de dominio.
    [Fact]
    public void Crear_ConNombreMayorA200Caracteres_LanzaRubricaEvaluacionInvalida()
    {
        // Arrange
        var nombreExcedido = new string('R', RubricaEvaluacion.LongitudMaximaNombre + 1);

        // Act
        var accion = () => RubricaEvaluacion.Crear(
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            nombreExcedido,
            _fechaOperacion,
            UuidV7.Nuevo());

        // Assert
        var excepcion = accion.Should().Throw<RubricaEvaluacionInvalidaException>().Which;
        excepcion.Codigo.Should().Be(RubricaEvaluacionInvalidaException.CodigoError);
        excepcion.EstadoHttp.Should().Be(400);
    }

    // HU 7.1 (RF-07 / RN-POS-05): La suma decimal de pesos es exacta para fracciones que completan 100.00.
    [Fact]
    public void SumaPesos_ConPesosDecimalesQueSuman100_CalculaSumaExactaYDiferenciaCero()
    {
        // Arrange
        var rubrica = RubricaEvaluacionMother.EnBorradorConPesos(33.33m, 33.33m, 33.34m);

        // Act
        var suma = rubrica.SumaPesos;
        var diferencia = rubrica.DiferenciaPara100;

        // Assert
        suma.Should().Be(100.00m);
        diferencia.Should().Be(0.00m);
    }

    // HU 7.1 (RF-07 / RN-POS-05): La diferencia para 100 es positiva cuando faltan puntos y negativa cuando sobran.
    [Theory]
    [InlineData(60.00, 30.50, 90.50, 9.50)]
    [InlineData(60.00, 40.01, 100.01, -0.01)]
    public void SumaPesos_ConCriteriosIncompletosOExcedidos_CalculaSumaYDiferenciaExactas(
        decimal peso1,
        decimal peso2,
        decimal sumaEsperada,
        decimal diferenciaEsperada)
    {
        // Arrange
        var rubrica = RubricaEvaluacionMother.EnBorradorConPesos(peso1, peso2);

        // Act
        var suma = rubrica.SumaPesos;
        var diferencia = rubrica.DiferenciaPara100;

        // Assert
        suma.Should().Be(sumaEsperada);
        diferencia.Should().Be(diferenciaEsperada);
    }

    // HU 7.1 (RF-07 / RN-POS-05): Publicar en borrador con suma exacta 100.00 transiciona a PUBLICADA con auditoría.
    [Fact]
    public void Publicar_EnBorradorConPesosExactos100_TransicionaAPublicadaConFechaYAuditoria()
    {
        // Arrange
        var rubrica = RubricaEvaluacionMother.EnBorradorConPesos(33.33m, 33.33m, 33.34m);
        var versionInicial = rubrica.Version;
        var usuarioId = UuidV7.Nuevo();

        // Act
        rubrica.Publicar(_fechaOperacion, usuarioId);

        // Assert
        rubrica.Estado.Should().Be(EstadoRubrica.Publicada);
        rubrica.FechaPublicacion.Should().Be(_fechaOperacion);
        rubrica.MotivoBloqueo.Should().BeNull();
        rubrica.FechaBloqueo.Should().BeNull();
        rubrica.FechaUltimaModificacion.Should().Be(_fechaOperacion);
        rubrica.UsuarioModificacionId.Should().Be(usuarioId);
        rubrica.Version.Should().Be(versionInicial + 1);
    }

    // HU 7.1 (RF-07 / RN-POS-05): Publicar sin criterios falla con PESOS_INVALIDOS y diferencia 100.00 sin mutar estado.
    [Fact]
    public void Publicar_SinCriterios_LanzaPesosInvalidosYMantieneBorrador()
    {
        // Arrange
        var rubrica = RubricaEvaluacionMother.EnBorradorSinCriterios();
        var versionInicial = rubrica.Version;

        // Act
        var accion = () => rubrica.Publicar(_fechaOperacion, UuidV7.Nuevo());

        // Assert
        var excepcion = accion.Should().Throw<PesosInvalidosException>().Which;
        excepcion.Codigo.Should().Be(PesosInvalidosException.CodigoError);
        excepcion.EstadoHttp.Should().Be(422);
        excepcion.SumaPesos.Should().Be(0.00m);
        excepcion.DiferenciaPara100.Should().Be(100.00m);
        rubrica.Estado.Should().Be(EstadoRubrica.Borrador);
        rubrica.FechaPublicacion.Should().BeNull();
        rubrica.Version.Should().Be(versionInicial);
    }

    // HU 7.1 (RF-07 / RN-POS-05): Publicar con suma distinta de 100.00 en particiones y bordes falla con PESOS_INVALIDOS.
    [Theory]
    [InlineData(50.00, 49.99, 99.99, 0.01)]
    [InlineData(60.00, 40.01, 100.01, -0.01)]
    [InlineData(30.00, 20.00, 50.00, 50.00)]
    [InlineData(80.00, 40.50, 120.50, -20.50)]
    public void Publicar_ConPesosDistintosDe100_LanzaPesosInvalidosConDiferenciaExactaYMantieneBorrador(
        decimal peso1,
        decimal peso2,
        decimal sumaEsperada,
        decimal diferenciaEsperada)
    {
        // Arrange
        var rubrica = RubricaEvaluacionMother.EnBorradorConPesos(peso1, peso2);
        var versionInicial = rubrica.Version;

        // Act
        var accion = () => rubrica.Publicar(_fechaOperacion, UuidV7.Nuevo());

        // Assert
        var excepcion = accion.Should().Throw<PesosInvalidosException>().Which;
        excepcion.Codigo.Should().Be(PesosInvalidosException.CodigoError);
        excepcion.EstadoHttp.Should().Be(422);
        excepcion.SumaPesos.Should().Be(sumaEsperada);
        excepcion.DiferenciaPara100.Should().Be(diferenciaEsperada);
        rubrica.Estado.Should().Be(EstadoRubrica.Borrador);
        rubrica.FechaPublicacion.Should().BeNull();
        rubrica.Version.Should().Be(versionInicial);
    }

    // HU 7.1 y HU 7.2 (RF-07 / RN-POS-05): Agregar un criterio en rúbrica publicada o bloqueada se rechaza con RUBRICA_BLOQUEADA.
    [Theory]
    [InlineData(EstadoRubrica.Publicada)]
    [InlineData(EstadoRubrica.Bloqueada)]
    public void AgregarCriterio_EnRubricaPublicadaOBloqueada_LanzaRubricaBloqueadaSinModificarEstado(
        EstadoRubrica estadoInmutable)
    {
        // Arrange
        var rubrica = RubricaEvaluacionMother.EnEstadoInmutable(estadoInmutable);
        var cantidadInicial = rubrica.Criterios.Count;
        var versionInicial = rubrica.Version;

        // Act
        var accion = () => rubrica.AgregarCriterio(
            "Criterio Nuevo",
            "Descripción válida.",
            10.00m,
            0.00m,
            10.00m,
            _fechaOperacion,
            UuidV7.Nuevo());

        // Assert
        var excepcion = accion.Should().Throw<RubricaBloqueadaException>().Which;
        excepcion.Codigo.Should().Be(RubricaBloqueadaException.CodigoError);
        excepcion.EstadoHttp.Should().Be(409);
        rubrica.Estado.Should().Be(estadoInmutable);
        rubrica.Criterios.Should().HaveCount(cantidadInicial);
        rubrica.Version.Should().Be(versionInicial);
    }

    // HU 7.1 y HU 7.2 (RF-07 / RN-POS-05): Editar un criterio en rúbrica publicada o bloqueada se rechaza con RUBRICA_BLOQUEADA.
    [Theory]
    [InlineData(EstadoRubrica.Publicada)]
    [InlineData(EstadoRubrica.Bloqueada)]
    public void EditarCriterio_EnRubricaPublicadaOBloqueada_LanzaRubricaBloqueadaSinModificarEstado(
        EstadoRubrica estadoInmutable)
    {
        // Arrange
        var rubrica = RubricaEvaluacionMother.EnEstadoInmutable(estadoInmutable);
        var criterioOriginal = rubrica.Criterios.First();
        var nombreOriginal = criterioOriginal.Nombre;
        var versionInicial = rubrica.Version;

        // Act
        var accion = () => rubrica.EditarCriterio(
            criterioOriginal.Id,
            "Nombre Editado",
            "Descripción editada.",
            60.00m,
            0.00m,
            20.00m,
            _fechaOperacion,
            UuidV7.Nuevo());

        // Assert
        var excepcion = accion.Should().Throw<RubricaBloqueadaException>().Which;
        excepcion.Codigo.Should().Be(RubricaBloqueadaException.CodigoError);
        excepcion.EstadoHttp.Should().Be(409);
        criterioOriginal.Nombre.Should().Be(nombreOriginal);
        rubrica.Version.Should().Be(versionInicial);
    }

    // HU 7.1 y HU 7.2 (RF-07 / RN-POS-05): Eliminar un criterio en rúbrica publicada o bloqueada se rechaza con RUBRICA_BLOQUEADA.
    [Theory]
    [InlineData(EstadoRubrica.Publicada)]
    [InlineData(EstadoRubrica.Bloqueada)]
    public void EliminarCriterio_EnRubricaPublicadaOBloqueada_LanzaRubricaBloqueadaSinModificarEstado(
        EstadoRubrica estadoInmutable)
    {
        // Arrange
        var rubrica = RubricaEvaluacionMother.EnEstadoInmutable(estadoInmutable);
        var criterioId = rubrica.Criterios.First().Id;
        var cantidadInicial = rubrica.Criterios.Count;
        var versionInicial = rubrica.Version;

        // Act
        var accion = () => rubrica.EliminarCriterio(criterioId, _fechaOperacion, UuidV7.Nuevo());

        // Assert
        var excepcion = accion.Should().Throw<RubricaBloqueadaException>().Which;
        excepcion.Codigo.Should().Be(RubricaBloqueadaException.CodigoError);
        excepcion.EstadoHttp.Should().Be(409);
        rubrica.Criterios.Should().HaveCount(cantidadInicial);
        rubrica.Version.Should().Be(versionInicial);
    }

    // HU 7.1 y HU 7.2 (RF-07 / RN-POS-05): Republicar una rúbrica publicada o bloqueada (ambos motivos) se rechaza con RUBRICA_BLOQUEADA.
    [Theory]
    [InlineData(MotivoBloqueoRubrica.InicioEvaluacion)]
    [InlineData(MotivoBloqueoRubrica.PrimeraCalificacion)]
    public void Publicar_EnRubricaBloqueadaPorCualquierMotivo_LanzaRubricaBloqueadaSinModificarEstado(
        MotivoBloqueoRubrica motivo)
    {
        // Arrange
        var rubrica = RubricaEvaluacionMother.Bloqueada(motivo: motivo);
        var versionInicial = rubrica.Version;

        // Act
        var accion = () => rubrica.Publicar(_fechaOperacion, UuidV7.Nuevo());

        // Assert
        var excepcion = accion.Should().Throw<RubricaBloqueadaException>().Which;
        excepcion.Codigo.Should().Be(RubricaBloqueadaException.CodigoError);
        excepcion.EstadoHttp.Should().Be(409);
        rubrica.Estado.Should().Be(EstadoRubrica.Bloqueada);
        rubrica.MotivoBloqueo.Should().Be(motivo);
        rubrica.Version.Should().Be(versionInicial);
    }

    // HU 7.1 (RF-07 / RN-POS-05): Republicar una rúbrica ya publicada se rechaza con RUBRICA_BLOQUEADA.
    [Fact]
    public void Publicar_EnRubricaPublicada_LanzaRubricaBloqueadaSinModificarEstado()
    {
        // Arrange
        var rubrica = RubricaEvaluacionMother.Publicada();
        var fechaPublicacionOriginal = rubrica.FechaPublicacion;
        var versionInicial = rubrica.Version;

        // Act
        var accion = () => rubrica.Publicar(_fechaOperacion, UuidV7.Nuevo());

        // Assert
        var excepcion = accion.Should().Throw<RubricaBloqueadaException>().Which;
        excepcion.Codigo.Should().Be(RubricaBloqueadaException.CodigoError);
        excepcion.EstadoHttp.Should().Be(409);
        rubrica.FechaPublicacion.Should().Be(fechaPublicacionOriginal);
        rubrica.Version.Should().Be(versionInicial);
    }

    // HU 7.1 y HU 7.2 (RF-07 / Precedencia): La inmutabilidad de estado prevalece sobre datos de criterio inválidos.
    [Fact]
    public void AgregarCriterio_EnRubricaPublicadaConDatosInvalidos_PriorizaRubricaBloqueadaSobreCriterioInvalido()
    {
        // Arrange
        var rubrica = RubricaEvaluacionMother.Publicada();

        // Act
        var accion = () => rubrica.AgregarCriterio(
            string.Empty,
            string.Empty,
            0.00m,
            20.00m,
            10.00m,
            _fechaOperacion,
            UuidV7.Nuevo());

        // Assert
        var excepcion = accion.Should().Throw<RubricaBloqueadaException>().Which;
        excepcion.Codigo.Should().Be(RubricaBloqueadaException.CodigoError);
        excepcion.EstadoHttp.Should().Be(409);
    }

    // HU 7.1 y HU 7.2 (RF-07 / Precedencia): La inmutabilidad de estado prevalece sobre un criterio inexistente al editar.
    [Fact]
    public void EditarCriterio_EnRubricaPublicadaConCriterioInexistente_PriorizaRubricaBloqueadaSobreCriterioNoEncontrado()
    {
        // Arrange
        var rubrica = RubricaEvaluacionMother.Publicada();

        // Act
        var accion = () => rubrica.EditarCriterio(
            UuidV7.Nuevo(),
            "Criterio Editado",
            "Descripción válida.",
            50.00m,
            0.00m,
            20.00m,
            _fechaOperacion,
            UuidV7.Nuevo());

        // Assert
        var excepcion = accion.Should().Throw<RubricaBloqueadaException>().Which;
        excepcion.Codigo.Should().Be(RubricaBloqueadaException.CodigoError);
        excepcion.EstadoHttp.Should().Be(409);
    }

    // HU 7.1 y HU 7.2 (RF-07 / Precedencia): La inmutabilidad de estado prevalece sobre un criterio inexistente al eliminar.
    [Fact]
    public void EliminarCriterio_EnRubricaBloqueadaConCriterioInexistente_PriorizaRubricaBloqueadaSobreCriterioNoEncontrado()
    {
        // Arrange
        var rubrica = RubricaEvaluacionMother.Bloqueada();

        // Act
        var accion = () => rubrica.EliminarCriterio(UuidV7.Nuevo(), _fechaOperacion, UuidV7.Nuevo());

        // Assert
        var excepcion = accion.Should().Throw<RubricaBloqueadaException>().Which;
        excepcion.Codigo.Should().Be(RubricaBloqueadaException.CodigoError);
        excepcion.EstadoHttp.Should().Be(409);
    }

    // HU 7.2 (RF-07 / RN-POS-05): Bloquear una rúbrica publicada registra motivo, fecha normalizada a UTC y auditoría del sistema.
    [Theory]
    [InlineData(MotivoBloqueoRubrica.InicioEvaluacion)]
    [InlineData(MotivoBloqueoRubrica.PrimeraCalificacion)]
    public void Bloquear_RubricaPublicadaConMotivoValido_TransicionaABloqueadaConFechaUtcYRetornaTrue(
        MotivoBloqueoRubrica motivo)
    {
        // Arrange
        var rubrica = RubricaEvaluacionMother.Publicada();
        var versionInicial = rubrica.Version;
        var fechaConOffset = new DateTimeOffset(2026, 11, 22, 10, 15, 0, TimeSpan.FromHours(-4));
        var fechaUtcEsperada = new DateTimeOffset(2026, 11, 22, 14, 15, 0, TimeSpan.Zero);

        // Act
        var cambioAplicado = rubrica.Bloquear(motivo, fechaConOffset, UsuarioSistema.Id);

        // Assert
        cambioAplicado.Should().BeTrue();
        rubrica.Estado.Should().Be(EstadoRubrica.Bloqueada);
        rubrica.MotivoBloqueo.Should().Be(motivo);
        rubrica.FechaBloqueo.Should().Be(fechaUtcEsperada);
        rubrica.FechaBloqueo!.Value.Offset.Should().Be(TimeSpan.Zero);
        rubrica.FechaUltimaModificacion.Should().Be(fechaUtcEsperada);
        rubrica.UsuarioModificacionId.Should().Be(UsuarioSistema.Id);
        rubrica.Version.Should().Be(versionInicial + 1);
    }

    // HU 7.2 (RF-07 / RN-POS-05): Bloquear una rúbrica ya bloqueada es idempotente y preserva motivo, fecha y versión originales.
    [Fact]
    public void Bloquear_RubricaYaBloqueada_RetornaFalseYConservaBloqueoOriginal()
    {
        // Arrange
        var rubrica = RubricaEvaluacionMother.Bloqueada(
            motivo: MotivoBloqueoRubrica.InicioEvaluacion,
            fechaBloqueo: RubricaEvaluacionMother.FechaBloqueoPorDefecto);
        var versionInicial = rubrica.Version;
        var fechaPosterior = new DateTimeOffset(2026, 11, 23, 18, 0, 0, TimeSpan.Zero);

        // Act
        var cambioAplicado = rubrica.Bloquear(
            MotivoBloqueoRubrica.PrimeraCalificacion,
            fechaPosterior,
            UuidV7.Nuevo());

        // Assert
        cambioAplicado.Should().BeFalse();
        rubrica.Estado.Should().Be(EstadoRubrica.Bloqueada);
        rubrica.MotivoBloqueo.Should().Be(MotivoBloqueoRubrica.InicioEvaluacion);
        rubrica.FechaBloqueo.Should().Be(RubricaEvaluacionMother.FechaBloqueoPorDefecto);
        rubrica.Version.Should().Be(versionInicial);
    }

    // HU 7.2 (RF-07 / RN-POS-05): Una rúbrica en borrador no puede bloquearse antes de publicarse.
    [Fact]
    public void Bloquear_RubricaEnBorrador_LanzaRubricaNoPublicadaYMantieneBorrador()
    {
        // Arrange
        var rubrica = RubricaEvaluacionMother.EnBorrador();
        var versionInicial = rubrica.Version;

        // Act
        var accion = () => rubrica.Bloquear(
            MotivoBloqueoRubrica.InicioEvaluacion,
            _fechaOperacion,
            UsuarioSistema.Id);

        // Assert
        var excepcion = accion.Should().Throw<RubricaNoPublicadaException>().Which;
        excepcion.Codigo.Should().Be(RubricaNoPublicadaException.CodigoError);
        excepcion.EstadoHttp.Should().Be(409);
        rubrica.Estado.Should().Be(EstadoRubrica.Borrador);
        rubrica.MotivoBloqueo.Should().BeNull();
        rubrica.FechaBloqueo.Should().BeNull();
        rubrica.Version.Should().Be(versionInicial);
    }

    // HU 7.2 (RF-07 / Precedencia): La validación de motivo inválido prevalece sobre la idempotencia en estado BLOQUEADA.
    [Fact]
    public void Bloquear_EnRubricaBloqueadaConMotivoNoDefinido_LanzaArgumentOutOfRange()
    {
        // Arrange
        var rubrica = RubricaEvaluacionMother.Bloqueada();

        // Act
        var accion = () => rubrica.Bloquear((MotivoBloqueoRubrica)999, _fechaOperacion, UsuarioSistema.Id);

        // Assert
        accion.Should().Throw<ArgumentOutOfRangeException>();
    }

    // HU 7.2 (RF-07): Bloquear con fecha por defecto rechaza el argumento sin mutar la rúbrica.
    [Fact]
    public void Bloquear_ConFechaPorDefecto_LanzaArgumentException()
    {
        // Arrange
        var rubrica = RubricaEvaluacionMother.Publicada();

        // Act
        var accion = () => rubrica.Bloquear(MotivoBloqueoRubrica.InicioEvaluacion, default, UsuarioSistema.Id);

        // Assert
        accion.Should().Throw<ArgumentException>();
        rubrica.Estado.Should().Be(EstadoRubrica.Publicada);
    }

    // HU 7.2 (RF-07): Bloquear con usuario vacío rechaza el argumento sin mutar la rúbrica.
    [Fact]
    public void Bloquear_ConUsuarioVacio_LanzaArgumentException()
    {
        // Arrange
        var rubrica = RubricaEvaluacionMother.Publicada();

        // Act
        var accion = () => rubrica.Bloquear(MotivoBloqueoRubrica.InicioEvaluacion, _fechaOperacion, Guid.Empty);

        // Assert
        accion.Should().Throw<ArgumentException>();
        rubrica.Estado.Should().Be(EstadoRubrica.Publicada);
    }
}
