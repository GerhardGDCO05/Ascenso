# Proposal

## Why

`RF-36` (exportación para auditorías externas) está implementado en `MS-AUD`, pero el checklist de defensa lo marca como "Solo API": no hay pantalla para gestionar plantillas (`HU-36A`) ni para generar y verificar el paquete (`HU-36B`).

## What Changes

- **Cliente API:** `auditoria-externa.service.ts` con listar, crear, actualizar y retirar plantillas, generar el ZIP (leyendo código, huella y neto por moneda de las cabeceras) y consultar la constancia de un paquete.
- **Pantalla `/auditoria/externa`:** tabla de plantillas con alcance y contenido legibles, formulario con selección múltiple de periodos, programas, donantes y universidades, generación del paquete, retiro con confirmación y verificación por código.
- **Navegación y seguridad:** pestaña con `auditoria:exportar_externa` y guarda del middleware.
- **Refactor menor:** `descargarBlob`, `formatearMonto` y el patrón del código de verificación pasan a `auditoria-utils.ts`.

## Capabilities

### New Capabilities

- `frontend/auditoria-externa`: plantillas y paquetes de auditoría externa.

### Modified Capabilities

- Ninguna.

## Impact

- **Código:** solo `frontend/`. Sin cambios de backend.
