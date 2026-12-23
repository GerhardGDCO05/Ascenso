# Proposal

## Why

`HU-34A` (`RF-34`, *Debe tener*) pide un panel ejecutivo para la Dirección con el total de postulantes, becarios activos y presupuesto asignado frente a desembolsado, consolidado de todos los programas activos e históricos y filtrable por periodo académico, universidad aliada y carrera. Esos datos viven en `MS-POS`, `MS-BEC` y `MS-PRG`; `MS-AUD` es el lado de lectura (CQRS) y no debe consultar sus bases transaccionales.

## What Changes

- **Contrato nuevo consumido:** `HechoReportable` (`Ascenso.Auditoria:HechoReportable`), con seis tipos de hecho, dimensiones y montos sin datos personales.
- **Dominio:** `HechoReporteInstitucional` (append-only), `TipoHechoReporte` con códigos en MAYÚSCULAS y `HechoReporteInvalidoException`.
- **Aplicación:** `RegistrarHechoReporteCommand` idempotente por `eventId` y `ObtenerPanelInstitucionalQuery` con fecha de corte.
- **Infraestructura:** tabla `audit.hecho_reporte_institucional` con triggers de inmutabilidad e índices por tipo, periodo, programa, universidad y carrera; consumidor `HechoReportableConsumidor`.
- **API:** `GET /api/v1/reportes/institucional`, con el permiso PBAC `reportes:leer_institucional` asignado por defecto solo a `DIRECCION`.

## Capabilities

### New Capabilities

- `ms-aud/reporte-institucional`: panel consolidado institucional de la Dirección.

### Modified Capabilities

- Ninguna.

## Impact

- **Código:** solo `Apps/services/ms-aud/`.
- **Integración:** `MS-POS`, `MS-BEC` y `MS-PRG` deben publicar `HechoReportable` (documentado en `docs/contratos/ms-aud/eventos.md`); se coordina con cada responsable.
- **Seguridad:** permiso nuevo `reportes:leer_institucional`, declarado en el estándar de permisos.
