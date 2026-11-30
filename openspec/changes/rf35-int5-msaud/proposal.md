# Proposal

## Why

`RF-35` (_Debe tener_) exige registrar toda decisión que afecte a un postulante o becario (aprobación, rechazo, suspensión, revocación, renovación) indicando quién la tomó, cuándo y por qué, sin posibilidad de editarla ni eliminarla. Cubre `HU-35A` y `HU-35B`, el requerimiento no funcional de **Trazabilidad** del PRD y el objetivo 4 del proyecto. `MS-AUD` ya tiene su fundación (`tech-setup-int5-msaud`); este cambio implementa `RegistroAuditoria` (`RN-AUD-01`), base de `RF-28`, `RF-33`, `RF-34` y `RF-36`.

## What Changes

- **Dominio:** agregado inmutable `RegistroAuditoria` (`EntidadInmutable`), enumeración `TipoAccionAuditoria` y cálculo/verificación de la cadena SHA-256 (`hashAnterior` → `hashRegistro`) por `secuencia`. Usuario resolutor, fecha/hora, tipo de decisión y justificación son obligatorios (`HU-35A`).
- **Aplicación:** comando `RegistrarDecisionAuditadaCommand`, consultas `ObtenerRegistrosAuditoriaQuery` (paginada; filtros por rango de fechas, postulante/becario, programa y usuario resolutor, según `HU-35B`) y `VerificarIntegridadCadenaQuery`, y los puertos `IRegistroAuditoriaRepository` e `IUnitOfWork`.
- **Infraestructura:** `AuditoriaDbContext` (PostgreSQL, esquema `audit`), migración con trigger que bloquea `UPDATE`/`DELETE`, serialización de la cadena y consumidores MassTransit/RabbitMQ de los eventos de decisión con _Idempotent Inbox_ por `eventId`.
- **API:** solo endpoints de lectura (consulta de registros y verificación de integridad); no existe ninguna ruta de edición ni borrado. Protegidos con JWT de Keycloak para los roles `DIRECCION` y `AUDITOR_INTERNO`.
- **Pruebas:** dominio (hash y encadenamiento), aplicación (handlers y validaciones), integración con Testcontainers (PostgreSQL y RabbitMQ), idempotencia y autorización.

**Fuera de alcance:** historial del becario (`RF-28`), reportería (`RF-33`, `RF-34`) y exportación (`RF-36`). Los productores de eventos de `MS-POS`, `MS-PRG` y `MS-PLT` se incorporan cuando sus equipos publiquen el contrato hacia `MS-AUD`.

## Capabilities

### New Capabilities

- `ms-aud/trazabilidad-auditoria`: registro inmutable, encadenado y verificable de las decisiones que afectan a postulantes y becarios, con consulta para Dirección y Auditoría Interna.

### Modified Capabilities

- Ninguna.

## Impact

- **Código:** `Apps/services/ms-aud/` (las 4 capas y las pruebas). No modifica otros microservicios.
- **Dependencias:** se define el contrato de evento de decisión auditable hacia `MS-AUD`. Los eventos actuales de `MS-BEC` (`docs/contratos/ms-bec/eventos.md`) no incluyen usuario resolutor ni justificación; se coordina con el Integrante 4 (sección 21.2 de `tech-bootstrap-int4-msbeca`) su publicación con esos campos.
- **Infraestructura local:** nueva base `ascenso_auditoria` en PostgreSQL y colas propias en RabbitMQ.
