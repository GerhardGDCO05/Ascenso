using Ascenso.Programas.Domain.Comun;
using Ascenso.Programas.Domain.Convocatorias.Agregados;
using Ascenso.Programas.Domain.Convocatorias.Entidades;
using Ascenso.Programas.Domain.Donantes.Agregados;
using Ascenso.Programas.Domain.Donantes.Entidades;
using Ascenso.Programas.Domain.Donantes.ObjetosValor;
using Ascenso.Programas.Domain.Enums;
using Ascenso.Programas.Domain.Programas.Agregados;
using Ascenso.Programas.Domain.Programas.Entidades;
using Ascenso.Programas.Domain.Programas.ObjetosValor;
using Ascenso.Programas.Domain.Universidades.Agregados;
using Ascenso.Programas.Domain.Universidades.Entidades;
using Ascenso.Programas.Domain.Universidades.ObjetosValor;
using Ascenso.Programas.Infrastructure.Persistence;
using Ascenso.Programas.Infrastructure.Persistence.Entidades;
using FluentAssertions;
using MassTransit.EntityFrameworkCoreIntegration;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Ascenso.Programas.IntegrationTests.Persistencia;

public sealed class ModeloPersistenciaProgramasTests
{
    private static ProgramasDbContext CrearContextoModelo()
        => new ProgramasDbContextFactory().CreateDbContext([]);

    [Theory]
    [InlineData(typeof(Donante), "donantes")]
    [InlineData(typeof(AporteDonante), "aportes_donante")]
    [InlineData(typeof(UniversidadAliada), "universidades_aliadas")]
    [InlineData(typeof(Convenio), "convenios_universidad")]
    [InlineData(typeof(CarreraElegible), "carreras_elegibles")]
    [InlineData(typeof(CostoMatriculaReferencia), "costos_matricula_referencia")]
    [InlineData(typeof(Convocatoria), "convocatorias")]
    [InlineData(typeof(DocumentoRequerido), "documentos_requeridos")]
    [InlineData(typeof(CalendarioAcademicoPrograma), "calendarios_academicos_programa")]
    [InlineData(typeof(PlanDesembolsoPrograma), "planes_desembolso_programa")]
    [InlineData(typeof(CuotaPlanDesembolso), "cuotas_plan_desembolso")]
    [InlineData(typeof(InboxState), "inbox_state")]
    [InlineData(typeof(OutboxState), "outbox_state")]
    [InlineData(typeof(OutboxMessage), "outbox_message")]
    public void Debe_MapearTablasEnSnakeCase_DentroDelEsquemaProgramas(
        Type tipo,
        string tablaEsperada)
    {
        using var contexto = CrearContextoModelo();
        var entidad = contexto.Model.FindEntityType(tipo);

        entidad.Should().NotBeNull();
        entidad!.GetSchema().Should().Be(ProgramasDbContext.Esquema);
        entidad.GetTableName().Should().Be(tablaEsperada);
    }

    [Theory]
    [InlineData(typeof(Donante), nameof(Donante.TipoDonante), "tipo_donante")]
    [InlineData(typeof(Donante), nameof(Donante.IdentificacionFiscal), "identificacion_fiscal")]
    [InlineData(typeof(Donante), nameof(Donante.SaldoTotalHistorico), "saldo_total_historico")]
    [InlineData(typeof(Donante), nameof(Donante.SaldoDisponibleAsignacion), "saldo_disponible_asignacion")]
    [InlineData(typeof(Donante), "ContactoPrincipal.NombreRepresentante", "contacto_nombre_representante")]
    [InlineData(typeof(Donante), "ContactoPrincipal.Cargo", "contacto_cargo")]
    [InlineData(typeof(Donante), "ContactoPrincipal.EmailContacto", "contacto_email")]
    [InlineData(typeof(Donante), "ContactoPrincipal.TelefonoContacto", "contacto_telefono")]
    [InlineData(typeof(AporteDonante), nameof(AporteDonante.NumeroReferenciaBancaria), "numero_referencia_bancaria")]
    [InlineData(typeof(AporteDonante), nameof(AporteDonante.UrlComprobanteFirebase), "url_comprobante_firebase")]
    [InlineData(typeof(AporteDonante), nameof(AporteDonante.PeriodoAcademicoId), "periodo_academico_id")]
    [InlineData(typeof(Convocatoria), nameof(Convocatoria.PeriodoAcademicoId), "periodo_academico_id")]
    [InlineData(typeof(Convocatoria), nameof(Convocatoria.FechaApertura), "fecha_apertura")]
    [InlineData(typeof(DocumentoRequerido), nameof(DocumentoRequerido.TamanioMaximoMb), "tamanio_maximo_mb")]
    [InlineData(typeof(Convocatoria), "CriteriosElegibilidad.UniversidadesPermitidasIds", "criterio_universidades_permitidas_ids")]
    public void Debe_MapearColumnasEnSnakeCase(
        Type tipo,
        string rutaPropiedad,
        string columnaEsperada)
    {
        using var contexto = CrearContextoModelo();
        var propiedad = ObtenerPropiedad(contexto.Model, tipo, rutaPropiedad);

        propiedad.GetColumnName().Should().Be(columnaEsperada);
    }

    [Theory]
    [InlineData(typeof(Donante), nameof(Donante.Id), "uuid")]
    [InlineData(typeof(Donante), nameof(Donante.FechaCreacion), "timestamptz")]
    [InlineData(typeof(Donante), nameof(Donante.SaldoTotalHistorico), "numeric(18,2)")]
    [InlineData(typeof(Donante), nameof(Donante.SaldoDisponibleAsignacion), "numeric(18,2)")]
    [InlineData(typeof(AporteDonante), nameof(AporteDonante.MontoAporte), "numeric(18,2)")]
    [InlineData(typeof(AporteDonante), nameof(AporteDonante.FechaAporte), "timestamptz")]
    [InlineData(typeof(Convocatoria), nameof(Convocatoria.FechaApertura), "timestamptz")]
    [InlineData(typeof(DocumentoRequerido), nameof(DocumentoRequerido.TiposMimePermitidos), "jsonb")]
    public void Debe_ConfigurarTiposDeAlmacenamientoDelContrato(
        Type tipo,
        string rutaPropiedad,
        string tipoEsperado)
    {
        using var contexto = CrearContextoModelo();
        var propiedad = ObtenerPropiedad(contexto.Model, tipo, rutaPropiedad);

        propiedad.GetColumnType().Should().Be(tipoEsperado);
    }

    [Theory]
    [InlineData(typeof(Donante), nameof(Donante.TipoDonante))]
    [InlineData(typeof(Donante), nameof(Donante.EstadoDonante))]
    [InlineData(typeof(AporteDonante), nameof(AporteDonante.EstadoAporte))]
    [InlineData(typeof(PlanDesembolsoPrograma), nameof(PlanDesembolsoPrograma.Frecuencia))]
    [InlineData(typeof(PlanDesembolsoPrograma), nameof(PlanDesembolsoPrograma.Destinatario))]
    public void Debe_PersistirEnumeracionesComoVarchar(
        Type tipo,
        string rutaPropiedad)
    {
        using var contexto = CrearContextoModelo();
        var propiedad = ObtenerPropiedad(contexto.Model, tipo, rutaPropiedad);

        var converter = propiedad.GetValueConverter();

        converter.Should().NotBeNull();
        converter!.ProviderClrType.Should().Be<string>();
        propiedad.GetColumnType().Should().Be("varchar");
    }

    [Fact]
    public void Debe_ConfigurarContactoPrincipalComoTipoPropioEIndicesUnicosYConcurrencia()
    {
        using var contexto = CrearContextoModelo();

        var entidadDonante = contexto.Model.FindEntityType(typeof(Donante))!;
        var contacto = entidadDonante.FindNavigation(nameof(Donante.ContactoPrincipal));
        contacto.Should().NotBeNull();
        contacto!.TargetEntityType.IsOwned().Should().BeTrue();
        contacto.TargetEntityType.GetTableName().Should().Be("donantes");

        var version = entidadDonante.FindProperty(nameof(Donante.Version));
        version.Should().NotBeNull();
        version!.IsConcurrencyToken.Should().BeTrue();

        entidadDonante.GetIndexes()
            .Should().Contain(idx => idx.IsUnique && idx.GetDatabaseName() == "ux_donante_identificacion_fiscal");

        var entidadAporte = contexto.Model.FindEntityType(typeof(AporteDonante))!;
        entidadAporte.GetIndexes()
            .Should().Contain(idx => idx.IsUnique && idx.GetDatabaseName() == "ux_aporte_donante_referencia_bancaria");
    }

    [Fact]
    public void Debe_ConfigurarValueGeneratedNeverEnIdsYVersion_YDetectarAportesConsecutivosComoAdded()
    {
        using var contexto = CrearContextoModelo();

        var entidadDonante = contexto.Model.FindEntityType(typeof(Donante))!;
        var idDonante = entidadDonante.FindProperty(nameof(Donante.Id))!;
        var versionDonante = entidadDonante.FindProperty(nameof(Donante.Version))!;

        idDonante.ValueGenerated.Should().Be(ValueGenerated.Never);
        versionDonante.IsConcurrencyToken.Should().BeTrue();
        versionDonante.ValueGenerated.Should().Be(ValueGenerated.Never);

        var entidadAporte = contexto.Model.FindEntityType(typeof(AporteDonante))!;
        var idAporte = entidadAporte.FindProperty(nameof(AporteDonante.Id))!;
        idAporte.ValueGenerated.Should().Be(ValueGenerated.Never);

        var usuarioId = UuidV7.Nuevo();
        var donante = Donante.Crear(
            TipoDonante.Empresa,
            "Fundación Prueba Concurrencia",
            "J-50001234-9",
            "finanzas@fundacion.org",
            "+584141234567",
            "Caracas, Venezuela",
            new ContactoDonante("Ana Pérez", "Directora", "ana@fundacion.org", "+584141234567"),
            usuarioId);

        // Simula la carga con tracking del agregado ya persistido (estado Unchanged, Version = 1).
        contexto.Attach(donante);
        contexto.Entry(donante).State.Should().Be(EntityState.Unchanged);

        var primerAporte = donante.RegistrarAporte(
            1500.00m,
            "USD",
            "2026-1",
            DateTimeOffset.UtcNow,
            "Banesco",
            "REF-TRACK-001",
            $"/donantes/{donante.Id:D}/aportes/{UuidV7.Nuevo():D}.pdf",
            usuarioId);

        var segundoAporte = donante.RegistrarAporte(
            2500.00m,
            "USD",
            "2026-1",
            DateTimeOffset.UtcNow,
            "Mercantil",
            "REF-TRACK-002",
            $"/donantes/{donante.Id:D}/aportes/{UuidV7.Nuevo():D}.pdf",
            usuarioId);

        contexto.ChangeTracker.DetectChanges();

        contexto.Entry(primerAporte).State.Should().Be(EntityState.Added);
        contexto.Entry(segundoAporte).State.Should().Be(EntityState.Added);
        contexto.Entry(donante).State.Should().Be(EntityState.Modified);

        var propiedadVersion = contexto.Entry(donante).Property(d => d.Version);
        propiedadVersion.OriginalValue.Should().Be(1);
        propiedadVersion.CurrentValue.Should().Be(3);
        propiedadVersion.IsModified.Should().BeTrue();

        donante.SaldoTotalHistorico.Should().Be(4000.00m);
        donante.SaldoDisponibleAsignacion.Should().Be(4000.00m);
    }

    [Fact]
    public void Debe_ConfigurarValueGeneratedNeverEnUniversidades_YDetectarVersionadoCostosCorrectamente()
    {
        using var contexto = CrearContextoModelo();

        foreach (var tipo in new[]
        {
            typeof(UniversidadAliada),
            typeof(Convenio),
            typeof(CarreraElegible),
            typeof(CostoMatriculaReferencia)
        })
        {
            var entidad = contexto.Model.FindEntityType(tipo)!;
            entidad.FindProperty("Id")!.ValueGenerated.Should().Be(ValueGenerated.Never);
            var version = entidad.FindProperty("Version")!;
            version.IsConcurrencyToken.Should().BeTrue();
            version.ValueGenerated.Should().Be(ValueGenerated.Never);
        }

        var usuarioId = UuidV7.Nuevo();
        var universidad = UniversidadAliada.CrearConConvenioInicial(
            "UCAB-CCS",
            "Universidad Católica Andrés Bello",
            "Montalbán, Caracas",
            new ContactoEnlace("Laura Ríos", "lrios@ucab.edu.ve", "+58 212 4074111"),
            null,
            null,
            "CONV-2026-001",
            "Convenio vigente",
            new DateOnly(2026, 1, 1),
            new DateOnly(2028, 12, 31),
            "/universidades/ucab/convenios/conv-2026.pdf",
            true,
            usuarioId);

        var carrera = universidad.AgregarCarreraElegible("ING-INF", "Ingeniería Informática", 10, usuarioId);
        var costoV1 = universidad.ActualizarCostoMatricula(carrera.Id, "2026-1", 1800.00m, "USD", usuarioId);

        // Simula carga con tracking de universidad + carrera + costo v1 ya persistidos.
        contexto.Attach(universidad);
        contexto.Entry(universidad).State.Should().Be(EntityState.Unchanged);
        contexto.Entry(costoV1).State.Should().Be(EntityState.Unchanged);

        var nuevoConvenio = universidad.RegistrarNuevoConvenio(
            "CONV-2026-002",
            "Adenda de ampliación",
            new DateOnly(2026, 6, 1),
            new DateOnly(2029, 6, 1),
            "/universidades/ucab/convenios/conv-2026-002.pdf",
            true,
            usuarioId);

        var costoV2 = universidad.ActualizarCostoMatricula(carrera.Id, "2026-1", 2100.00m, "USD", usuarioId);

        contexto.ChangeTracker.DetectChanges();

        contexto.Entry(nuevoConvenio).State.Should().Be(EntityState.Added);
        contexto.Entry(costoV2).State.Should().Be(EntityState.Added);
        contexto.Entry(costoV1).State.Should().Be(EntityState.Modified);
        costoV1.Estado.Should().Be(EstadoVersionCosto.Historico);
        costoV2.NumeroVersion.Should().Be(2);
    }

    [Fact]
    public void Debe_ConfigurarValueGeneratedNeverEnProgramasYAsignaciones_YDetectarNuevasAsignacionesComoAdded()
    {
        using var contexto = CrearContextoModelo();

        var entidadPrograma = contexto.Model.FindEntityType(typeof(ProgramaBeca))!;
        entidadPrograma.GetTableName().Should().Be("programas_beca");
        entidadPrograma.GetSchema().Should().Be(ProgramasDbContext.Esquema);
        entidadPrograma.FindProperty(nameof(ProgramaBeca.Id))!.ValueGenerated.Should().Be(ValueGenerated.Never);
        var versionPrograma = entidadPrograma.FindProperty(nameof(ProgramaBeca.Version))!;
        versionPrograma.IsConcurrencyToken.Should().BeTrue();
        versionPrograma.ValueGenerated.Should().Be(ValueGenerated.Never);

        var entidadAsignacion = contexto.Model.FindEntityType(typeof(AsignacionFondoPrograma))!;
        entidadAsignacion.GetTableName().Should().Be("asignaciones_fondo_programa");
        entidadAsignacion.FindProperty(nameof(AsignacionFondoPrograma.Id))!.ValueGenerated.Should().Be(ValueGenerated.Never);
        var versionAsignacion = entidadAsignacion.FindProperty(nameof(AsignacionFondoPrograma.Version))!;
        versionAsignacion.IsConcurrencyToken.Should().BeTrue();
        versionAsignacion.ValueGenerated.Should().Be(ValueGenerated.Never);

        var usuarioId = UuidV7.Nuevo();
        var programa = ProgramaBeca.Crear(
            "BECA-INT-2026",
            "Beca Integración",
            "Prueba de persistencia",
            new PoliticaCobertura(ModalidadCobertura.Total, 100.00m, 0.00m, "USD"),
            10,
            8,
            "2026-1",
            new DateOnly(2026, 1, 1),
            new DateOnly(2026, 12, 31),
            false,
            true,
            null,
            usuarioId);

        contexto.Attach(programa);
        contexto.Entry(programa).State.Should().Be(EntityState.Unchanged);

        var asignacion = programa.AsignarFondoDonante(UuidV7.Nuevo(), "2026-1", 10000.00m, usuarioId);
        programa.ConfigurarElegibilidadYPermanencia(
            new CriteriosElegibilidadPrograma(15.00m, 17, 25, 1200.00m, [UuidV7.Nuevo()], [UuidV7.Nuevo()]),
            new CondicionesPermanencia(14.00m, 4, 1, 10, FrecuenciaReporteAcademico.Semestral, ConsecuenciaIncumplimiento.Suspension, 0.50m, 2, true),
            todasLasUniversidadesTienenConvenioVigente: true,
            todasLasCarrerasSonElegibles: true,
            usuarioId);

        contexto.ChangeTracker.DetectChanges();

        contexto.Entry(asignacion).State.Should().Be(EntityState.Added);
        contexto.Entry(programa).State.Should().Be(EntityState.Modified);
        programa.Estado.Should().Be(EstadoProgramaBeca.Configurado);
    }

    [Fact]
    public void Debe_ConfigurarRestriccionesEIndicesDelModeloDeConvocatorias()
    {
        using var contexto = CrearContextoModelo();
        var modelo = contexto.GetService<IDesignTimeModel>().Model;
        var convocatoria = modelo.FindEntityType(typeof(Convocatoria))!;
        var documento = modelo.FindEntityType(typeof(DocumentoRequerido))!;

        convocatoria.GetIndexes()
            .Should().Contain(indice => indice.IsUnique
                && indice.GetDatabaseName() == "ux_convocatoria_codigo");
        convocatoria.GetCheckConstraints().Select(restriccion => restriccion.Name)
            .Should().Contain([
                "ck_convocatoria_estado_valido",
                "ck_convocatoria_cupos_positivos",
                "ck_convocatoria_edades_ordenadas",
                "ck_convocatoria_promedio_valido",
                "ck_convocatoria_fechas_ordenadas",
                "ck_convocatoria_subsanacion_despues_del_cierre",
                "ck_convocatoria_evaluacion_ordenada",
                "ck_convocatoria_evaluacion_despues_de_subsanacion"
            ]);
        documento.GetCheckConstraints().Select(restriccion => restriccion.Name)
            .Should().Contain("ck_documento_requerido_tamanio_positivo");
        documento.GetForeignKeys()
            .Should().Contain(llave => llave.PrincipalEntityType.ClrType == typeof(Convocatoria)
                && llave.DeleteBehavior == DeleteBehavior.Cascade);
        convocatoria.GetForeignKeys()
            .Should().Contain(llave => llave.PrincipalEntityType.ClrType == typeof(ProgramaBeca)
                && llave.DeleteBehavior == DeleteBehavior.Restrict);
        convocatoria.FindProperty(nameof(Convocatoria.PeriodoAcademicoId))!.GetMaxLength().Should().Be(36);

        var version = convocatoria.FindProperty(nameof(Convocatoria.Version));
        version.Should().NotBeNull();
        version!.IsConcurrencyToken.Should().BeTrue();
    }

    [Fact]
    public void Debe_ConfigurarEsquemaDeIdempotenciaYActivacionDeReservas_EnModeloEfCore()
    {
        using var contexto = CrearContextoModelo();
        var modelo = contexto.GetService<IDesignTimeModel>().Model;

        var idempotencia = modelo.FindEntityType(typeof(RegistroIdempotencia));
        idempotencia.Should().NotBeNull();
        idempotencia!.GetSchema().Should().Be(ProgramasDbContext.Esquema);
        idempotencia.GetTableName().Should().Be("idempotencia_operaciones");
        idempotencia.FindProperty(nameof(RegistroIdempotencia.Id))!.ValueGenerated.Should().Be(ValueGenerated.Never);
        idempotencia.FindProperty(nameof(RegistroIdempotencia.RespuestaJson))!.GetColumnType().Should().Be("jsonb");
        idempotencia.FindProperty(nameof(RegistroIdempotencia.ClaveIdempotencia))!.GetMaxLength().Should().Be(200);
        idempotencia.GetIndexes()
            .Should().Contain(indice => indice.IsUnique
                && indice.GetDatabaseName() == "ux_idempotencia_operaciones_clave_operacion");

        var programa = modelo.FindEntityType(typeof(ProgramaBeca))!;
        var comprometidoActivas = programa.FindProperty(nameof(ProgramaBeca.ComprometidoBecasActivas));
        comprometidoActivas.Should().NotBeNull();
        comprometidoActivas!.GetColumnName().Should().Be("comprometido_becas_activas");
        comprometidoActivas.GetPrecision().Should().Be(18);
        comprometidoActivas.GetScale().Should().Be(2);

        var comprometidoSuspendidas = programa.FindProperty(nameof(ProgramaBeca.ComprometidoBecasSuspendidas));
        comprometidoSuspendidas.Should().NotBeNull();
        comprometidoSuspendidas!.GetColumnName().Should().Be("comprometido_becas_suspendidas");
        comprometidoSuspendidas.GetPrecision().Should().Be(18);
        comprometidoSuspendidas.GetScale().Should().Be(2);

        var cuposSuspendidos = programa.FindProperty(nameof(ProgramaBeca.CuposSuspendidos));
        cuposSuspendidos.Should().NotBeNull();
        cuposSuspendidos!.GetColumnName().Should().Be("cupos_suspendidos");

        programa.GetCheckConstraints().Select(restriccion => restriccion.Name)
            .Should().Contain([
                "ck_programa_beca_comprometido_activas_no_negativo",
                "ck_programa_beca_comprometido_suspendidas_no_negativo",
                "ck_programa_beca_cupos_suspendidos_no_negativo",
                "ck_programa_beca_cupos_dentro_de_limite",
                "ck_programa_beca_presupuesto_dentro_de_limite"
            ]);
        programa.GetCheckConstraints()
            .Single(restriccion => restriccion.Name == "ck_programa_beca_presupuesto_dentro_de_limite")
            .Sql.Should().Contain("comprometido_becas_suspendidas");
        programa.GetCheckConstraints()
            .Single(restriccion => restriccion.Name == "ck_programa_beca_cupos_dentro_de_limite")
            .Sql.Should().Contain("cupos_suspendidos");

        var reserva = modelo.FindEntityType(typeof(ReservaPresupuestaria))!;
        reserva.FindProperty(nameof(ReservaPresupuestaria.TipoReserva))!.GetColumnName().Should().Be("tipo_reserva");
        reserva.FindProperty(nameof(ReservaPresupuestaria.Cupos))!.GetColumnName().Should().Be("cupos");
        reserva.FindProperty(nameof(ReservaPresupuestaria.ExpiraEn))!.GetColumnType().Should().Be("timestamptz");
        reserva.GetIndexes()
            .Should().Contain(indice => indice.GetDatabaseName() == "ix_reservas_presupuestarias_estado_expira_en");
        reserva.GetCheckConstraints()
            .Single(restriccion => restriccion.Name == "ck_reserva_presupuestaria_estado_valido")
            .Sql.Should().Contain("ACTIVADA");

        var movimiento = modelo.FindEntityType(typeof(MovimientoPresupuestario))!;
        movimiento.FindProperty(nameof(MovimientoPresupuestario.BecaId))!.GetColumnName().Should().Be("beca_id");
        movimiento.GetIndexes()
            .Should().Contain(indice => indice.GetDatabaseName() == "ix_movimiento_presupuestario_programa_beca");
        var sqlTipoMovimiento = movimiento.GetCheckConstraints()
            .Single(restriccion => restriccion.Name == "ck_movimiento_presupuestario_tipo_valido")
            .Sql;
        sqlTipoMovimiento.Should().Contain("CONFIRMACION_RESERVA");
        sqlTipoMovimiento.Should().Contain("ACTIVACION_BECA");
        sqlTipoMovimiento.Should().Contain("SUSPENSION_BECA");
        sqlTipoMovimiento.Should().Contain("REANUDACION_BECA");
        sqlTipoMovimiento.Should().Contain("REVOCACION_BECA");
        sqlTipoMovimiento.Should().Contain("EXPIRACION_RESERVA");
        sqlTipoMovimiento.Should().Contain("CONCLUSION_BECA");
    }

    [Fact]
    public void Debe_ConfigurarCalendarioAcademicoYPlanDesembolsos_ConIndicesUnicosCheckConstraintsYReconciliacionCuotas()
    {
        using var contexto = CrearContextoModelo();
        var modelo = contexto.GetService<IDesignTimeModel>().Model;

        var calendario = modelo.FindEntityType(typeof(CalendarioAcademicoPrograma))!;
        calendario.GetIndexes()
            .Should().Contain(idx => idx.IsUnique && idx.GetDatabaseName() == "ux_calendarios_academicos_programa_periodo");
        calendario.GetCheckConstraints()
            .Should().Contain(ck => ck.Name == "ck_calendarios_academicos_ventana_renovacion");
        calendario.GetCheckConstraints()
            .Should().Contain(ck => ck.Name == "ck_calendarios_academicos_periodo_siguiente_distinto");
        calendario.FindProperty(nameof(CalendarioAcademicoPrograma.PeriodoSiguienteId))!
            .GetColumnName().Should().Be("periodo_siguiente_id");

        var plan = modelo.FindEntityType(typeof(PlanDesembolsoPrograma))!;
        plan.FindProperty(nameof(PlanDesembolsoPrograma.CostoMatriculaReferenciaId))!
            .GetColumnName().Should().Be("costo_matricula_referencia_id");
        plan.FindProperty(nameof(PlanDesembolsoPrograma.RequiereNuevaFirma))!
            .GetColumnName().Should().Be("requiere_nueva_firma");
        plan.FindProperty(nameof(PlanDesembolsoPrograma.UrlPlantillaCompromiso))!
            .GetColumnName().Should().Be("url_plantilla_compromiso");
        plan.GetForeignKeys()
            .Should().Contain(fk => fk.GetConstraintName() == "fk_planes_desembolso_programa_costo_matricula");
        plan.GetIndexes()
            .Should().Contain(idx => idx.IsUnique && idx.GetDatabaseName() == "ux_planes_desembolso_programa_periodo");
        plan.GetCheckConstraints()
            .Single(ck => ck.Name == "ck_planes_desembolso_frecuencia_valida")
            .Sql.Should().Contain("MENSUAL").And.Contain("SEMESTRAL");
        plan.GetCheckConstraints()
            .Single(ck => ck.Name == "ck_planes_desembolso_destinatario_valido")
            .Sql.Should().Contain("BECARIO").And.Contain("INSTITUCION");
        plan.GetCheckConstraints()
            .Should().Contain(ck => ck.Name == "ck_planes_desembolso_fechas_validas");

        var cuota = modelo.FindEntityType(typeof(CuotaPlanDesembolso))!;
        cuota.GetIndexes()
            .Should().Contain(idx => idx.IsUnique && idx.GetDatabaseName() == "ux_cuotas_plan_desembolso_plan_numero");
        cuota.GetCheckConstraints()
            .Should().Contain(ck => ck.Name == "ck_cuotas_plan_desembolso_numero_positivo");
        cuota.GetCheckConstraints()
            .Should().Contain(ck => ck.Name == "ck_cuotas_plan_desembolso_monto_positivo");

        // Verifica que el upsert de cuotas modifica in-place 1..2 y elimina la 3 sin generar INSERT duplicado.
        var actorId = UuidV7.Nuevo();
        var periodoId = UuidV7.Nuevo();
        var programa = ProgramaBeca.Crear(
            "BECA-EF-PLAN",
            "Beca Plan EF",
            "Programa prueba EF",
            new PoliticaCobertura(ModalidadCobertura.MontoFijo, 0.00m, 300.00m, "USD"),
            5,
            4,
            periodoId.ToString("D"),
            new DateOnly(2027, 1, 1),
            new DateOnly(2028, 12, 31),
            false,
            true,
            null,
            actorId);

        var planInicial = programa.ConfigurarPlanDesembolsos(
            periodoId,
            FrecuenciaDesembolso.Mensual,
            DestinatarioPago.Becario,
            new DateOnly(2027, 1, 1),
            new DateOnly(2027, 6, 30),
            [
                new DefinicionCuotaPlanDesembolso(1, new DateOnly(2027, 2, 1), 100.00m),
                new DefinicionCuotaPlanDesembolso(2, new DateOnly(2027, 3, 1), 100.00m),
                new DefinicionCuotaPlanDesembolso(3, new DateOnly(2027, 4, 1), 100.00m)
            ],
            true,
            actorId);

        contexto.Attach(programa);
        contexto.ChangeTracker.DetectChanges();

        var cuota1 = planInicial.Cuotas.Single(c => c.NumeroCuota == 1);
        var cuota2 = planInicial.Cuotas.Single(c => c.NumeroCuota == 2);
        var cuota3 = planInicial.Cuotas.Single(c => c.NumeroCuota == 3);

        programa.ConfigurarPlanDesembolsos(
            periodoId,
            FrecuenciaDesembolso.Semestral,
            DestinatarioPago.Institucion,
            new DateOnly(2027, 1, 1),
            new DateOnly(2027, 6, 30),
            [
                new DefinicionCuotaPlanDesembolso(1, new DateOnly(2027, 2, 15), 250.50m),
                new DefinicionCuotaPlanDesembolso(2, new DateOnly(2027, 5, 15), 250.50m)
            ],
            true,
            actorId);

        contexto.ChangeTracker.DetectChanges();

        contexto.Entry(cuota1).State.Should().Be(EntityState.Modified);
        contexto.Entry(cuota2).State.Should().Be(EntityState.Modified);
        contexto.Entry(cuota3).State.Should().Be(EntityState.Deleted);
    }

    private static IProperty ObtenerPropiedad(
        IModel modelo,
        Type tipo,
        string rutaPropiedad)
    {
        var entidad = modelo.FindEntityType(tipo)
            ?? throw new InvalidOperationException($"No se encontró la entidad {tipo.Name}.");

        var partes = rutaPropiedad.Split('.');
        IProperty? propiedad = null;

        foreach (var parte in partes)
        {
            propiedad = entidad.FindProperty(parte);
            if (propiedad is not null)
            {
                return propiedad;
            }

            entidad = entidad.FindNavigation(parte)?.TargetEntityType
                ?? throw new InvalidOperationException(
                    $"No se encontró la propiedad o navegación {parte} en {tipo.Name}.");
        }

        return propiedad
            ?? throw new InvalidOperationException($"No se encontró la propiedad {rutaPropiedad}.");
    }
}

