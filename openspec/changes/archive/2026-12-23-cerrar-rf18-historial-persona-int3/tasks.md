# Tasks — cerrar-rf18-historial-persona-int3

## 1. Preparación y levantamiento del stack E2E (`compose.yaml`)

- [x] 1.1 Levantar el stack integrado con `docker compose --profile api --profile ms-aud up -d --build --force-recreate` y verificar healthchecks sanos de `postgres`, `postgres-aud`, `rabbitmq`, `keycloak`, `dev-stubs`, `api` (`http://localhost:8081/health/ready` → `200`, tras aplicar las 14 migraciones EF Core de `ms-becas`) y `ms-aud` (`http://localhost:8084/health` → `200`).
- [x] 1.2 Verificar en RabbitMQ Management (`http://localhost:15673`) que las colas `ms-aud.historial-becario`, `ms-aud.registro-auditoria` y `ms-aud.reporte-institucional` están enlazadas con `consumers = 1` y parten con `0` mensajes en sus respectivas colas `*_error`.

## 2. Corrida E2E real `MS-BEC (Outbox) → RabbitMQ → MS-AUD (Inbox + API)`

- [x] 2.1 Ejecutar un ciclo completo real contra `MS-BEC` (`http://localhost:8081`): emisión 1 (`201`), aceptación RF-16 desacoplada de RF-19 (`200`, `ACTIVA`), carga y aprobación de compromiso RF-17 (`201` y `200`, `APROBADO`), emisión 2 (`201`) y rechazo RF-16 (`204`, `REVOCADA`).
- [x] 2.2 Confirmar en RabbitMQ que `ms-aud.historial-becario_error`, `ms-aud.registro-auditoria_error` y `ms-aud.reporte-institucional_error` mantienen `0` mensajes, y verificar en `postgres-aud` la proyección real: `10` filas en `audit.evento_historial_becario`, `4` filas en `audit.registro_auditoria` (`OTORGAMIENTO`, `ACTIVACION`, `OTORGAMIENTO`, `CIERRE_OFERTA`) y `1` fila en `audit.hecho_reporte_institucional` (`BECA_ACTIVADA`).
- [x] 2.3 Probar idempotencia real ante reentrega: republicado `HechoHistorialBecario` con `eventId = 01a2a3ee-97ea-76bd-bee7-1854aede5ce0` ya proyectado y confirmado `1` sola fila para ese `eventId`, total `10` sin cambios y `0` mensajes en `ms-aud.historial-becario_error`.
- [x] 2.4 Invocar y verificar respuestas `200 OK` consistentes en los tres endpoints de `MS-AUD` (`http://localhost:8084`): `GET /api/v1/historial/becarios/22222222-2222-4222-8222-222222222222` (`becas = 2`, `hechos = 10`, `alertasDobleBeneficio = 0`), `GET /api/v1/historial/becarios?programaId=...&periodoId=...` (`elementos = 2`) y `GET /api/v1/historial/mi-historial` (`elementos = 10`), con `2` constancias inmutables registradas en `audit.registro_acceso_consulta`.
- [x] 2.5 No se detectó ninguna incompatibilidad de contrato en `ms-becas` ni en `ms-aud` (0 cambios de código C# requeridos); contenedores del stack apagados limpiamente con `docker compose --profile api --profile ms-aud down`.

## 3. Documentación y cierre de tracking (`RF-18`)

- [x] 3.1 Actualizar `docs/contratos/ms-bec/eventos.md` y `docs/contratos/ms-bec/evidencia-rf.md` reflejando que `MS-AUD` consume `HechoHistorialBecario`, `DecisionAuditable` y `HechoReportable` y expone las consultas de `RF-18`/`RF-28`, con resumen de la evidencia E2E real.
- [x] 3.2 Marcar `[x]` la tarea `21.2` y actualizar la nota de `21.6` (parte `MS-AUD` verificada) en `openspec/changes/tech-bootstrap-int4-msbeca/tasks.md`.
- [x] 3.3 Marcar `[x]` **RF-18** en `openspec/roadmaps/por_integrante.md` y `openspec/roadmaps/por_microservicio.md` tras confirmar en verde las tareas 2.1–2.4.
