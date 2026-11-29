# Proposal

## Why

`RN-POS-06` (DDD V7 §4.2) exige que cualquier miembro del comité (evaluador) o coordinador pueda declarar un `ConflictoInteres` irreversible sobre una postulación, pero `MS-POS` solo tiene hoy un punto de extensión: el puerto `IVerificadorConflictoInteresDecisor` con un adaptador *no-op* (`VerificadorConflictoInteresDecisorSinOperacion`, siempre `false`) consumido únicamente por `ResolverCasoLimiteRanking` (RF-10). No existe el agregado `ConflictoInteres`, la transición `AsignacionEvaluacion → REASIGNADA_POR_CONFLICTO` nunca se dispara, ninguna `Evaluacion` pasa a `INVALIDADA_POR_CONFLICTO`, ni hay reemplazo del evaluador ni rastro de auditoría (RF-35). **HU 39.1** cierra **RF-39** y deja `RN-POS-06` efectiva en el servicio.

## What Changes

**Alcance: SOLO la HU 39.1 de RF-39 (Integrante 2, `MS-POS`), Evaluador y Coordinador juntos** bajo un único comando `RegistrarConflictoInteres`.

- **Nuevo agregado raíz `ConflictoInteres`** (`Domain/ConflictosInteres/Agregados/`), irreversible, con `rolDeclarante` (`EVALUADOR` | `COORDINADOR`), `motivoJustificado` obligatorio, `ipOrigen`, `estadoSeguimiento` (`REEMPLAZADO`, `REEMPLAZO_PENDIENTE`, `DELEGACION_PENDIENTE`, `DELEGADO`) y datos de delegación (`usuarioReemplazoDelegadoId`, `tipoDelegado`, ambos `null` al registrar).
- **Nuevo servicio de dominio `ServicioRegistroConflictoInteres`** que coordina agregados (`ConflictoInteres`, `AsignacionEvaluacion`, `Evaluacion`) y resuelve el rol declarante contra los roles reales del JWT (no se confía en el body).
- **Evaluador declarante:** su `AsignacionEvaluacion` pasa a `REASIGNADA_POR_CONFLICTO` (incluyendo la **nueva transición `COMPLETADA → REASIGNADA_POR_CONFLICTO`**), su `Evaluacion` (`BORRADOR` o `ENVIADA_DEFINITIVA`) pasa a `INVALIDADA_POR_CONFLICTO`, y se intenta **reasignación automática en la misma transacción** reutilizando `ServicioAsignacionEvaluadores` (excluyendo al declarante, a cualquier evaluador con conflicto sobre la postulación y a los ya asignados). Sin candidato elegible **no se aborta**: el conflicto queda persistido en `REEMPLAZO_PENDIENTE` (alerta para el coordinador).
- **Coordinador declarante:** se registra el conflicto en `DELEGACION_PENDIENTE` y se **bloquea de forma real** su facultad en `ResolverCasoLimiteRanking` (RF-10) y en `AutorizarExcepcionEvaluadorUnico` (alcance exacto de esa postulación), con `403 CONFLICTO_INTERES_DECISOR`. RF-04 `AnularElegibilidad` (aún inexistente) reutilizará el mismo puerto.
- **Segunda operación dedicada de delegación** (`DIRECCION` o rol habilitado distinto del coordinador inhabilitado) que fija `usuarioReemplazoDelegadoId` y `tipoDelegado` una sola vez.
- **Rechazo `409` si el ranking de la postulación ya está `CONFIRMADO`** (RF-09) para no alterar rankings cerrados; si hay consolidación `PROVISIONAL` se dispara su recálculo.
- **Clave de irreversibilidad:** índice único PostgreSQL `(usuario_declarante_id, postulacion_id)`; duplicado → `409 CONFLICTO_INTERES_YA_DECLARADO`.
- **Puerto `IPublicadorAuditoria` + adaptador temporal *no-op*** (sin MassTransit ni cambios en `packages.lock.json`) para RF-35/`DEC-08`; payload con `motivoJustificado`, ids e `ipOrigen`, cero PII socioeconómica (`RN-PLT-05`).
- **Adaptador real `VerificadorConflictoInteresDecisor`** sobre `ConflictoInteres` que **reemplaza** al *no-op*, sin modificar `IVerificadorConflictoInteresDecisor`.
- **RF-06 (aditivo):** `AsignarEvaluadoresPostulacion` rechaza evaluadores con conflicto declarado sobre la postulación (`RN-POS-04`) y, al completar el reemplazo, cierra los `REEMPLAZO_PENDIENTE`.
- **Contrato HTTP nuevo** (`/api/v1/...`): `POST` registro, `GET` consulta por postulación, `GET` alertas paginadas y `POST` delegación (ver `design.md`). `ipOrigen` se toma de `HttpContext.Connection.RemoteIpAddress`, nunca del body.
- **No hay cambios BREAKING** de contratos HTTP ni de los 22 puertos previos; los cambios son aditivos (parámetros opcionales al final, puertos nuevos).

## Capabilities

### New Capabilities

- `ms-pos/conflictos-interes`: declaración irreversible de conflicto de interés (evaluador y coordinador), reasignación/alerta de reemplazo, delegación del coordinador, consulta, autorización por rol, persistencia y trazabilidad de auditoría.

### Modified Capabilities

- `ms-pos/evaluaciones`: la `Evaluacion` puede pasar a `INVALIDADA_POR_CONFLICTO` también desde `ENVIADA_DEFINITIVA` (modifica *Inmutabilidad tras el envío definitivo*).
- `ms-pos/comites`: transición `COMPLETADA → REASIGNADA_POR_CONFLICTO`; exclusión de evaluadores con conflicto en RF-06; cierre de `REEMPLAZO_PENDIENTE`.
- `ms-pos/consolidacion`: bloqueo del decisor con conflicto real en RF-10 (adaptador real) y en la excepción de evaluador único; rechazo si el ranking está `CONFIRMADO`.

## Impact

- **Código (`Apps/services/ms-postulaciones/`, solo en la fase apply):** `Domain` (nuevo módulo `ConflictosInteres`, método `ReasignarPorConflicto` en `AsignacionEvaluacion`, `InvalidarPorConflicto` en `Evaluacion`, parámetro opcional `usuariosExcluidos` en `ServicioAsignacionEvaluadores`), `Application` (comandos/consultas CQRS-Lite, `IPublicadorAuditoria`), `Infrastructure` (EF Core `conflictos_interes`, migración nueva, adaptadores), `Api` (controlador, políticas, `ipOrigen`).
- **Base de datos:** una tabla nueva y una migración nueva; ninguna migración previa se edita.
- **Dependencias:** ninguna nueva (`packages.lock.json` intacto, sin MassTransit, MediatR ni Hangfire).
- **Otros microservicios:** ninguno modificado. La publicación a `MS-AUD` queda diferida (adaptador *no-op*, `DEC-08`).
- **Documentación fuera del cambio (solo seguimiento):** DDD V7 L1635 (transición `COMPLETADA`), ambos roadmaps y `docs/contratos/` requerirán actualización autorizada posteriormente.
