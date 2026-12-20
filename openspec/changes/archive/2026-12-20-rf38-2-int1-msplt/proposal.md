# Proposal: Activación Manual del Periodo Vigente y Continuidad de Trámites en Curso (RF-38 / HU 38.2)

## Why

Con **HU 38.1** ya quedaron implementados en `MS-PLT` el agregado `PeriodoAcademico`, la mutabilidad controlada por estado (`PROGRAMADO`, `VIGENTE`, `FINALIZADO`), el índice único parcial `ux_periodos_academicos_unico_actual` (`WHERE es_actual = true`) y los contratos internos de lectura para `MS-PRG`, `MS-POS` y `MS-BEC`. Falta cerrar **HU 38.2**, que implementa la transición institucional controlada por Dirección (`RN-PLT-04` y estrategia de concurrencia `C7` del DDD V7): promover manualmente el siguiente periodo `PROGRAMADO` a `VIGENTE` cerrando atómicamente el periodo saliente a `FINALIZADO`, con alerta preventiva no automática, doble confirmación explícita, irreversibilidad histórica y continuidad total de los trámites vinculados al `periodoAcademicoId` anterior.

## What Changes

- **Dominio (`Ascenso.Plataforma.Domain`):**
  - Nuevo permiso atómico semilla `CatalogoRbacSistema.PermisoCalendarioActivarPeriodo` (`"calendario:activar_periodo"`, `esSensible = true`), asignado por defecto únicamente al rol base `DIRECCION`, más método encapsulado `Rol.AsegurarPermisoSemilla(...)` para siembra idempotente.
  - Excepciones tipadas: `TransicionPeriodoInvalidaException` (`409 TRANSICION_INVALIDA`) y `ConfirmacionActivacionPeriodoRequeridaException` (`400 CONFIRMACION_ACTIVACION_REQUERIDA`).
  - Ajuste en `PeriodoAcademico.MarcarComoVigente` y `PeriodoAcademico.MarcarComoFinalizado` para lanzar `TransicionPeriodoInvalidaException` (`409 TRANSICION_INVALIDA`) ante cualquier intento de reactivar un periodo `FINALIZADO`, re-activar uno ya `VIGENTE` o cerrar uno no `VIGENTE`.
  - Servicio de dominio puro `PoliticaActivacionCalendario` que determina el único candidato `PROGRAMADO` elegible en `OrdenSecuencia` (el siguiente inmediato al `VIGENTE` actual, o el primero en `OrdenSecuencia` si aún no existe ningún `VIGENTE` ni `FINALIZADO`), valida que no se salten periodos intermedios (`409 TRANSICION_INVALIDA`) y calcula la alerta preventiva en zona horaria institucional (`America/Caracas`, `UTC-4`) sin mutar estado.
  - Evento de dominio `PeriodoAcademicoActivadoEvento` (`PeriodoSalienteId`, `CodigoSaliente`, `PeriodoEntranteId`, `CodigoEntrante`, `UsuarioActorId`, `FechaUtc`, `VersionEntrante`) y extensión del puerto `IPublicadorEventosPlataforma`.
- **Aplicación (`Ascenso.Plataforma.Application/Calendario`):**
  - `ObtenerEstadoActivacionCalendarioQuery` / `ObtenerEstadoActivacionCalendarioQueryHandler`: devuelve en una sola consulta cohesiva `PeriodoVigenteActual`, `SiguientePeriodoProgramado`, `RequiereAlertaPreventiva`, `DiasTranscurridosDesdeFechaInicio` y `FechaReferenciaServidor`.
  - `ActivarPeriodoAcademicoCommand` / `Validator` / `Handler`: exige `ConfirmacionExplicita == true` (`400 CONFIRMACION_ACTIVACION_REQUERIDA`), valida versiones optimistas (`VersionEntrante` y `VersionSaliente` cuando exista saliente → `409 CONCURRENCY_CONFLICT`), ejecuta la transición atómica `C7` dentro de `IUnitOfWork.EjecutarEnTransaccionAsync` (persistiendo primero el cierre del saliente y enseguida la activación del entrante para evitar colisiones de orden de batching en EF Core sobre `ux_periodos_academicos_unico_actual`) y difunde post-commit hacia `MS-AUD` (`IPublicadorAuditoria`) y RabbitMQ (`PeriodoAcademicoActivadoPayload`).
- **Infraestructura (`Ascenso.Plataforma.Infrastructure`):**
  - Actualización idempotente de `InicializadorSemillaRbac` para asegurar que `DIRECCION` reciba `calendario:activar_periodo` incluso en bases de datos ya sembradas previamente.
  - Implementación de `PublicarPeriodoAcademicoActivadoAsync` en `PublicadorEventosPlataformaMassTransit` y `PublicadorEventosPlataformaSinOperacion`.
  - *(Sin migración nueva de esquema: la columna `es_actual` y el índice único parcial `ux_periodos_academicos_unico_actual` ya existen desde HU 38.1).*
- **API REST y Documentación de Estándar (`Ascenso.Plataforma.Api` + `docs/`):**
  - Nueva política PBAC `PoliticasPermisosPlataforma.ActivacionPeriodoCalendario` (`calendario:activar_periodo`).
  - Nuevos endpoints en `PeriodosAcademicosController` protegidos con PBAC `calendario:activar_periodo` + 2FA obligatorio (`FiltroSegundoFactorRequerido`, sin OTP):
    - `GET /api/v1/periodos-academicos/estado-activacion`
    - `POST /api/v1/periodos-academicos/{periodoAcademicoId:guid}/activar`
  - Documentación del permiso `calendario:activar_periodo` en `docs/est_ndar_de_permisos_y_realm.md` §4 para mantener alineado al equipo y al frontend.

## Capabilities

### New Capabilities
- Ninguna capacidad nueva independiente; se amplían las capacidades existentes de `ms-plt`.

### Modified Capabilities
- `ms-plt/calendario-academico`: agrega la consulta de estado/alerta preventiva de activación y la activación manual atómica e irreversible del siguiente periodo académico (`RN-PLT-04`, `C7`).
- `ms-plt/rbac`: incorpora el permiso atómico sensible `calendario:activar_periodo` asignado por defecto únicamente al rol base `DIRECCION`.

## Impact

- **Alcance estricto:** `Apps/services/ms-plt/`, `openspec/` y la nota documental del permiso en `docs/est_ndar_de_permisos_y_realm.md`. No modifica `MS-PRG`, `MS-POS`, `MS-BEC`, `frontend` ni `deploy/keycloak/ascenso-realm.json`.
- **Continuidad operativa garantizada:** el periodo saliente queda en estado `FINALIZADO` (`esActual = false`) totalmente consultable por `GET /api/v1/periodos-academicos/{id}` y `GET /internal/v1/periodos-academicos/{id}`, sin afectar renovaciones, reportes ni desembolsos asociados a su `periodoAcademicoId` en `MS-BEC`, mientras `GET /internal/v1/periodos-academicos/actual` pasa atómicamente a devolver el nuevo periodo `VIGENTE`.
- **Cierre completo de RF-38:** al archivar este cambio quedan cerrados al 100% todos los requerimientos funcionales (`RF-01` a `RF-05`, `RF-32`, `RF-37` y `RF-38`) asignados al Integrante 1 en ambos roadmaps.
