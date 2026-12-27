# Proposal

## Why

`RF-35` (trazabilidad inmutable de decisiones) está implementado en `MS-AUD`, pero el checklist de defensa lo marca como "Solo API": la Dirección no tiene una pantalla para buscar en la bitácora ni verificar su integridad (`HU-35B`). Las demás áreas ya tienen pantallas con el sistema de diseño del portal.

## What Changes

- **Cliente API:** `auditoria.service.ts` con `GET /api/v1/auditoria/registros` y `GET /api/v1/auditoria/integridad` vía proxy BFF `"aud"`, con contratos tipados 1:1.
- **Pantalla `/auditoria`:** bitácora paginada con filtros por rango de fechas y programa, KPIs, detalle en panel lateral con la huella SHA-256 y accesos para ver decisiones del mismo responsable, persona o beca sin escribir identificadores; botón «Verificar integridad» con resultado visible; exportación CSV de la página.
- **Navegación y seguridad:** entrada «Auditoría» en el menú con sub-navegación propia del módulo `MS-AUD`, visible solo con `auditoria:leer`; guarda de fallo cerrado en el middleware.

## Capabilities

### New Capabilities

- `frontend/auditoria-bitacora`: consulta de la bitácora de decisiones y verificación de integridad.

### Modified Capabilities

- Ninguna.

## Impact

- **Código:** solo `frontend/`. Sin cambios de backend: usa los endpoints existentes de `MS-AUD`.
- **Fuera de alcance:** reportes de impacto, panel institucional y auditoría externa (pantallas siguientes del integrante 5).
