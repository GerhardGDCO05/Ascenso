using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Rbac.Agregados;
using Ascenso.Plataforma.Domain.Rbac.Entidades;
using Ascenso.Plataforma.Domain.Rbac.Eventos;
using Ascenso.Plataforma.Domain.Rbac.Servicios;
using FluentAssertions;

namespace Ascenso.Plataforma.Domain.Tests.Rbac;

public sealed class RolPermisosDominioTests
{
    private static readonly DateTimeOffset _ahoraUtc = new(2026, 12, 15, 22, 10, 0, TimeSpan.Zero);
    private static readonly Guid _actorId = Guid.Parse("01950000-0000-7000-8000-000000009001");
    private static readonly IReadOnlyList<Permiso> _catalogoPermisos = CatalogoRbacSistema.CrearPermisosSemilla();

    [Fact]
    public void Rol_CrearPersonalizado_ConPermisosValidos_InicializaEstadoNormalizadoYRegistraEventoCreado()
    {
        // Arrange
        var rolId = UuidV7.Nuevo(_ahoraUtc);
        var permisos = SeleccionarPermisos(
            CatalogoRbacSistema.PermisoConvocatoriasLeer,
            CatalogoRbacSistema.PermisoMensajeriaAtenderBecas);

        // Act
        var rol = Rol.CrearPersonalizado(
            rolId,
            codigo: null,
            nombre: "  Asistente   de Seguimiento Académico  ",
            descripcion: "Rol operativo de acompañamiento",
            exige2FA: true,
            permisos: permisos,
            actorId: _actorId,
            ahoraUtc: _ahoraUtc);

        // Assert
        rol.Id.Should().Be(rolId);
        rol.Codigo.Should().Be("ASISTENTE_DE_SEGUIMIENTO_ACADEMICO");
        rol.Nombre.Should().Be("Asistente   de Seguimiento Académico");
        rol.NombreNormalizado.Should().Be("ASISTENTE DE SEGUIMIENTO ACADEMICO");
        rol.EsSistema.Should().BeFalse();
        rol.Exige2FA.Should().BeTrue();
        rol.Activo.Should().BeTrue();
        rol.Version.Should().Be(1);
        rol.Permisos.Select(p => p.CodigoPermiso).Should().Equal(
            CatalogoRbacSistema.PermisoConvocatoriasLeer,
            CatalogoRbacSistema.PermisoMensajeriaAtenderBecas);

        var evento = rol.EventosDominio.Should().ContainSingle().Which.Should().BeOfType<RolPermisosActualizadoEvento>().Subject;
        UuidV7.EsVersion7(evento.EventId).Should().BeTrue();
        evento.RolId.Should().Be(rolId);
        evento.CodigoRol.Should().Be("ASISTENTE_DE_SEGUIMIENTO_ACADEMICO");
        evento.TipoOperacion.Should().Be(RolPermisosActualizadoEvento.OperacionCreado);
        evento.VersionAgregado.Should().Be(1);
        evento.PermisosAntes.Should().BeEmpty();
        evento.PermisosDespues.Should().Equal(
            CatalogoRbacSistema.PermisoConvocatoriasLeer,
            CatalogoRbacSistema.PermisoMensajeriaAtenderBecas);
        evento.PermisosAgregados.Should().Equal(evento.PermisosDespues);
        evento.PermisosRevocados.Should().BeEmpty();
        evento.RequiereRevocacionSesiones.Should().BeFalse();
    }

    [Fact]
    public void Rol_CrearPersonalizado_SinPermisos_LanzaPermisosInvalidosException()
    {
        // Arrange
        var rolId = UuidV7.Nuevo(_ahoraUtc);

        // Act
        var accion = () => Rol.CrearPersonalizado(
            rolId,
            codigo: "ROL_VACIO",
            nombre: "Rol Vacío",
            descripcion: "Sin permisos",
            exige2FA: false,
            permisos: [],
            actorId: _actorId,
            ahoraUtc: _ahoraUtc);

        // Assert
        var excepcion = accion.Should().Throw<PermisosInvalidosException>().Which;
        excepcion.Codigo.Should().Be(PermisosInvalidosException.CodigoError);
        excepcion.EstadoHttp.Should().Be(400);
    }

    [Fact]
    public void Rol_CrearPersonalizado_ConNombreEnLimiteDe100Caracteres_AceptaYSuperandoLimiteLanzaExcepcion()
    {
        // Arrange
        var nombreEnLimite = new string('A', Rol.LongitudMaximaNombre);
        var nombreExcedido = new string('A', Rol.LongitudMaximaNombre + 1);
        var permisos = SeleccionarPermisos(CatalogoRbacSistema.PermisoConvocatoriasLeer);

        // Act
        var rolValido = Rol.CrearPersonalizado(
            UuidV7.Nuevo(_ahoraUtc),
            codigo: "ROL_LIMITE",
            nombre: nombreEnLimite,
            descripcion: null,
            exige2FA: false,
            permisos: permisos,
            actorId: _actorId,
            ahoraUtc: _ahoraUtc);

        var accionInvalida = () => Rol.CrearPersonalizado(
            UuidV7.Nuevo(_ahoraUtc),
            codigo: "ROL_EXCEDIDO",
            nombre: nombreExcedido,
            descripcion: null,
            exige2FA: false,
            permisos: permisos,
            actorId: _actorId,
            ahoraUtc: _ahoraUtc);

        // Assert
        rolValido.Nombre.Should().HaveLength(Rol.LongitudMaximaNombre);
        accionInvalida.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Rol_Actualizar_AgregandoYRevocandoPermisoSensible_IncrementaVersionCalculaDiffYMarcaRevocacionSesiones()
    {
        // Arrange
        var rol = Rol.CrearPersonalizado(
            UuidV7.Nuevo(_ahoraUtc),
            codigo: "ASISTENTE_FINANZAS",
            nombre: "Asistente Finanzas",
            descripcion: "Descripción inicial",
            exige2FA: true,
            permisos: SeleccionarPermisos(
                CatalogoRbacSistema.PermisoConvocatoriasLeer,
                CatalogoRbacSistema.PermisoDesembolsosConfirmar),
            actorId: _actorId,
            ahoraUtc: _ahoraUtc);

        var fechaEdicion = _ahoraUtc.AddMinutes(15);
        var codigosSensibles = _catalogoPermisos.Where(p => p.EsSensible).Select(p => p.Codigo).ToArray();

        // Act
        var evento = rol.Actualizar(
            nombre: "Asistente Financiero Senior",
            descripcion: "Sin permiso de confirmar desembolsos",
            exige2FA: true,
            nuevosPermisos: SeleccionarPermisos(
                CatalogoRbacSistema.PermisoConvocatoriasLeer,
                CatalogoRbacSistema.PermisoCalendarioGestionar),
            codigosPermisosSensibles: codigosSensibles,
            actorId: _actorId,
            ahoraUtc: fechaEdicion);

        // Assert
        rol.Version.Should().Be(2);
        rol.Nombre.Should().Be("Asistente Financiero Senior");
        rol.Permisos.Select(p => p.CodigoPermiso).Should().Equal(
            CatalogoRbacSistema.PermisoCalendarioGestionar,
            CatalogoRbacSistema.PermisoConvocatoriasLeer);

        evento.TipoOperacion.Should().Be(RolPermisosActualizadoEvento.OperacionActualizado);
        evento.VersionAgregado.Should().Be(2);
        evento.PermisosAntes.Should().Equal(
            CatalogoRbacSistema.PermisoConvocatoriasLeer,
            CatalogoRbacSistema.PermisoDesembolsosConfirmar);
        evento.PermisosDespues.Should().Equal(
            CatalogoRbacSistema.PermisoCalendarioGestionar,
            CatalogoRbacSistema.PermisoConvocatoriasLeer);
        evento.PermisosAgregados.Should().Equal(CatalogoRbacSistema.PermisoCalendarioGestionar);
        evento.PermisosRevocados.Should().Equal(CatalogoRbacSistema.PermisoDesembolsosConfirmar);
        evento.RequiereRevocacionSesiones.Should().BeTrue();
    }

    [Fact]
    public void Rol_Actualizar_RevocandoSoloPermisoNoSensible_NoRequiereRevocacionSesiones()
    {
        // Arrange
        var rol = Rol.CrearPersonalizado(
            UuidV7.Nuevo(_ahoraUtc),
            codigo: "OPERADOR_SOPORTE",
            nombre: "Operador Soporte",
            descripcion: "Soporte inicial",
            exige2FA: false,
            permisos: SeleccionarPermisos(
                CatalogoRbacSistema.PermisoConvocatoriasLeer,
                CatalogoRbacSistema.PermisoMensajeriaAtenderBecas),
            actorId: _actorId,
            ahoraUtc: _ahoraUtc);

        var codigosSensibles = _catalogoPermisos.Where(p => p.EsSensible).Select(p => p.Codigo).ToArray();

        // Act
        var evento = rol.Actualizar(
            nombre: "Operador Soporte",
            descripcion: "Solo lectura",
            exige2FA: false,
            nuevosPermisos: SeleccionarPermisos(CatalogoRbacSistema.PermisoConvocatoriasLeer),
            codigosPermisosSensibles: codigosSensibles,
            actorId: _actorId,
            ahoraUtc: _ahoraUtc.AddMinutes(5));

        // Assert
        evento.PermisosRevocados.Should().Equal(CatalogoRbacSistema.PermisoMensajeriaAtenderBecas);
        evento.RequiereRevocacionSesiones.Should().BeFalse();
    }

    [Theory]
    [InlineData(CatalogoRbacSistema.RolDireccion)]
    [InlineData(CatalogoRbacSistema.RolCoordinadorPrograma)]
    [InlineData(CatalogoRbacSistema.RolMiembroComite)]
    [InlineData(CatalogoRbacSistema.RolAdminFinanciero)]
    [InlineData(CatalogoRbacSistema.RolAuditorInterno)]
    [InlineData(CatalogoRbacSistema.RolAuditorExterno)]
    public void Rol_Actualizar_EnRolSistemaRnPlt01Desactivando2FA_LanzaRolSistemaProtegidoException(string codigoRol)
    {
        // Arrange
        var rolSistema = CatalogoRbacSistema.CrearRolesSemilla(_catalogoPermisos)
            .Single(r => r.Codigo == codigoRol);

        // Act
        var accion = () => rolSistema.Actualizar(
            nombre: rolSistema.Nombre,
            descripcion: rolSistema.Descripcion,
            exige2FA: false,
            nuevosPermisos: SeleccionarPermisos(CatalogoRbacSistema.PermisoConvocatoriasLeer),
            codigosPermisosSensibles: [],
            actorId: _actorId,
            ahoraUtc: _ahoraUtc);

        // Assert
        var excepcion = accion.Should().Throw<RolSistemaProtegidoException>().Which;
        excepcion.Codigo.Should().Be(RolSistemaProtegidoException.CodigoError);
        excepcion.EstadoHttp.Should().Be(409);
    }

    [Fact]
    public void Rol_AsegurarEliminable_EnRolDeSistema_LanzaRolSistemaProtegidoException()
    {
        // Arrange
        var direccion = CatalogoRbacSistema.CrearRolesSemilla(_catalogoPermisos)
            .Single(r => r.Codigo == CatalogoRbacSistema.RolDireccion);

        // Act
        var accion = () => direccion.AsegurarEliminable(_actorId, _ahoraUtc);

        // Assert
        var excepcion = accion.Should().Throw<RolSistemaProtegidoException>().Which;
        excepcion.Codigo.Should().Be(RolSistemaProtegidoException.CodigoError);
        excepcion.EstadoHttp.Should().Be(409);
    }

    [Fact]
    public void Rol_AsegurarEliminable_EnRolPersonalizado_RegistraEventoEliminadoConRevocacionSesiones()
    {
        // Arrange
        var rol = Rol.CrearPersonalizado(
            UuidV7.Nuevo(_ahoraUtc),
            codigo: "ROL_TEMPORAL",
            nombre: "Rol Temporal",
            descripcion: "Temporal",
            exige2FA: false,
            permisos: SeleccionarPermisos(CatalogoRbacSistema.PermisoConvocatoriasLeer),
            actorId: _actorId,
            ahoraUtc: _ahoraUtc);

        // Act
        var evento = rol.AsegurarEliminable(_actorId, _ahoraUtc.AddMinutes(10));

        // Assert
        evento.TipoOperacion.Should().Be(RolPermisosActualizadoEvento.OperacionEliminado);
        evento.PermisosAntes.Should().Equal(CatalogoRbacSistema.PermisoConvocatoriasLeer);
        evento.PermisosDespues.Should().BeEmpty();
        evento.PermisosRevocados.Should().Equal(CatalogoRbacSistema.PermisoConvocatoriasLeer);
        evento.RequiereRevocacionSesiones.Should().BeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("sin_dos_puntos")]
    [InlineData("Roles:Gestionar")]
    [InlineData("rúbricas:gestionar")]
    [InlineData(":accion")]
    [InlineData("recurso:")]
    public void Permiso_Crear_ConCodigoInvalido_LanzaArgumentException(string codigoInvalido)
    {
        // Act
        var accion = () => Permiso.Crear(
            UuidV7.Nuevo(_ahoraUtc),
            codigoInvalido,
            "Nombre",
            "Descripción",
            "Identidad",
            false,
            _ahoraUtc,
            _actorId);

        // Assert
        accion.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void CatalogoRbacSistema_SemillaOficial_CumpleInvariantesDe9Roles2FaYAislamientoPorFuncion()
    {
        // Arrange & Act
        var permisos = CatalogoRbacSistema.CrearPermisosSemilla();
        var roles = CatalogoRbacSistema.CrearRolesSemilla(permisos);

        // Assert
        permisos.Should().HaveCount(38);
        permisos.Should().OnlyHaveUniqueItems(p => p.Codigo);
        permisos.Should().OnlyContain(p => UuidV7.EsVersion7(p.Id));

        roles.Should().HaveCount(9);
        roles.Should().OnlyContain(r => r.EsSistema && UuidV7.EsVersion7(r.Id));
        roles.Count(r => r.Exige2FA).Should().Be(6);
        roles.Count(r => !r.Exige2FA).Should().Be(3);

        roles.Where(r => r.Exige2FA).Select(r => r.Codigo).Should().BeEquivalentTo(
            CatalogoRbacSistema.RolDireccion,
            CatalogoRbacSistema.RolCoordinadorPrograma,
            CatalogoRbacSistema.RolMiembroComite,
            CatalogoRbacSistema.RolAdminFinanciero,
            CatalogoRbacSistema.RolAuditorInterno,
            CatalogoRbacSistema.RolAuditorExterno);

        roles.Where(r => !r.Exige2FA).Select(r => r.Codigo).Should().BeEquivalentTo(
            CatalogoRbacSistema.RolEnlaceUniversidad,
            CatalogoRbacSistema.RolPostulante,
            CatalogoRbacSistema.RolBecario);

        var finanzas = roles.Single(r => r.Codigo == CatalogoRbacSistema.RolAdminFinanciero);
        finanzas.Permisos.Select(p => p.CodigoPermiso).Should().Contain(CatalogoRbacSistema.PermisoDesembolsosConfirmar);
        finanzas.Permisos.Select(p => p.CodigoPermiso).Should().NotContain(CatalogoRbacSistema.PermisoRubricasGestionar);
        finanzas.Permisos.Select(p => p.CodigoPermiso).Should().NotContain(CatalogoRbacSistema.PermisoRolesGestionar);

        var comite = roles.Single(r => r.Codigo == CatalogoRbacSistema.RolMiembroComite);
        comite.Permisos.Select(p => p.CodigoPermiso).Should().Contain(CatalogoRbacSistema.PermisoEvaluacionesRegistrarPropia);
        comite.Permisos.Select(p => p.CodigoPermiso).Should().NotContain(CatalogoRbacSistema.PermisoRubricasGestionar);
        comite.Permisos.Select(p => p.CodigoPermiso).Should().NotContain(CatalogoRbacSistema.PermisoRolesGestionar);
        comite.Permisos.Select(p => p.CodigoPermiso).Should().NotContain(CatalogoRbacSistema.PermisoPostulacionesLeerTodas);

        var permisoActivar = permisos.Single(p => p.Codigo == CatalogoRbacSistema.PermisoCalendarioActivarPeriodo);
        permisoActivar.EsSensible.Should().BeTrue();
        permisoActivar.Modulo.Should().Be("Calendario");

        roles.Where(r => r.Permisos.Any(p => p.CodigoPermiso == CatalogoRbacSistema.PermisoCalendarioActivarPeriodo))
            .Select(r => r.Codigo)
            .Should().Equal(CatalogoRbacSistema.RolDireccion);
    }

    // PBAC Evaluaciones (RN-POS-04 / RN-POS-06 / RN-PLT-02): Los 5 permisos nuevos cumplen módulo, sensibilidad y matriz exacta de roles.
    [Fact]
    public void CatalogoRbacSistema_PermisosNuevosDeEvaluaciones_CumplenSensibilidadModuloYMatrizDeRoles()
    {
        // Arrange & Act
        var permisos = CatalogoRbacSistema.CrearPermisosSemilla();
        var roles = CatalogoRbacSistema.CrearRolesSemilla(permisos);

        // Assert
        var permisoComites = permisos.Single(p => p.Codigo == CatalogoRbacSistema.PermisoComitesGestionar);
        permisoComites.Id.Should().Be(new Guid("01950000-0000-7000-8000-000000000127"));
        permisoComites.Modulo.Should().Be("Evaluaciones");
        permisoComites.EsSensible.Should().BeTrue();

        var permisoExcepcion = permisos.Single(p => p.Codigo == CatalogoRbacSistema.PermisoAsignacionesAutorizarExcepcion);
        permisoExcepcion.Id.Should().Be(new Guid("01950000-0000-7000-8000-000000000128"));
        permisoExcepcion.Modulo.Should().Be("Evaluaciones");
        permisoExcepcion.EsSensible.Should().BeTrue();

        var permisoLeerResultados = permisos.Single(p => p.Codigo == CatalogoRbacSistema.PermisoEvaluacionesLeerResultados);
        permisoLeerResultados.Id.Should().Be(new Guid("01950000-0000-7000-8000-000000000129"));
        permisoLeerResultados.Modulo.Should().Be("Evaluaciones");
        permisoLeerResultados.EsSensible.Should().BeFalse();

        var permisoConsolidar = permisos.Single(p => p.Codigo == CatalogoRbacSistema.PermisoEvaluacionesConsolidar);
        permisoConsolidar.Id.Should().Be(new Guid("01950000-0000-7000-8000-000000000130"));
        permisoConsolidar.Modulo.Should().Be("Evaluaciones");
        permisoConsolidar.EsSensible.Should().BeTrue();

        var permisoConflictos = permisos.Single(p => p.Codigo == CatalogoRbacSistema.PermisoConflictosInteresGestionar);
        permisoConflictos.Id.Should().Be(new Guid("01950000-0000-7000-8000-000000000131"));
        permisoConflictos.Modulo.Should().Be("Evaluaciones");
        permisoConflictos.EsSensible.Should().BeTrue();

        roles.Where(r => r.Permisos.Any(p => p.CodigoPermiso == CatalogoRbacSistema.PermisoComitesGestionar))
            .Select(r => r.Codigo)
            .Should().Equal(CatalogoRbacSistema.RolCoordinadorPrograma);

        roles.Where(r => r.Permisos.Any(p => p.CodigoPermiso == CatalogoRbacSistema.PermisoAsignacionesAutorizarExcepcion))
            .Select(r => r.Codigo)
            .Should().BeEquivalentTo(CatalogoRbacSistema.RolCoordinadorPrograma, CatalogoRbacSistema.RolDireccion);

        roles.Where(r => r.Permisos.Any(p => p.CodigoPermiso == CatalogoRbacSistema.PermisoEvaluacionesLeerResultados))
            .Select(r => r.Codigo)
            .Should().BeEquivalentTo(
                CatalogoRbacSistema.RolCoordinadorPrograma,
                CatalogoRbacSistema.RolDireccion,
                CatalogoRbacSistema.RolAuditorInterno);

        roles.Where(r => r.Permisos.Any(p => p.CodigoPermiso == CatalogoRbacSistema.PermisoEvaluacionesConsolidar))
            .Select(r => r.Codigo)
            .Should().BeEquivalentTo(CatalogoRbacSistema.RolCoordinadorPrograma, CatalogoRbacSistema.RolDireccion);

        roles.Where(r => r.Permisos.Any(p => p.CodigoPermiso == CatalogoRbacSistema.PermisoConflictosInteresGestionar))
            .Select(r => r.Codigo)
            .Should().BeEquivalentTo(CatalogoRbacSistema.RolCoordinadorPrograma, CatalogoRbacSistema.RolDireccion);

        var comite = roles.Single(r => r.Codigo == CatalogoRbacSistema.RolMiembroComite);
        comite.Permisos.Select(p => p.CodigoPermiso).Should().BeEquivalentTo(
            CatalogoRbacSistema.PermisoConvocatoriasLeer,
            CatalogoRbacSistema.PermisoProgramasLeer,
            CatalogoRbacSistema.PermisoEvaluacionesCalificar,
            CatalogoRbacSistema.PermisoEvaluacionesRegistrarPropia);
    }

    [Fact]
    public void Rol_AsegurarPermisoSemilla_EnRolDeSistema_AgregaSoloSiFaltaYEsIdempotente()
    {
        // Arrange
        var permisoBase = _catalogoPermisos.Single(p => p.Codigo == CatalogoRbacSistema.PermisoCalendarioGestionar);
        var permisoNuevo = _catalogoPermisos.Single(p => p.Codigo == CatalogoRbacSistema.PermisoCalendarioActivarPeriodo);
        var rolSistema = Rol.CrearDeSistema(
            UuidV7.Nuevo(_ahoraUtc),
            CatalogoRbacSistema.RolDireccion,
            "Dirección",
            "Descripción",
            exige2FA: true,
            [permisoBase],
            _ahoraUtc,
            _actorId);

        // Act
        var primeraInsercion = rolSistema.AsegurarPermisoSemilla(permisoNuevo, _ahoraUtc.AddMinutes(5));
        var segundaInsercion = rolSistema.AsegurarPermisoSemilla(permisoNuevo, _ahoraUtc.AddMinutes(10));

        // Assert
        primeraInsercion.Should().BeTrue();
        segundaInsercion.Should().BeFalse();
        rolSistema.Permisos.Select(p => p.CodigoPermiso).Should().Equal(
            CatalogoRbacSistema.PermisoCalendarioActivarPeriodo,
            CatalogoRbacSistema.PermisoCalendarioGestionar);
    }

    [Fact]
    public void Rol_AsegurarPermisoSemilla_EnRolPersonalizado_LanzaInvalidOperationException()
    {
        // Arrange
        var permisoBase = _catalogoPermisos.Single(p => p.Codigo == CatalogoRbacSistema.PermisoConvocatoriasLeer);
        var permisoNuevo = _catalogoPermisos.Single(p => p.Codigo == CatalogoRbacSistema.PermisoCalendarioActivarPeriodo);
        var rolPersonalizado = Rol.CrearPersonalizado(
            UuidV7.Nuevo(_ahoraUtc),
            "ASISTENTE_CUSTOM",
            "Asistente Custom",
            "Personalizado",
            exige2FA: true,
            [permisoBase],
            _actorId,
            _ahoraUtc);

        // Act
        var accion = () => rolPersonalizado.AsegurarPermisoSemilla(permisoNuevo, _ahoraUtc.AddMinutes(5));

        // Assert
        accion.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void ExcepcionesRbac_CodigosYEstadosHttp_CumplenContrato()
    {
        // Arrange & Act
        var noEncontrado = new RolNoEncontradoException(UuidV7.Nuevo(_ahoraUtc));
        var duplicado = new RolDuplicadoException("Duplicado");
        var protegido = new RolSistemaProtegidoException("Protegido");
        var invalidos = new PermisosInvalidosException("Inválidos", ["permiso:inexistente"]);

        // Assert
        noEncontrado.Codigo.Should().Be("ROL_NO_ENCONTRADO");
        noEncontrado.EstadoHttp.Should().Be(404);
        duplicado.Codigo.Should().Be("ROL_DUPLICADO");
        duplicado.EstadoHttp.Should().Be(409);
        protegido.Codigo.Should().Be("ROL_SISTEMA_PROTEGIDO");
        protegido.EstadoHttp.Should().Be(409);
        invalidos.Codigo.Should().Be("PERMISOS_INVALIDOS");
        invalidos.EstadoHttp.Should().Be(400);
        invalidos.CodigosInvalidos.Should().Equal("permiso:inexistente");
    }

    [Fact]
    public void CatalogoRbacSistema_PermisosMsAud_SeAsignanSoloALosRolesPrevistos()
    {
        // Arrange & Act
        var roles = CatalogoRbacSistema.CrearRolesSemilla(CatalogoRbacSistema.CrearPermisosSemilla())
            .ToDictionary(r => r.Codigo, r => r.Permisos.Select(p => p.CodigoPermiso).ToHashSet(StringComparer.Ordinal));
        string[] RolesCon(string permiso) => roles.Where(r => r.Value.Contains(permiso)).Select(r => r.Key).Order(StringComparer.Ordinal).ToArray();

        // Assert
        RolesCon(CatalogoRbacSistema.PermisoHistorialLeerPropio).Should().Equal(CatalogoRbacSistema.RolBecario);
        RolesCon(CatalogoRbacSistema.PermisoConsentimientoGestionarPropio).Should().Equal(CatalogoRbacSistema.RolBecario);
        RolesCon(CatalogoRbacSistema.PermisoHistorialLeer).Should().BeEquivalentTo(
            CatalogoRbacSistema.RolAdminFinanciero, CatalogoRbacSistema.RolCoordinadorPrograma, CatalogoRbacSistema.RolDireccion);
        RolesCon(CatalogoRbacSistema.PermisoReportesLeerInstitucional).Should().Equal(CatalogoRbacSistema.RolDireccion);
        RolesCon(CatalogoRbacSistema.PermisoReportesLeerImpactoDonante).Should().BeEquivalentTo(
            CatalogoRbacSistema.RolAdminFinanciero, CatalogoRbacSistema.RolCoordinadorPrograma, CatalogoRbacSistema.RolDireccion);
        RolesCon(CatalogoRbacSistema.PermisoReportesExportarImpactoDonante).Should().BeEquivalentTo(
            CatalogoRbacSistema.RolCoordinadorPrograma, CatalogoRbacSistema.RolDireccion);
        RolesCon(CatalogoRbacSistema.PermisoAuditoriaExportarExterna).Should().BeEquivalentTo(
            CatalogoRbacSistema.RolAdminFinanciero, CatalogoRbacSistema.RolAuditorExterno, CatalogoRbacSistema.RolDireccion);
    }

    private static Permiso[] SeleccionarPermisos(params string[] codigos)
        => codigos
            .Select(codigo => _catalogoPermisos.Single(p => p.Codigo == codigo))
            .ToArray();
}
