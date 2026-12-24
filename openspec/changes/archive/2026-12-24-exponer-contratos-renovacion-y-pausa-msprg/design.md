# Design

## Context

Ver `proposal.md` para la motivación y el alcance de la Etapa 3 (final) de alineación entre `MS-PRG` y `MS-BEC`.

Estado actual verificado tras la Etapa 2 en `MS-PRG` y los 4 clientes de `MS-BEC`:
- **Datos ya existentes en `MS-PRG`:**
  - `CalendarioAcademicoPrograma` (`programas.calendarios_academicos_programa`) ya persiste `fecha_limite_reporte_academico`, `ventana_renovacion_inicio`, `ventana_renovacion_fin` y `activo` por `(programa_beca_id, periodo_academico_id)`.
  - `ProgramaBeca.CondicionesPermanencia` ya persiste `permite_renovacion_tardia` (`PermiteRenovacionTardiaExcepcional`) y `duracion_maxima_pausa_periodos` (`DuracionMaximaPausaPeriodos`), además de `promedio_minimo_renovacion`, `materias_minimas_aprobadas`, `maximo_materias_reprobadas`, `horas_servicio_periodo` y `consecuencia_incumplimiento`.
  - `ProgramaBeca` ya persiste `Nombre`, `PermiteAcumulacion`, `RequiereCompromisoFirmado`, `PoliticaCobertura`, `Estado` y `PresupuestoDisponible` (propiedad calculada).
  - `PlanDesembolsoPrograma` + `CuotaPlanDesembolso` ya persisten `frecuencia`, `destinatario`, `fecha_inicio`, `fecha_fin`, `activo` y `cuotas[]`.
  - `CostoMatriculaReferencia` (`programas.costos_matricula_referencia`) ya persiste `id`, `carrera_elegible_id`, `periodo_academico_id`, `monto_referencia_matricula`, `moneda`, `numero_version`, `fecha_vigencia_desde`, `fecha_vigencia_hasta` y `estado`.
- **Brechas exactas frente a los clientes de `MS-BEC`:**
  1. `PeriodoSiguienteRenovacionProgramaClient.cs` exige un enlace explícito `periodoOrigenId → periodoSiguienteId` (`!= periodoOrigenId`) junto con la ventana del período siguiente. `CalendarioAcademicoPrograma` aún no tiene `PeriodoSiguienteId`.
  2. `PlanNuevoPeriodoProgramaClient.cs` exige en `plan-renovacion` (sin `carreraId` en la ruta): `costoMatricula` vigente del período solicitado, `requiereNuevaFirma` (`bool`, no puede ser `true` si `requiereCompromisoFirmado == false`), `urlPlantillaCompromiso` (obligatoria si `requiereCompromisoFirmado == true`, `<= 2048` chars), y que la suma de `cuotas` sea igual al monto por período calculado según `PoliticaCobertura` y `costoMatricula.montoReferenciaMatricula`. `PlanDesembolsoPrograma` aún no almacena `costoMatriculaReferenciaId`, `requiereNuevaFirma` ni `urlPlantillaCompromiso`.
  3. `PoliticaPausaProgramaClient.cs` exige `estado == "ACTIVO"` explícitamente en `200 OK` (rechaza cualquier otro estado); y `404` devuelve `null`.

## Goals / Non-Goals

**Goals:**
- Reutilizar al máximo el modelo persistido de la Etapa 2 y agregar únicamente 4 columnas aditivas y retrocompatibles mediante una sola migración EF Core.
- Exponer las 5 rutas internas en `ProgramasInternosController` (`programas:leer`) sobre `IProgramaInternoReader` (`AsNoTracking`) con fidelidad 1:1 de contratos JSON, tipos (`DateOnly` `yyyy-MM-dd`, enums en MAYÚSCULAS) y manejo de errores (`404`/`400`/`401`/`403`).
- Mantener la retrocompatibilidad completa de los endpoints administrativos `PUT` existentes mediante campos opcionales.

**Non-Goals:**
- No encender ninguna bandera de contrato en `Apps/services/ms-becas/` (`appsettings.json`).
- No modificar clientes ni código de `MS-BEC` ni de `MS-PLT`.
- No comprometer presupuesto ni cupos en `disponibilidad-renovacion` (es una consulta preliminar de solo lectura).

## Decisions

### 1. Extensión aditiva del modelo con una única migración EF Core (`AgregarCamposRenovacionCalendarioYPlan`)
- **Decisión:** Agregar únicamente 4 columnas en tablas existentes del esquema `programas` (cero tablas nuevas):
  1. En `programas.calendarios_academicos_programa` (`CalendarioAcademicoPrograma`):
     - `periodo_siguiente_id` (`uuid`, `NULL`) con restricción `CHECK`: `ck_calendarios_academicos_periodo_siguiente_distinto` (`periodo_siguiente_id IS NULL OR periodo_siguiente_id <> periodo_academico_id`).
  2. En `programas.planes_desembolso_programa` (`PlanDesembolsoPrograma`):
     - `costo_matricula_referencia_id` (`uuid`, `NULL`) con FK opcional `fk_planes_desembolso_programa_costo_matricula` hacia `programas.costos_matricula_referencia(id)` (`OnDelete(DeleteBehavior.Restrict)`).
     - `requiere_nueva_firma` (`boolean`, `NOT NULL`, `DEFAULT false`).
     - `url_plantilla_compromiso` (`varchar(2048)`, `NULL`).
- **Justificación:**
  - `permiteRenovacionTardiaExcepcional` y `duracionMaximaPausaPeriodos` ya viven en `ProgramaBeca.CondicionesPermanencia` (no se duplican).
  - `ventanaRenovacionInicio` y `ventanaRenovacionFin` ya viven en `CalendarioAcademicoPrograma` desde la Etapa 2.
  - Agregar `periodo_siguiente_id` en `CalendarioAcademicoPrograma` evita crear una tabla separada de grafo de períodos y mantiene el vínculo auditado dentro del mismo agregado `ProgramaBeca`.
  - Agregar `costo_matricula_referencia_id`, `requiere_nueva_firma` y `url_plantilla_compromiso` en `PlanDesembolsoPrograma` permite que `plan-renovacion` resuelva un único arancel oficial y los requisitos de firma por `(programaBecaId, periodoSolicitadoId)` sin requerir `carreraId` en la URL.
- **Alternativa descartada:** Crear una tabla nueva `configuraciones_renovacion_programa`. Descartada porque duplicaría claves `(programa_beca_id, periodo_academico_id)` y dispersaría la configuración que ya pertenece a `CalendarioAcademicoPrograma` y `PlanDesembolsoPrograma`.

### 2. Resolución de arancel vigente y validación de consistencia financiera en `plan-renovacion`
- **Decisión:** En `ObtenerPlanRenovacionInternoQueryHandler`:
  1. Verificar que el programa exista (`404 PROGRAMA_BECA_NO_ENCONTRADO`), esté operativo (`Configurado` o `Activo`, si no `404 PROGRAMA_BECA_INACTIVO`), tenga `CondicionesPermanencia`, y tenga `PlanDesembolsoPrograma` activo con cuotas para `periodoSolicitadoId` (si no `404 PLAN_RENOVACION_NO_ENCONTRADO`).
  2. Resolver `CostoMatriculaReferencia`:
     - Si `PlanDesembolsoPrograma.CostoMatriculaReferenciaId` está informado, usarlo y validar que su `Estado == EstadoVersionCosto.Vigente` y su `PeriodoAcademicoId` coincida con `periodoSolicitadoId`.
     - Si es `null`, buscar en `IProgramaInternoReader` el `CostoMatriculaReferencia` más reciente en estado `Vigente` para `periodoSolicitadoId` perteneciente a alguna carrera de `programa.CriteriosElegibilidad.CarrerasElegiblesIds`.
     - Si no se encuentra ningún arancel vigente válido → `404 PLAN_RENOVACION_NO_ENCONTRADO`.
  3. Validar coherencia con las reglas de `PlanNuevoPeriodoProgramaClient`:
     - Si `plan.RequiereNuevaFirma && !programa.RequiereCompromisoFirmado` → `404 PLAN_RENOVACION_NO_ENCONTRADO` (además bloqueado en el `PUT` administrativo con `400`).
     - Si `programa.RequiereCompromisoFirmado && string.IsNullOrWhiteSpace(plan.UrlPlantillaCompromiso)` → `404 PLAN_RENOVACION_NO_ENCONTRADO`.
     - Calcular el monto esperado por período según `PoliticaCobertura` (`TOTAL` → `montoMatricula`, `PARCIAL` → `Round(montoMatricula * porcentaje / 100, 2, AwayFromZero)`, `MONTO_FIJO` → `Min(montoFijoPeriodo, montoMatricula)` o `montoFijoPeriodo` — verificar exactamente `CalculadoraMontoOferta.CalcularMontoPorPeriodo` de `MS-BEC` durante `apply`!) y confirmar que `plan.Cuotas.Sum(c => c.Monto) == montoEsperado` y `montoEsperado > 0`; si no coincide, responder `404 PLAN_RENOVACION_NO_ENCONTRADO` para que `MS-BEC` falle cerrado con `422` en lugar de `503`.
- **Justificación:** Evita devolver a `MS-BEC` un `200 OK` incompleto o inconsistente que dispararía `503 DependenciaNoDisponibleException`.

### 3. Reglas de estado operativo y `404` por ruta
- **`renovacion` y `siguiente`:** Programa en estado `Configurado` o `Activo` + `CondicionesPermanencia != null` + calendario(s) con `VentanaRenovacionInicio` y `VentanaRenovacionFin` presentes. Se respeta el valor booleano `calendario.Activo` en el DTO `200 OK` (porque `VentanaRenovacionProgramaClient` y `PeriodoSiguienteRenovacionProgramaClient` validan `activo != null` y `MS-BEC` usa `activo == false` para no concluir becas con ventanas inactivas).
- **`disponibilidad-renovacion`:** Programa en estado `Configurado` o `Activo`. Valida `montoSolicitado > 0` y `decimal.Round(montoSolicitado, 2) == montoSolicitado` (`400` en caso contrario). Evalúa `tieneDisponibilidad = programa.PresupuestoDisponible >= montoSolicitado` sin mutar estado.
- **`politica-pausa`:** Exige estrictamente `programa.Estado == EstadoProgramaBeca.Activo` (no `Configurado`, porque `PoliticaPausaProgramaClient` rechaza cualquier `estado != "ACTIVO"`) y `programa.CondicionesPermanencia != null`. Devuelve `duracionMaximaPausaPeriodos` (`>= 0`, donde `0` significa pausas deshabilitadas) y `estado: "ACTIVO"`.

### 4. Endpoints administrativos retrocompatibles (sin nuevas rutas)
- **Decisión:** Extender únicamente los DTOs de solicitud y respuesta de los dos `PUT` existentes en `ProgramasController` (`programas:editar`):
  - `ConfigurarCalendarioAcademicoRequest`: agregar `Guid? PeriodoSiguienteId = null`.
  - `ConfigurarPlanDesembolsosRequest`: agregar `Guid? CostoMatriculaReferenciaId = null`, `bool RequiereNuevaFirma = false`, `string? UrlPlantillaCompromiso = null`.
- **Justificación:** Cero ruptura sobre la Etapa 2 y cero proliferación de endpoints redundantes.

## Risks / Trade-offs

- **[Fórmula de monto por período en `plan-renovacion`]** → `PlanNuevoPeriodoProgramaClient` usa `CalculadoraMontoOferta.CalcularMontoPorPeriodo` de `MS-BEC`. Mitigación: durante `apply`, inspeccionar `CalculadoraMontoOferta.cs` en `MS-BEC` para replicar exactamente la misma fórmula de redondeo/tope en `ObtenerPlanRenovacionInternoQueryHandler` y cubrirla con pruebas unitarias para las 3 modalidades (`TOTAL`, `PARCIAL`, `MONTO_FIJO`).
- **[Contraste institucional de fechas con `MS-PLT`]** → `MS-PRG` no llama a `MS-PLT` en `plan-renovacion`; `MS-BEC` contrasta `[fechaInicio, fechaFin]` contra `MS-PLT` antes de crear la sucesora. Mitigación: mantener las banderas de `MS-BEC` en `false` hasta probar E2E con ambos servicios.

## Migration Plan

1. Generar la migración EF Core aditiva `AgregarCamposRenovacionCalendarioYPlan` en `Apps/services/ms-prg/Ascenso.Programas.Infrastructure/Persistence/Migrations/`.
2. Al ser columnas nuevas (nullable o con default `false`), la migración es 100% compatible con filas existentes en `calendarios_academicos_programa` y `planes_desembolso_programa`.
3. **Rollback:** `Down()` elimina las 4 columnas, la FK `fk_planes_desembolso_programa_costo_matricula` y el `CHECK` `ck_calendarios_academicos_periodo_siguiente_distinto` sin pérdida de datos previos.
