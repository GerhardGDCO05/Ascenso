# Design: Activación Manual del Periodo Vigente y Continuidad de Trámites (RF-38 / HU 38.2)

## Context

En `MS-PLT` ya existe el agregado `PeriodoAcademico` con estados `PROGRAMADO`, `VIGENTE` y `FINALIZADO`, control de concurrencia optimista (`Version`) y el índice único parcial `ux_periodos_academicos_unico_actual` (`WHERE es_actual = true`) en PostgreSQL 17. Esta segunda entrega de `RF-38` materializa la transición controlada `C7` del `DDD V7` y la invariante `RN-PLT-04` sin introducir jobs automáticos ni acoplamientos especulativos hacia `MS-BEC`.

## Goals / Non-Goals

**Goals:**
- Restringir la vista preventiva y la activación del periodo vigente mediante PBAC puro con el permiso sensible `calendario:activar_periodo` (asignado por defecto solo a `DIRECCION`) y verificación 2FA obligatoria (`401 SEGUNDO_FACTOR_REQUERIDO` si falta 2FA, `403 Forbidden` si falta permiso).
- Proveer un único endpoint de lectura preventiva (`GET /api/v1/periodos-academicos/estado-activacion`) que entregue el periodo vigente actual, el siguiente `PROGRAMADO` elegible, sus `version` y la alerta preventiva calculada en hora local institucional (`America/Caracas`, `UTC-4`) sin mutar estado.
- Ejecutar en una única transacción PostgreSQL (`C7`) el cierre del periodo saliente (`VIGENTE → FINALIZADO`, `esActual = false`) y la activación del entrante (`PROGRAMADO → VIGENTE`, `esActual = true`), soportando también el arranque inicial cuando aún no existe periodo `VIGENTE`.
- Garantizar irreversibilidad de `FINALIZADO` (`409 TRANSICION_INVALIDA`), secuencia estricta sin saltos (`409 TRANSICION_INVALIDA`), doble confirmación explícita (`400 CONFIRMACION_ACTIVACION_REQUERIDA`), protección ante condiciones de carrera (`409 CONCURRENCY_CONFLICT` / `409 PERIODO_ACTUAL_DUPLICADO`) y difusión post-commit (`PeriodoAcademicoActivado`) hacia `MS-AUD` y RabbitMQ.

**Non-Goals:**
- No se crea ningún cron job / Hangfire job que active periodos automáticamente al llegar `fechaInicio`.
- No se acopla `MS-PLT` a `MS-BEC` para contar renovaciones en curso (no existe ese contrato en `DDD V7` §6.2 ni en `MS-BEC`).
- No se modifica `deploy/keycloak/ascenso-realm.json` ni código de otros microservicios.

## Decisions

### 1. Permiso atómico `calendario:activar_periodo` e idempotencia de semilla
- **Decisión:** Agregar `PermisoCalendarioActivarPeriodo = "calendario:activar_periodo"` (`UUID 01950000-0000-7000-8000-000000000126`, módulo `"Calendario"`, `esSensible: true`) en `CatalogoRbacSistema`, asignado únicamente a `DIRECCION`.
- **Por qué separado de `calendario:gestionar`:** `calendario:gestionar` está asignado también a `COORDINADOR_PROGRAMA` y `ADMIN_FINANCIERO`; reutilizarlo permitiría que roles no directivos rotaran el periodo institucional de toda la Fundación.
- **Siembra idempotente sobre BDs existentes:** Se agrega `Rol.AsegurarPermisoSemilla(Permiso permiso, DateTimeOffset fechaAsignacionUtc)` (válido solo para roles `EsSistema == true`) y `InicializadorSemillaRbac.SembrarAsync` verifica también los roles de sistema ya persistidos para agregar cualquier permiso oficial nuevo que aún no tengan asociado.

### 2. Regla de secuencia estricta y caso inicial (`PoliticaActivacionCalendario`)
Dado el conjunto completo de periodos ordenados por `OrdenSecuencia` ascendente:
1. **Validación del periodo objetivo (`entrante`):**
   - Si no existe → `404 PERIODO_ACADEMICO_NO_ENCONTRADO`.
   - Si `entrante.Estado != EstadoPeriodo.Programado` (ya es `VIGENTE` o `FINALIZADO`) → `409 TRANSICION_INVALIDA` (`TransicionPeriodoInvalidaException`).
2. **Determinación del único candidato `PROGRAMADO` elegible:**
   - **Caso con periodo `VIGENTE` actual (`saliente != null`):** el único candidato elegible es el periodo `PROGRAMADO` con menor `OrdenSecuencia` tal que `OrdenSecuencia > saliente.OrdenSecuencia`. Además, no puede existir ningún periodo con `OrdenSecuencia > saliente.OrdenSecuencia` y `< entrante.OrdenSecuencia` sin cerrar. Si `entrante.Id != candidato.Id` (por ejemplo, tiene `OrdenSecuencia < saliente.OrdenSecuencia` o se salta un periodo `PROGRAMADO` intermedio), se rechaza con `409 TRANSICION_INVALIDA`.
   - **Caso inicial sin periodo `VIGENTE` (`saliente == null`):** si existen periodos `FINALIZADO`, el candidato es el `PROGRAMADO` con menor `OrdenSecuencia` mayor al máximo `OrdenSecuencia` finalizado; si no existe ningún periodo `FINALIZADO`, el candidato es el `PROGRAMADO` con menor `OrdenSecuencia` global. Si `entrante.Id != candidato.Id`, se rechaza con `409 TRANSICION_INVALIDA`.

### 3. Cálculo determinista de alerta preventiva en zona horaria institucional (`America/Caracas`, `UTC-4`)
- **Decisión:** Crear `RelojCalendarioInstitucional.ObtenerFechaLocal(DateTimeOffset instanteUtc)` que convierte el instante UTC de `TimeProvider` a `America/Caracas` (`Venezuela Standard Time` en Windows, con fallback fijo `UTC-4` dado que Venezuela no usa horario de verano).
- **Regla de alerta:** Si existe `siguientePeriodoProgramado` y `fechaLocal >= siguientePeriodoProgramado.FechaInicio`, entonces `RequiereAlertaPreventiva = true` y `DiasTranscurridosDesdeFechaInicio = fechaLocal.DayNumber - siguientePeriodoProgramado.FechaInicio.DayNumber`; en caso contrario, `RequiereAlertaPreventiva = false` y `DiasTranscurridosDesdeFechaInicio = 0`. Jamás modifica base de datos.

### 4. Ejecución transaccional atómica `C7` en dos flushes dentro de una misma transacción ACID
- **Problema técnico de EF Core + PostgreSQL:** EF Core ordena las sentencias `UPDATE` de un mismo `SaveChangesAsync()` por valor de clave primaria (`Id`), no por el orden cronológico de mutación en memoria. Si `entrante.Id < saliente.Id`, PostgreSQL ejecutaría `SET es_actual = true` sobre el entrante antes de `SET es_actual = false` sobre el saliente, disparando falsamente `23505 ux_periodos_academicos_unico_actual`.
- **Solución:** Dentro de `await _unitOfWork.EjecutarEnTransaccionAsync(...)` (una única transacción PostgreSQL con `COMMIT` al final y `ROLLBACK` total ante cualquier excepción):
  1. Si `saliente is not null`: validar `VersionSaliente` (`409 CONCURRENCY_CONFLICT` si falta cuando hay saliente o si no coincide con `saliente.Version`), ejecutar `saliente.MarcarComoFinalizado(ahoraUtc, actorId)` y hacer primer `await _unitOfWork.GuardarCambiosAsync(token)` (liberando `es_actual = true` dentro de la transacción activa).
  2. Validar `entrante.Version == command.VersionEntrante` (`409 CONCURRENCY_CONFLICT` si difiere), ejecutar `entrante.MarcarComoVigente(ahoraUtc, actorId)` y hacer segundo `await _unitOfWork.GuardarCambiosAsync(token)`.
  3. Confirmar la transacción. Si otra petición concurrente modificó cualquiera de las dos filas o insertó otro actual entre tanto, `DbUpdateConcurrencyException` → `409 CONCURRENCY_CONFLICT` (o `23505 ux_periodos_academicos_unico_actual` → `409 PERIODO_ACTUAL_DUPLICADO`) revierte ambos pasos dejando la BD 100% consistente.

### 5. Prioridad de reglas en `POST /api/v1/periodos-academicos/{id}/activar`
1. Autenticación (`401`), PBAC `calendario:activar_periodo` (`403`) y 2FA (`401 SEGUNDO_FACTOR_REQUERIDO`).
2. `ConfirmacionExplicita == true` → si es `false`, rechazar con `400 CONFIRMACION_ACTIVACION_REQUERIDA` (`ConfirmacionActivacionPeriodoRequeridaException`).
3. Existencia del periodo objetivo → si no existe, `404 PERIODO_ACADEMICO_NO_ENCONTRADO`.
4. Validación de estado y secuencia estricta (`PoliticaActivacionCalendario`) → si el objetivo está en `FINALIZADO`, ya es `VIGENTE` o no es el siguiente `PROGRAMADO` inmediato en `OrdenSecuencia`, rechazar con `409 TRANSICION_INVALIDA` (prioridad sobre conflicto de versión, igual que `PERIODO_INMUTABLE` en HU 38.1).
5. Validación de concurrencia optimista (`VersionEntrante` y `VersionSaliente` si existe periodo vigente saliente) → `409 CONCURRENCY_CONFLICT`.
6. Persistencia transaccional `C7` y publicación post-commit tolerante a fallos de `PERIODO_ACADEMICO_ACTIVADO` (`MS-AUD`) y `PeriodoAcademicoActivadoPayload` (RabbitMQ).

## Risks / Trade-offs

- **[Riesgo] `VersionSaliente` omitida cuando ya existe un periodo `VIGENTE`:** Si un cliente intenta activar el siguiente periodo creyendo que no había ninguno vigente (enviando `versionSaliente = null` cuando sí hay uno `VIGENTE` en BD), tratarlo como `409 CONCURRENCY_CONFLICT` evita cerrar silenciosamente un periodo que el operador no vio en su vista previa.
- **[Riesgo] Permiso `calendario:activar_periodo` aún no declarado en `deploy/keycloak/ascenso-realm.json`:** Se documenta explícitamente en `docs/est_ndar_de_permisos_y_realm.md` §4 para sincronizarlo en el realm común durante la prueba integrada Docker+Keycloak.
