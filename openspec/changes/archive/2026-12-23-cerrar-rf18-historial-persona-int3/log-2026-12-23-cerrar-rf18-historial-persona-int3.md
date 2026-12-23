# Bitácora de cierre — `cerrar-rf18-historial-persona-int3`

- **Fecha:** 2026-12-23
- **Rama:** `feat/rf18-cierre-historial-becas-persona`
- **Responsable:** Integrante 3 (`RF-18` — Historial de becas por persona, integración `MS-BEC → MS-AUD`)

## Resumen de verificación E2E

1. **Stack ejecutado (`compose.yaml`):** `docker compose --profile api --profile ms-aud up -d --build --force-recreate` (`postgres`, `postgres-aud`, `rabbitmq`, `keycloak`, `dev-stubs`, `api`, `ms-aud`), con migraciones EF Core aplicadas en `ascenso_becas`.
2. **Ciclo real en `MS-BEC` (`http://localhost:8081`):**
   - `RF-15` Emisión 1 (`201 Created`) → `RF-16` Aceptación desacoplada de `RF-19` (`200 OK`, `ACTIVA`) → `RF-17` Carga y aprobación de compromiso (`201 Created` y `200 OK`, `APROBADO`).
   - `RF-15` Emisión 2 (`201 Created`) → `RF-16` Rechazo formal (`204 No Content`, `REVOCADA`).
3. **Proyección y colas en `MS-AUD` / RabbitMQ:**
   - `audit.evento_historial_becario`: `10` filas proyectadas.
   - `audit.registro_auditoria`: `4` filas (`OTORGAMIENTO`, `ACTIVACION`, `OTORGAMIENTO`, `CIERRE_OFERTA`).
   - `audit.hecho_reporte_institucional`: `1` fila (`BECA_ACTIVADA`).
   - Colas `*_error` (`ms-aud.historial-becario_error`, `ms-aud.registro-auditoria_error`, `ms-aud.reporte-institucional_error`): `0` mensajes.
4. **Idempotencia por `eventId`:** reenvío de `HechoHistorialBecario` con `eventId = 01a2a3ee-97ea-76bd-bee7-1854aede5ce0` mantuvo exactamente `1` fila para ese `eventId` (`total = 10`, `0` en `*_error`).
5. **Consultas `MS-AUD` (`http://localhost:8084`):**
   - `GET /api/v1/historial/becarios/22222222-2222-4222-8222-222222222222`: `200 OK` (`becas = 2`, `hechos = 10`, `alertasDobleBeneficio = 0`).
   - `GET /api/v1/historial/becarios?programaId=...&periodoId=...`: `200 OK` (`elementos = 2`).
   - `GET /api/v1/historial/mi-historial`: `200 OK` (`elementos = 10`).
   - `audit.registro_acceso_consulta`: `2` constancias inmutables registradas.
6. **Cierre:** `0` cambios de código C#, `compose.yaml` o `frontend/`; contenedores detenidos con `docker compose --profile api --profile ms-aud down`; actualizados `docs/contratos/ms-bec/`, `tasks.md` (`21.2` `[x]` y nota `21.6`) y marcado `[x]` **RF-18** en ambos roadmaps.
