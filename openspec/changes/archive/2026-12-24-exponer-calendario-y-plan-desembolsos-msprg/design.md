# Design

## Context

Ver `proposal.md` para la motivación y el alcance de la Etapa 2 de alineación entre `MS-PRG` y `MS-BEC`.

Estado actual verificado en el repositorio:
- En `MS-BEC` (`Apps/services/ms-becas/Ascenso.Becas.Infrastructure/Clientes/`):
  - `CalendarioAcademicoProgramaClient.cs` consulta `GET internal/v1/programas/{programaBecaId}/periodos/{periodoAcademicoId}/calendario-academico`, interpreta `404` como ausencia de configuración (`return null`, que `MS-BEC` traduce a `422 CONFIGURACION_PROGRAMA_NO_DISPONIBLE`), interpreta cualquier otro código distinto de `200` como fallo de dependencia (`503`), y exige en `200 OK`: `programaBecaId` y `periodoAcademicoId` coincidentes, `fechaLimiteReporteAcademico` no nula/no default (`YYYY-MM-DD`) y `activo == true`.
  - `PlanDesembolsoProgramaClient.cs` consulta `GET internal/v1/programas/{programaBecaId}/periodos/{periodoAcademicoId}/plan-desembolsos`, interpreta `404` como ausencia de configuración (`return null`) y cualquier otro código distinto de `200` como fallo de dependencia (`503`), y valida estrictamente en `200 OK`: `programaBecaId`, `periodoAcademicoId`, `frecuencia` (`MENSUAL` | `SEMESTRAL`), `destinatario` (`BECARIO` | `INSTITUCION`), `fechaInicio <= fechaFin`, `cuotas` no vacía con `numeroCuota` consecutivo `1..N`, `fechaProgramada` dentro de `[fechaInicio, fechaFin]` en orden no decreciente y `monto > 0` con máximo 2 decimales. Luego contrasta `[fechaInicio, fechaFin]` contra `MS-PLT` (`GET internal/v1/periodos-academicos/{periodoAcademicoId}`).
- En `MS-PRG` (`Apps/services/ms-prg/`):
  - `ProgramaBeca` solo modela `PoliticaCobertura` (`Modalidad`, `PorcentajeCobertura`, `MontoFijoPeriodo`, `Moneda`), `VigenciaDesde`/`VigenciaHasta` globales, `PeriodoInicialId`, `DuracionPeriodos`, `CriteriosElegibilidad`, `CondicionesPermanencia`, asignaciones, reservas y movimientos.
  - No existen todavía las entidades `CalendarioAcademicoPrograma` ni `PlanDesembolsoPrograma` en `Ascenso.Programas.Domain` ni tablas correspondientes en `ProgramasDbContext` (`esquema = programas`).
  - `docs/Explicacion_del_DDD_V7.md` define explícitamente `CalendarioAcademicoPrograma` como entidad hija de `ProgramaBeca` (`ProgramaBeca "1" *-- "0..*" CalendarioAcademicoPrograma : planifica`) con `id`, `programaBecaId`, `periodoAcademicoId`, `ventanaRenovacionInicio`, `ventanaRenovacionFin`, `fechaLimiteReporteAcademico` y `activo`.

## Goals / Non-Goals

**Goals:**
- Persistir como fuente de verdad en `MS-PRG` tanto el calendario académico por `(programaBecaId, periodoAcademicoId)` como el plan de desembolsos oficial con sus cuotas ordenadas, con invariantes de dominio y restricciones SQL equivalentes a las que validan los clientes de `MS-BEC`.
- Exponer ambos contratos internos de lectura bajo `ProgramasInternosController` (`GET /internal/v1/programas/{programaBecaId:guid}/periodos/{periodoAcademicoId:guid}/calendario-academico` y `plan-desembolsos`) con `IProgramaInternoReader` (`AsNoTracking`) y política PBAC `programas:leer`.
- Exponer endpoints administrativos `PUT` en `ProgramasController` (`programas:editar`) para configurar ambos recursos por programa y período sin depender de inserciones manuales en base de datos.
- Preparar el esquema de `CalendarioAcademicoPrograma` con `ventanaRenovacionInicio` y `ventanaRenovacionFin` opcionales desde hoy para evitar migraciones destructivas en la Etapa 3.

**Non-Goals:**
- No derivar sintéticamente `fechaLimiteReporteAcademico` ni dividir heurísticamente montos en cuotas desde `PoliticaCobertura` o `VigenciaDesde`/`VigenciaHasta`.
- No encender `CalendarioAcademicoContratoConfirmado` ni `PlanDesembolsosContratoConfirmado` en `MS-BEC`.
- No llamar desde `MS-PRG` a `MS-PLT` durante la lectura interna del plan (el contraste con los límites institucionales del período lo ejecuta `MS-BEC` al validar con `MS-PLT`).
- No implementar las 5 rutas de la Etapa 3 (`siguiente`, `renovacion`, `disponibilidad-renovacion`, `plan-renovacion` ni política de pausa).

## Decisions

### 1. Origen de `fechaLimiteReporteAcademico` y de `cuotas` del plan: persistencia explícita por `(programaBecaId, periodoAcademicoId)` con migración EF Core
- **Decisión:** Persistir dos nuevas entidades hijas dentro del agregado `ProgramaBeca` en el esquema `programas`:
  1. `CalendarioAcademicoPrograma` (`programas.calendarios_academicos_programa`):
     - `id` (`uuid`, PK, UUIDv7), `programa_beca_id` (`uuid`, FK a `programas_beca`), `periodo_academico_id` (`uuid`, NOT NULL), `fecha_limite_reporte_academico` (`date`, NOT NULL), `ventana_renovacion_inicio` (`date`, NULL), `ventana_renovacion_fin` (`date`, NULL), `activo` (`boolean`, NOT NULL), más columnas de auditoría de `EntidadAuditable`.
     - Índice único: `ux_calendarios_academicos_programa_periodo` sobre `(programa_beca_id, periodo_academico_id)`.
     - Check constraint: `(ventana_renovacion_inicio IS NULL AND ventana_renovacion_fin IS NULL) OR (ventana_renovacion_inicio IS NOT NULL AND ventana_renovacion_fin IS NOT NULL AND ventana_renovacion_fin >= ventana_renovacion_inicio)`.
  2. `PlanDesembolsoPrograma` (`programas.planes_desembolso_programa`) + `CuotaPlanDesembolso` (`programas.cuotas_plan_desembolso`):
     - `PlanDesembolsoPrograma`: `id` (`uuid`, PK, UUIDv7), `programa_beca_id` (`uuid`, FK a `programas_beca`), `periodo_academico_id` (`uuid`, NOT NULL), `frecuencia` (`varchar(20)`, `MENSUAL` | `SEMESTRAL`), `destinatario` (`varchar(20)`, `BECARIO` | `INSTITUCION`), `fecha_inicio` (`date`, NOT NULL), `fecha_fin` (`date`, NOT NULL, CHECK `fecha_fin >= fecha_inicio`), `activo` (`boolean`, NOT NULL), más auditoría de `EntidadAuditable`.
     - Índice único: `ux_planes_desembolso_programa_periodo` sobre `(programa_beca_id, periodo_academico_id)`.
     - `CuotaPlanDesembolso`: `id` (`uuid`, PK, UUIDv7), `plan_desembolso_programa_id` (`uuid`, FK con `OnDelete(DeleteBehavior.Cascade)` al reemplazar el plan), `numero_cuota` (`integer`, CHECK `numero_cuota >= 1`), `fecha_programada` (`date`, NOT NULL), `monto` (`numeric(18,2)`, CHECK `monto > 0`).
     - Índice único: `ux_cuotas_plan_desembolso_plan_numero` sobre `(plan_desembolso_programa_id, numero_cuota)`.
- **Justificación:**
  - `ProgramaBeca` no contiene `fechaLimiteReporteAcademico`, `frecuencia`, `destinatario` ni fechas/montos de cuotas por período; además `PoliticaCobertura` puede ser `TOTAL` o `PARCIAL` con `MontoFijoPeriodo = 0`, por lo que es imposible derivar un plan determinista sin configuración explícita.
  - Persistiéndolo explícitamente se garantiza el contrato de `docs/contratos/ms-bec/desembolsos-api.md` ("nunca se inventan cuotas") y se alinea con `CalendarioAcademicoPrograma` del DDD V7.
- **Alternativa descartada:** Calcular cuotas dinámicamente desde `PoliticaCobertura.MontoFijoPeriodo` y `VigenciaDesde`/`VigenciaHasta`. Descartada porque falla para modalidades `TOTAL`/`PARCIAL`, carece de `frecuencia`/`destinatario` reales y produciría fechas fuera del período institucional de `MS-PLT`.

### 2. Enumeraciones de dominio en español y serialización en MAYÚSCULAS
- **Decisión:** Agregar en `Ascenso.Programas.Domain/Enums/`:
  - `FrecuenciaDesembolso`: `Mensual = 1`, `Semestral = 2` (serializado vía `CodigoEnum` como `"MENSUAL"` / `"SEMESTRAL"`).
  - `DestinatarioPago`: `Becario = 1`, `Institucion = 2` (serializado vía `CodigoEnum` como `"BECARIO"` / `"INSTITUCION"`).
- **Justificación:** Cumple la convención DDD del repositorio (`VARCHAR` en MAYÚSCULAS) y coincide literalmente con los códigos que `PlanDesembolsoProgramaClient.cs` valida en `MS-BEC`.

### 3. Semántica de códigos HTTP (`404` vs `422` vs `400`) en las rutas internas
- **Decisión:** Responder `404 Not Found` (con `ProblemDetails` y `codigo` específico) para los tres escenarios de ausencia/inactividad:
  - Programa inexistente → `404` (`PROGRAMA_BECA_NO_ENCONTRADO`).
  - Programa en estado no operativo (`Borrador`, `Cerrado`, `Archivado`) → `404` (`PROGRAMA_BECA_INACTIVO`).
  - Período sin calendario/plan registrado o con `activo == false` → `404` (`CALENDARIO_ACADEMICO_NO_ENCONTRADO` / `PLAN_DESEMBOLSOS_NO_ENCONTRADO`).
  - Parámetros vacíos (`Guid.Empty`) → `400 Bad Request` (`SOLICITUD_INVALIDA`).
- **Justificación:** Tanto `CalendarioAcademicoProgramaClient` como `PlanDesembolsoProgramaClient` en `MS-BEC` tratan `404` como `return null` (bloqueo limpio `422 CONFIGURACION_PROGRAMA_NO_DISPONIBLE` en `MS-BEC`), mientras que cualquier código distinto de `200` y `404` (incluido `422`) o un `200` con `activo: false` dispara `DependenciaNoDisponibleException` (`503`). Devolver `404` con códigos `ProblemDetails` diferenciados satisface ambos clientes sin falsos `503` y conserva observabilidad exacta.
- **Alternativa descartada:** Devolver `422` cuando el programa está inactivo o `200` con `activo: false`. Descartada porque ambos casos rompen el manejo actual de `MS-BEC` y escalan innecesariamente a `503`.

### 4. Endpoints administrativos mínimos (`PUT` upsert) para configuración por período
- **Decisión:** Incorporar en `ProgramasController` (`/api/v1/programas`):
  - `PUT {programaId:guid}/periodos/{periodoAcademicoId:guid}/calendario-academico` (`[Authorize(Policy = PermisosPrograma.Editar)]`)
  - `PUT {programaId:guid}/periodos/{periodoAcademicoId:guid}/plan-desembolsos` (`[Authorize(Policy = PermisosPrograma.Editar)]`)
  Ambos ejecutan upsert encapsulado mediante métodos de dominio en `ProgramaBeca` (`ConfigurarCalendarioAcademico` y `ConfigurarPlanDesembolsos`), rechazando modificación cuando el programa está `Cerrado` o `Archivado`.
- **Justificación:** Permite configurar y probar de punta a punta las rutas internas mediante la API administrativa oficial (y en pruebas de integración y E2E), respetando el encapsulamiento DDD del agregado `ProgramaBeca`.

### 5. Separación CQRS-Lite en consultas internas (`IProgramaInternoReader`)
- **Decisión:** Ampliar `IProgramaInternoReader` con dos métodos de lectura `AsNoTracking`:
  - `ObtenerDatosCalendarioAcademicoAsync(Guid programaBecaId, Guid periodoAcademicoId, CancellationToken cancellationToken = default)`
  - `ObtenerDatosPlanDesembolsosAsync(Guid programaBecaId, Guid periodoAcademicoId, CancellationToken cancellationToken = default)` (incluyendo `Cuotas` ordenadas por `NumeroCuota`).
  Crear `ObtenerCalendarioAcademicoInternoQuery` / `QueryHandler` y `ObtenerPlanDesembolsosInternoQuery` / `QueryHandler`, proyectando a `CalendarioAcademicoInternoDto` y `PlanDesembolsoInternoDto` (`CuotaPlanDesembolsoInternoDto`) en `ProgramaInternoDtos.cs`.
- **Justificación:** Mantiene el mismo patrón ya establecido por `ObtenerCondicionesProgramaInterno` y `ObtenerDisponibilidadProgramaInterno`, evitando cargar colecciones innecesarias del agregado en lecturas internas de alta frecuencia.

## Risks / Trade-offs

- **[Cambio de plan entre emisión y aceptación de oferta]** → `MS-BEC` fotografía las cuotas al activar la beca y documenta en `acuerdos-pendientes.md` que el versionado formal del plan puede evaluarse después. Mitigación: el upsert administrativo queda auditado en `EntidadAuditable` (`fecha_modificacion`, `usuario_modificacion_id`) y las cuotas se reemplazan atómicamente en una sola transacción, garantizando lecturas consistentes.
- **[Desfase de fechas entre `MS-PRG` y `MS-PLT`]** → Como `MS-PRG` no consulta `MS-PLT` en la Etapa 2, un operador podría configurar un plan cuyas fechas excedan el período oficial en `MS-PLT`. Mitigación: `PlanDesembolsoProgramaClient` en `MS-BEC` ya realiza el contraste obligatorio contra `MS-PLT` y falla cerrado si las fechas exceden el período institucional; las banderas de `MS-BEC` permanecen en `false` hasta validar E2E con ambos servicios.
- **[Compatibilidad con Etapa 3]** → `CalendarioAcademicoPrograma` se usa también en la Etapa 3 para ventanas de renovación. Mitigación: las columnas `ventana_renovacion_inicio` y `ventana_renovacion_fin` (nullable) se incluyen desde esta migración para que la Etapa 3 reutilice la misma tabla sin alterar la clave única ni las consultas de Etapa 2.

## Migration Plan

1. Generar una única migración aditiva EF Core en `Apps/services/ms-prg/Ascenso.Programas.Infrastructure/Persistence/Migrations/` que cree las tablas `programas.calendarios_academicos_programa`, `programas.planes_desembolso_programa` y `programas.cuotas_plan_desembolso` con sus claves foráneas, índices únicos y restricciones `CHECK`.
2. Desplegar `MS-PRG` con la migración aplicada. Al ser puramente aditiva, no rompe ningún endpoint ni consumidor existente.
3. Mantener `CalendarioAcademicoContratoConfirmado = false` y `PlanDesembolsosContratoConfirmado = false` en `MS-BEC` hasta completar pruebas E2E con `MS-PRG` (y `MS-PLT` para `PeriodoPorIdContratoConfirmado`).
4. **Rollback:** Revertir la migración eliminando las tres tablas nuevas (`Down()`), sin pérdida de datos en las tablas existentes de `MS-PRG`.
