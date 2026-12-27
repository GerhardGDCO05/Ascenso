# Proposal

## Why

`RF-33` (reporte de impacto a donantes y consentimientos) está implementado en `MS-AUD`, pero el checklist de defensa lo marca como "Solo API": la Dirección no puede consultar ni exportar el reporte sellado (`HU-33A`, `HU-33B`) y el becario no puede gestionar sus consentimientos.

## What Changes

- **Cliente API:** `impacto-donantes.service.ts` (reporte, exportación PDF/Excel con cabeceras de verificación y constancia) y `consentimientos.service.ts` (listar, otorgar, revocar), vía proxy BFF `"aud"`.
- **Pantalla `/auditoria/impacto-donantes`:** selector de donante, filtros por programa y periodo, KPIs, ejecución por moneda, distribuciones anonimizadas, casos individuales consentidos, exportación sellada y verificación por código.
- **Pantalla `/mis-becas/consentimientos`:** el becario otorga y revoca consentimientos por beca y donante, eligiendo entre los donantes que financian su programa.
- **Navegación y seguridad:** pestaña en la sub-navegación de Auditoría con `reportes:leer_impacto_donante`, guardas por pestaña en el middleware, botón de exportación solo con `reportes:exportar_impacto_donante` y acceso desde Mis Becas.

## Capabilities

### New Capabilities

- `frontend/auditoria-impacto-donantes`: reporte de impacto, exportación sellada, verificación y consentimientos del becario.

### Modified Capabilities

- Ninguna.

## Impact

- **Código:** solo `frontend/`. Sin cambios de backend.
