# Proposal

## Why

El portal web (`frontend/`) presenta tres brechas puntuales para completar el pulido de interfaz y la integración real con `ms-aud`: (1) el proxy BFF solo reenvía `content-type` y `etag`, perdiendo los encabezados de descarga y verificación criptográfica emitidos por `ms-aud`; (2) la vista `/becas/historial` consulta un endpoint inexistente en `ms-becas` (`api/v1/becas/historial`) en lugar de los contratos ya operativos en `ms-aud` para `RF-18` y `RF-28`, además de documentar `localhost` en lugar de `127.0.0.1:8084` en `frontend/.env.example`; y (3) varios textos visibles al usuario exponen detalles de infraestructura (`Firebase Storage` / `Firebase`) en lugar de lenguaje neutro de dominio.

## What Changes

- **Proxy BFF (`frontend/src/app/api/proxy/[service]/[...path]/route.ts`)**: mantener el reenvío de `content-type` y `etag` y agregar el reenvío de los 4 encabezados de respuesta de `ms-aud`: `content-disposition`, `x-codigo-verificacion`, `x-hash-sha256` y `x-neto-desembolsado`. Evaluar y agregar verificación unitaria si existe o se habilita runner de pruebas en `frontend/` (actualmente `frontend/package.json` no tiene runner de pruebas configurado; se documenta explícitamente en diseño y tareas).
- **Integración de `/becas/historial` con `ms-aud` (`RF-18` / `RF-28`)**:
  - Reemplazar la llamada inexistente a `api/v1/becas/historial` en el proxy `"becas"` dentro de `frontend/src/lib/api/ms-becas/historial.service.ts` por llamadas reales al proxy `"aud"` hacia los tres endpoints expuestos por `Apps/services/ms-aud/Ascenso.Auditoria.Api/Controllers/v1/HistorialController.cs`:
    - `GET /api/v1/historial/becarios` (`PaginaResultado<EstadoBecaDto>`)
    - `GET /api/v1/historial/becarios/{postulanteId}` (`FichaHistorialDto`)
    - `GET /api/v1/historial/mi-historial` (`PaginaResultado<HechoHistorialDto>`)
  - Adaptar tipos y mapeos en `frontend/src/lib/api/ms-becas/historial.service.ts` (y `types.ts` si corresponde) y en `frontend/src/components/becas/historial-view.tsx` (junto con `beca-section-configs.ts`) para renderizar los datos reales de `ms-aud`: becas de la persona con su último estado, hechos cronológicos en línea de tiempo y alertas de doble beneficio cuando existan, respetando los permisos de sesión (`BECARIO` para `mi-historial` y `COORDINADOR_PROGRAMA` / `ADMIN_FINANCIERO` / `DIRECCION` para búsqueda de becarios y ficha por `postulanteId`).
  - Verificar `frontend/src/lib/api/config.ts` y actualizar `frontend/.env.example` para que `MS_AUD_API_URL` apunte a `http://127.0.0.1:8084`, consistente con `compose.yaml`.
- **Copy neutro en la UI de carga de documentos y vistas asociadas**:
  - Reemplazar menciones visibles al usuario de `"Firebase Storage"` o `"Firebase"` en `frontend/src/components/` (`file-upload-dropzone.tsx`, `donantes-view.tsx`, `registrar-aporte-drawer.tsx`, `registrar-universidad-modal.tsx`, `universidades-view.tsx`) por copy neutro orientado al dominio, sin alterar nombres internos de variables de entorno, adaptadores ni propiedades de contrato.
- **Sin cambios en backend ni infraestructura**: no se modifica ningún microservicio en `Apps/services/` ni `compose.yaml`.

## Capabilities

### New Capabilities

_(Ninguna; los cambios extienden y corrigen capacidades existentes del portal web.)_

### Modified Capabilities

- `frontend/cliente-api-http`: agregar el reenvío de los encabezados de descarga y verificación de `ms-aud` (`content-disposition`, `x-codigo-verificacion`, `x-hash-sha256`, `x-neto-desembolsado`) en el proxy BFF y alinear `MS_AUD_API_URL` en `frontend/.env.example` con `http://127.0.0.1:8084`.
- `frontend/becas`: conectar la sección `/becas/historial` a los contratos reales de `ms-aud` (`GET /api/v1/historial/becarios`, `GET /api/v1/historial/becarios/{postulanteId}` y `GET /api/v1/historial/mi-historial`) reemplazando el contrato pendiente `api/v1/becas/historial`, mostrando becas de la persona, último estado, línea de tiempo de hechos y alertas de doble beneficio.
- `frontend/almacenamiento-firebase`: establecer que la interfaz visible al usuario en carga de documentos y vistas operativas utilice copy neutro de dominio sin exponer menciones de `"Firebase"` o `"Firebase Storage"`, preservando los contratos y módulos técnicos internos.

## Impact

- **Archivos de frontend afectados**:
  - `frontend/src/app/api/proxy/[service]/[...path]/route.ts`
  - `frontend/.env.example` (verificación de `frontend/src/lib/api/config.ts`)
  - `frontend/src/lib/api/ms-becas/historial.service.ts` y `frontend/src/lib/api/ms-becas/types.ts`
  - `frontend/src/components/becas/historial-view.tsx` y `frontend/src/components/becas/beca-section-configs.ts`
  - `frontend/src/components/ui/file-upload-dropzone.tsx`
  - `frontend/src/components/donantes/donantes-view.tsx`
  - `frontend/src/components/donantes/registrar-aporte-drawer.tsx`
  - `frontend/src/components/universidades/registrar-universidad-modal.tsx`
  - `frontend/src/components/universidades/universidades-view.tsx`
- **Backend e infraestructura**: sin modificaciones en `Apps/services/` ni en `compose.yaml`.
- **Verificación prevista en implementación**: `npm.cmd --prefix frontend run lint`, `npm.cmd --prefix frontend run build` y prueba/verificación del reenvío de headers del proxy BFF.
