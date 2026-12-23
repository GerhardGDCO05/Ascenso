# Design

## Context

`RF-18` (Historial de becas por persona) se reparte por diseño DDD entre dos contextos acotados:
- **`MS-BEC` (productor):** persiste el historial local append-only (`HistorialEstadoBeca`) y publica vía Outbox transaccional:
  - `EventoIntegracion<HechoHistorialBecario>` al exchange `Ascenso.Becas:HechoHistorialBecario` (URN `Ascenso.Becas.Application.IntegracionEventos:EventoIntegracion[[Ascenso.Becas.Application.IntegracionEventos:HechoHistorialBecario]]`).
  - `EventoIntegracion<DecisionAuditable>` al exchange `Ascenso.Auditoria:DecisionAuditable` (namespace `Ascenso.Contratos.Auditoria`).
  - `EventoIntegracion<HechoReportable>` al exchange `Ascenso.Auditoria:HechoReportable` (namespace `Ascenso.Contratos.Auditoria`).
- **`MS-AUD` (consumidor y dueño de consultas, implementado en `RF-28` y `RF-35`):** consume dichos exchanges en las colas `ms-aud.historial-becario`, `ms-aud.registro-auditoria` y `ms-aud.reporte-institucional`, proyecta en `audit.evento_historial_becario` (append-only, idempotente por `eventId`) y expone:
  - `GET /api/v1/historial/becarios/{postulanteId}` (`historial:leer`)
  - `GET /api/v1/historial/becarios?programaId=&periodoId=` (`historial:leer`)
  - `GET /api/v1/historial/mi-historial` (`historial:leer_propio` + `postulante_id`)

`compose.yaml` ya incluye los perfiles `api` (`ms-becas` en puerto `8081`) y `ms-aud` (`ms-aud` en puerto `8084`), compartiendo `rabbitmq` (`5673`/`15673`) y `keycloak` (`8080`).

## Goals / Non-Goals

**Goals:**
- Ejecutar una verificación E2E real entre los contenedores `api` (`ms-becas`) y `ms-aud` sobre el mismo RabbitMQ y Keycloak.
- Comprobar 0 mensajes en las tres colas `_error` de `MS-AUD` tras un ciclo real de `RF-15`, `RF-16` y `RF-17`.
- Verificar idempotencia real ante reentrega de un `HechoHistorialBecario` con el mismo `eventId`.
- Validar los 3 endpoints de `HistorialController` en `MS-AUD` y el registro de `audit.registro_acceso_consulta`.
- Documentar la evidencia y cerrar `21.2`, `21.6` (parte `MS-AUD`) y `RF-18` en roadmaps.

**Non-Goals:**
- No modificar código C# en `Apps/services/ms-aud/` (el filtro opcional `programaId` en la ficha individual queda fuera de alcance).
- No modificar `frontend/` ni `compose.yaml`.
- No modificar código C# en `Apps/services/ms-becas/` salvo que la corrida E2E revele una incompatibilidad real de serialización o contrato.

## Decisions

### 1. Estrategia de corrida E2E con `compose.yaml`
- **Decisión:** Utilizar los perfiles ya definidos en `compose.yaml` (`docker compose --profile api --profile ms-aud up -d --build`) sin alterar `compose.yaml`.
- **Flujo de prueba:**
  1. Obtener tokens JWT reales en Keycloak (`localhost:8080/realms/ascenso`) para `coordinador.local` (o `direccion.local` con 2FA/permisos `historial:leer`) y `postulante.local`/`becario.local` (`historial:leer_propio` + `postulante_id`).
  2. Ejecutar en `MS-BEC` (`http://localhost:8081`): emisión de oferta (`POST /api/v1/becas/ofertas`), aceptación (`POST /api/v1/becas/ofertas/{id}/aceptar`) —más una segunda emisión con rechazo (`POST .../rechazar`) si se quiere cubrir cierre de oferta—, carga de compromiso (`POST /api/v1/becas/{id}/compromiso`) y aprobación (`POST /api/v1/becas/{id}/compromiso/revision`).
  3. Verificar vía RabbitMQ Management API (`http://localhost:15673/api/queues`) que `ms-aud.historial-becario_error`, `ms-aud.registro-auditoria_error` y `ms-aud.reporte-institucional_error` tienen `0` mensajes.
  4. Consultar `postgres-aud` (`audit.evento_historial_becario` y `audit.registro_acceso_consulta`) y verificar proyección real.
  5. Reenviar un mensaje `HechoHistorialBecario` ya proyectado con el mismo `eventId` vía RabbitMQ Management API (o reentrega controlada) y confirmar que el conteo de filas para ese `eventId` sigue siendo `1` y `_error` sigue en `0`.
  6. Invocar los 3 endpoints HTTP de `MS-AUD` (`http://localhost:8084/api/v1/historial/...`) y confirmar `200 OK`, orden descendente, `cadenaBecaId`, último estado y filas creadas en `audit.registro_acceso_consulta`.
  7. Apagar el stack (`docker compose --profile api --profile ms-aud down`) al terminar.

### 2. Manejo de permisos en el fixture local de Keycloak durante la prueba E2E
- **Observación:** En `Apps/services/ms-becas/deploy/local/keycloak-overlay.json`, los usuarios locales (`coordinador.local`, `becario.local`, etc.) podrían no tener todavía los client roles `historial:leer` o `historial:leer_propio` de `MS-AUD` (introducidos en PR `#109`).
- **Decisión:** Durante la corrida E2E, inspeccionar los tokens emitidos por Keycloak; si faltan permisos `historial:leer`/`historial:leer_propio` en los usuarios de prueba locales del overlay, reportarlo explícitamente antes de decidir si se asignan temporalmente en el contenedor de prueba o en el overlay.

## Risks / Trade-offs

- **Riesgo de desajuste en `appsettings`/overlay de Keycloak para 2FA o `historial:leer`:** `MS-BEC` exige 2FA (`acr`/`amr`) en endpoints administrativos y `MS-AUD` exige `historial:leer` / `historial:leer_propio`. En el `apply` se validará cómo emite los tokens el Keycloak local de `compose.yaml` antes de disparar los endpoints.
- **Riesgo de hallar una incompatibilidad de deserialización MassTransit:** Si apareciera algún mensaje en `*_error`, el plan autoriza corregir únicamente el productor en `Apps/services/ms-becas/`, reejecutar `dotnet test` (995+ pruebas) y repetir la corrida E2E antes de marcar `RF-18` como `[x]`.
