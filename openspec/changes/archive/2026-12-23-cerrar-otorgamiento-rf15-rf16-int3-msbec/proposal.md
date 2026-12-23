# Proposal

## Why

El flujo local de otorgamiento (`RF-15` y `RF-16`) en `MS-BEC` ya está implementado y los servicios colaboradores (`MS-PRG`, `MS-POS` y `MS-PLT`) ya exponen en `develop` sus contratos internos reales (`/condiciones`, `/reservas/{confirmar|activar|liberar}`, `/adjudicable`, `/otorgar` y `/periodos-academicos/actual`). Sin embargo, `RF-15` y `RF-16` permanecen bloqueados para su cierre por cuatro brechas concretas: (1) el cliente de servicio `ms-bec-internal` en Keycloak carece de los permisos PBAC `programas:leer` y `programas:asignar_cupos` exigidos por `MS-PRG`, (2) `AceptarOfertaBecaHandler` exige obligatoriamente `IPlanDesembolsoPrograma` (`RF-19`), lo que hace fallar toda aceptación con `422 CONFIGURACION_PROGRAMA_NO_DISPONIBLE`, (3) `MS-BEC` aún no publica `DecisionAuditable` ni `HechoReportable` hacia `MS-AUD`, y (4) falta verificar el manejo de reserva vencida (`409 TRANSICION_ESTADO_RESERVA_INVALIDA`) contra `MS-PRG` y actualizar contratos/tracking.

## What Changes

- **Identidad M2M en Keycloak (`deploy/keycloak/ascenso-realm.json` y fixture derivado de `ms-becas`):**
  - Registrar el usuario de cuenta de servicio `service-account-ms-bec-internal` con los client roles `programas:leer` y `programas:asignar_cupos` bajo el cliente `ascenso-permissions`, preservando intactos los `defaultClientScopes` existentes (`becas.internal.read`, `postulaciones.internal.read`, `postulaciones.internal.write`, `ascenso-permissions`).
  - Regenerar `Apps/services/ms-becas/deploy/keycloak/ascenso-realm.json` mediante `python scripts/generar-realm-local.py` y verificar sincronización con `--check`.
- **Desacoplamiento de `RF-16` respecto a `RF-19` en `MS-BEC`:**
  - Hacer opcional `PlanDesembolsoPrograma?` en `IntencionAceptacionOferta`, `AceptarOfertaBecaHandler` y `FinalizadorAceptacionOferta`.
  - Cuando `IPlanDesembolsoPrograma` retorne `null` (contrato de plan de desembolsos de `RF-19` aún deshabilitado), permitir activar la reserva en `MS-PRG`, transicionar `OfertaBeca → ACEPTADA` y `Beca → ACTIVA`, emitir los eventos de integración y cancelar el job de expiración, delegando la generación del calendario al flujo/reconciliación de `RF-19`. Cuando el plan sí esté presente, mantener la creación atómica del `CalendarioDesembolso` en la misma transacción.
- **Publicación de eventos hacia `MS-AUD` vía Outbox (namespace local `Ascenso.Contratos.Auditoria`):**
  - Declarar el sobre `EventoIntegracion<T>` y los payloads `DecisionAuditable` y `HechoReportable` en el namespace `Ascenso.Contratos.Auditoria` dentro de `MS-BEC` (sin compartir ensamblados) y configurar en MassTransit los exchanges `Ascenso.Auditoria:DecisionAuditable` y `Ascenso.Auditoria:HechoReportable`.
  - Publicar `DecisionAuditable` desde las transiciones de otorgamiento y respuesta de oferta: `OTORGAMIENTO` en emisión, `ACTIVACION` en aceptación, y `CIERRE_OFERTA` (nunca `REVOCACION`, conforme a `DEC-03`) en rechazo, anulación y expiración.
  - Publicar `HechoReportable` con `tipoHecho = BECA_ACTIVADA` al aceptar y activar la beca.
  - Conservar sin cambios ni regresiones `HechoHistorialBecario` (`Ascenso.Becas:HechoHistorialBecario`) y el resto de eventos existentes de `MS-BEC`.
- **Tolerancia ante reserva vencida en `MS-PRG`:**
  - En `ProgramasClient` y `FinalizadorEmisionOferta`, distinguir y traducir explícitamente `409 TRANSICION_ESTADO_RESERVA_INVALIDA` (reserva expirada por TTL de 5 minutos antes de `/confirmar`) como rechazo de negocio no reintentable (`ReservaPresupuestoRechazadaException` / `409 Conflict`), evitando confundirlo con una caída transitoria `503 DEPENDENCIA_NO_DISPONIBLE` y limpiando/cerrando la intención fallida según corresponda.
- **Verificación, documentación y cierre de tracking:**
  - Ejecutar la suite completa de `ms-becas` (`Domain`, `Application`, `Architecture`, `Integration`) en `Release` con `--warnaserror` y `dotnet format --verify-no-changes`.
  - Actualizar `docs/contratos/ms-bec/` (`identidad-integraciones.md`, `eventos.md`, `asyncapi.json`, `evidencia-rf.md`), marcar `[x]` las tareas `15.1`, `15.3`, `15.4` y `15.6` en `openspec/changes/tech-bootstrap-int4-msbeca/tasks.md`, y marcar `[x]` `RF-15` y `RF-16` en `openspec/roadmaps/por_integrante.md` y `openspec/roadmaps/por_microservicio.md`.

## Capabilities

### New Capabilities

- `ms-beca/otorgamiento-integraciones`: Cierre de integraciones de otorgamiento y respuesta de oferta (`RF-15` y `RF-16`): permisos M2M en Keycloak para `MS-PRG`, desacoplamiento de la aceptación respecto al plan de desembolsos de `RF-19`, publicación de `DecisionAuditable` y `HechoReportable` hacia `MS-AUD` vía Outbox, y manejo de reserva expirada (`409 TRANSICION_ESTADO_RESERVA_INVALIDA`) al confirmar con `MS-PRG`.

### Modified Capabilities

- (Ninguna especificación existente bajo `openspec/specs/` requiere modificación directa; la especificación de `ms-beca` en `openspec/specs/ms-beca/spec_beca.md` se complementa con esta nueva capacidad duradera.)

## Impact

- **Código afectado en `MS-BEC`:** `Ascenso.Becas.Application` (puertos, `AceptarOfertaBecaHandler`, `FinalizadorAceptacionOferta`, `FinalizadorEmisionOferta`, `IContextoOperacionActual`, contratos en `Ascenso.Contratos.Auditoria` y mapeador de eventos), `Ascenso.Becas.Infrastructure` (`ProgramasClient`, `OutboxBeca`, `RegistroMensajeria`, `IntencionAceptacionOfertaStore`), `Ascenso.Becas.Api` (`ContextoOperacionHttp`) y proyectos de pruebas (`Domain.Tests`, `Application.Tests`, `ArchitectureTests`, `IntegrationTests`).
- **Configuración compartida afectada:** `deploy/keycloak/ascenso-realm.json` y `Apps/services/ms-becas/deploy/keycloak/ascenso-realm.json` (regenerado vía `scripts/generar-realm-local.py`).
- **Documentación y tracking afectados:** `docs/contratos/ms-bec/` (`identidad-integraciones.md`, `eventos.md`, `asyncapi.json`, `evidencia-rf.md`), `openspec/changes/tech-bootstrap-int4-msbeca/tasks.md` y los roadmaps `openspec/roadmaps/por_integrante.md` y `openspec/roadmaps/por_microservicio.md`.
- **Límites explícitos (fuera de alcance):**
  - **Cero migraciones EF Core** (la intención de aceptación se serializa como JSONB en `becas.intencion_aceptacion_oferta`).
  - **Cero modificaciones** de código C# en `MS-PRG`, `MS-POS`, `MS-PLT`, `MS-AUD` o `frontend/`.
  - `RF-18` (validación E2E `MS-BEC → MS-AUD` del historial de becas por persona) se aborda en la Fase 2 separada.
