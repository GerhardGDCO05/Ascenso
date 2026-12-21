# Design

## Context

`MS-BEC` publica `EventoIntegracion<HechoHistorialBecario>` por Outbox (*at-least-once*) y pide a `MS-AUD` deduplicar por `eventId` y agrupar por `cadenaBecaId`. El evento no lleva datos personales: el motivo es una etiqueta controlada.

## Goals / Non-Goals

**Goals:** proyectar el historial sin acoplar ensamblados, garantizar idempotencia e inmutabilidad y exponer la vista propia del becario.

**Non-Goals:** la vista de la Fundación y la alerta de doble beneficio (`HU-28B`); nombres o documentos del estudiante (pertenecen a `MS-POS`).

## Decisions

1. **Contrato local con URN del productor.** `HechoHistorialBecarioMensaje` declara `[MessageUrn]` con el tipo que genera `MS-BEC`. Una prueba compara la URN con la de una réplica de los tipos del productor y publica con esa réplica.
2. **Topología.** La cola `ms-aud.historial-becario` desactiva la topología automática y se enlaza al intercambio `Ascenso.Becas:HechoHistorialBecario`. Un `HechoHistorialInvalidoException` no se reintenta.
3. **Read model.** `EventoHistorialBecario` hereda de `EntidadInmutable`; `fecha_recepcion` se guarda aparte de `fecha_hecho`. Índices: único por `evento_origen_id`, y compuestos por `(postulante, fecha)` y `(programa, periodo)`.
4. **Inmutabilidad.** Función `audit.bloquear_modificacion_historial()` con triggers por fila y por sentencia.
5. **Seguridad (PBAC).** Permiso `historial:leer_propio` en el claim `permissions` y claim `postulante_id`; no se valida el nombre del rol, según `docs/est_ndar_de_permisos_y_realm.md`. El controlador no acepta el postulante por parámetro.
6. **Paginación.** `ValidacionPaginacion` centraliza las reglas: página ≥ 1 y tamaño entre 1 y 100.

## Risks / Trade-offs

- **[Riesgo] MS-BEC cambia el namespace o el nombre de su contrato** → la prueba de URN lo detecta; el cambio debe acordarse en `docs/contratos/ms-bec`.
- **[Trade-off] Eventos fuera de orden** → la consulta ordena por `fecha_hecho`, no por llegada.
