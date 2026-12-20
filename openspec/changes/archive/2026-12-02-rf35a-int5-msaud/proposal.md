# Proposal

## Why

`HU-35A` (`RF-35`, _Debe tener_) exige registrar automáticamente en una bitácora inmutable toda decisión sobre una postulación o beca (aprobación, rechazo, suspensión, revocación, renovación), capturando obligatoriamente usuario resolutor, fecha/hora, tipo de decisión y justificación, y rechazando las decisiones sin justificación. Cubre el requerimiento no funcional de **Trazabilidad** del PRD y `RN-AUD-01`. La consulta de la bitácora (`HU-35B`) se aborda en `rf35b-int5-msaud`.

## What Changes

- **Dominio:** agregado inmutable `RegistroAuditoria` (`EntidadInmutable`), enumeración `TipoAccionAuditoria`, `CalculadoraHashAuditoria` (SHA-256 encadenado por `secuencia`) y `DecisionAuditadaInvalidaException`.
- **Aplicación:** comando `RegistrarDecisionAuditadaCommand` con su handler idempotente, y los puertos `IRegistroAuditoriaRepository` e `IUnitOfWork`.
- **Infraestructura:** `AuditoriaDbContext` (PostgreSQL, esquema `audit`), migración con trigger que bloquea `UPDATE`/`DELETE`, serialización de la cadena y consumidor MassTransit/RabbitMQ del contrato `DecisionAuditable` con _Idempotent Inbox_.
- **Contrato:** `docs/contratos/ms-aud/eventos.md` documenta `DecisionAuditable` para que los demás microservicios lo publiquen.
- **Pruebas:** dominio, aplicación e integración con Testcontainers (PostgreSQL y RabbitMQ).

**Fuera de alcance:** consulta y verificación de la bitácora (`HU-35B`, cambio `rf35b-int5-msaud`), historial del becario (`RF-28`), reportería (`RF-33`, `RF-34`) y exportación (`RF-36`).

## Capabilities

### New Capabilities

- `ms-aud/trazabilidad-auditoria`: registro automático, inmutable y encadenado de las decisiones que afectan a postulantes y becarios.

### Modified Capabilities

- Ninguna.

## Impact

- **Código:** `Apps/services/ms-aud/`. No modifica otros microservicios.
- **Dependencias:** los eventos actuales de `MS-BEC` no incluyen usuario resolutor ni justificación; se coordina con el Integrante 4 (sección 21.2 de `tech-bootstrap-int4-msbeca`) la publicación del contrato `DecisionAuditable`.
- **Infraestructura local:** base `ascenso_auditoria` en PostgreSQL y cola propia en RabbitMQ.
