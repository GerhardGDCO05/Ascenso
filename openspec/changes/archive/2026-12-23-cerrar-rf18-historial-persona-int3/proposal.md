# Proposal

## Why

En `develop`, `MS-BEC` ya publica `HechoHistorialBecario` (`Ascenso.Becas:HechoHistorialBecario`), `DecisionAuditable` (`Ascenso.Auditoria:DecisionAuditable`) y `HechoReportable` (`Ascenso.Auditoria:HechoReportable`) mediante Outbox transaccional en todas las transiciones de `RF-15`, `RF-16` y `RF-17`, y `MS-AUD` ya consume dichos contratos y expone los endpoints de historial longitudinal (`GET /api/v1/historial/becarios/{postulanteId}`, `GET /api/v1/historial/becarios?programaId=&periodoId=` y `GET /api/v1/historial/mi-historial`). Sin embargo, **RF-18 (Historial de becas por persona)** sigue abierto porque falta ejecutar y documentar la verificación E2E real entre ambos microservicios (`MS-BEC (Outbox) → RabbitMQ → MS-AUD (Inbox + API)`) y sincronizar contratos, `tasks.md` y roadmaps.

## What Changes

- **Verificación E2E real entre contenedores (`compose.yaml` con perfiles `api` y `ms-aud`):**
  - Levantar `postgres`, `postgres-aud`, `rabbitmq`, `keycloak`, `dev-stubs`, `api` (`ms-becas`) y `ms-aud`.
  - Ejecutar un ciclo real completo en `MS-BEC` que genere eventos de otorgamiento (`RF-15`: emisión), respuesta (`RF-16`: aceptación y/o rechazo) y compromiso (`RF-17`: carga y aprobación).
  - Verificar en RabbitMQ que las colas de error (`ms-aud.historial-becario_error`, `ms-aud.registro-auditoria_error` y `ms-aud.reporte-institucional_error`) permanecen en **0 mensajes**.
  - Verificar en PostgreSQL de `MS-AUD` la proyección real en `audit.evento_historial_becario` y comprobar idempotencia ante reentrega del mismo `eventId` (sin filas duplicadas).
  - Consultar los tres endpoints reales de `MS-AUD` (`GET /api/v1/historial/becarios/{postulanteId}`, `GET /api/v1/historial/becarios?programaId=&periodoId=` y `GET /api/v1/historial/mi-historial`) con tokens válidos de Keycloak y verificar el registro de constancia inmutable en `audit.registro_acceso_consulta`.
- **Corrección condicional solo si la corrida E2E revela incompatibilidad:**
  - Ajustar código en `Apps/services/ms-becas/` únicamente si la prueba E2E real detecta alguna discrepancia de contrato/serialización; si todo proyecta sin errores, no se modifica código C#.
- **Documentación y cierre de tracking:**
  - Actualizar `docs/contratos/ms-bec/eventos.md` y `docs/contratos/ms-bec/evidencia-rf.md` dejando constancia de la verificación E2E real con `MS-AUD`.
  - Marcar `[x]` la tarea `21.2` y actualizar la nota de `21.6` (parte `MS-AUD`) en `openspec/changes/tech-bootstrap-int4-msbeca/tasks.md`.
  - Marcar `[x]` **RF-18** en `openspec/roadmaps/por_integrante.md` y `openspec/roadmaps/por_microservicio.md` solo tras confirmar la verificación E2E.

## Capabilities

### New Capabilities

- `ms-beca/historial-integracion-auditoria`: Contrato de integración verificado extremo a extremo entre `MS-BEC` y `MS-AUD` para **RF-18** (proyección de `HechoHistorialBecario`, `DecisionAuditable` y `HechoReportable` sin mensajes en colas de error, idempotencia por `eventId`, consultas de historial por persona/programa/periodo y constancia inmutable de acceso).

### Modified Capabilities

- (Ninguna; se preserva intacta `openspec/specs/ms-aud/historial-becario/spec.md`.)

## Impact

- **Servicios verificados:** `Apps/services/ms-becas` (`api`) y `Apps/services/ms-aud` (`ms-aud`) mediante `compose.yaml` (RabbitMQ + PostgreSQL + Keycloak).
- **Documentación y tracking afectados:** `docs/contratos/ms-bec/eventos.md`, `docs/contratos/ms-bec/evidencia-rf.md`, `openspec/changes/tech-bootstrap-int4-msbeca/tasks.md`, `openspec/roadmaps/por_integrante.md` y `openspec/roadmaps/por_microservicio.md`.
- **Límites explícitos (fuera de alcance):**
  - **Cero modificaciones** de código C# en `Apps/services/ms-aud/` (se omite el filtro opcional `programaId` en la ficha individual).
  - **Cero modificaciones** en `frontend/` ni en `compose.yaml`.
  - Solo se modifica código C# en `Apps/services/ms-becas/` si la corrida E2E real revela un fallo de deserialización o contrato.
