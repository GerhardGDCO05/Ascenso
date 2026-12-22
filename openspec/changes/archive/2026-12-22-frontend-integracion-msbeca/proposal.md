# Proposal

## Why

Las vistas de `/becas` creadas en `frontend-vistas-msbeca` eran únicamente estructuras visuales estáticas: no consultaban los contratos reales de `MS-BECA`, no permitían ejecutar los flujos de otorgamiento, desembolsos, renovaciones, pausas ni seguimiento académico y mantenían los filtros y acciones deshabilitados. Es necesario conectar el portal con la capa de API y el proxy BFF existentes, dejando explícitamente preparadas las consultas cuyo contrato aún no publica el backend, sin inventar datos ni exponer referencias técnicas en la interfaz.

## What Changes

- **Capa de API de becas (`frontend/src/lib/api/ms-becas/`):** crear contratos TypeScript para operaciones reales y planificadas, utilidades de cabeceras de comando (`Idempotency-Key` y `X-Autorizacion-OTP-Id`), validación y resumen SHA-256 de comprobantes PDF, normalización de enumeraciones numéricas y textuales, etiquetas y variantes visuales en español, formateadores y sanitización de textos visibles.
- **Servicios de dominio de becas:** implementar clientes para becas, ofertas, otorgamiento, desembolsos, renovaciones, pausas, reportes académicos, panel, historial, reportes y configuración. Las consultas transversales sin contrato publicado se preparan contra rutas del proxy BFF y sus respuestas `404`, `405` o `501` se presentan como contrato pendiente; los fallos de red o `502`/`503` se presentan como servicio no disponible.
- **Proxy BFF y errores:** incorporar `x-autorizacion-otp-id` a la lista de cabeceras permitidas del proxy y aceptar `code` además de `codigo` en el parseo de problemas de la API.
- **Componentes compartidos de becas:** añadir `BecaSectionShell`, campos/avisos reutilizables y `usePermisosBeca` para unificar estructura, estados de carga/vacío/error, filtros, paginación, acciones por rol y avisos de contrato pendiente o permisos.
- **Secciones conectadas:** conectar las nueve vistas seccionales (`ofertas`, `otorgamiento`, `otorgadas`, `desembolsos`, `renovaciones`, `pausas`, `historial`, `reportes` y `configuracion`) y el panel `/becas`, incluyendo consultas por identificador, operaciones de escritura con idempotencia/OTP, flujos de evaluación, confirmación y consecuencia de permanencia académica, y estados explícitos cuando no hay backend disponible.
- **Lenguaje de dominio:** reemplazar referencias visibles a microservicios por terminología de becas (por ejemplo **Gestión de becas** y **Otorgamiento y seguimiento**) y sanitizar mensajes devueltos por el backend.
- **Especificación durable:** actualizar `openspec/specs/frontend/becas/spec.md` con el comportamiento integrado, los estados de degradación explícita, las validaciones de dominio, los permisos por rol y la normalización de respuestas.

### Fuera de alcance

- Modificar el backend de `MS-BECA` o publicar en él los listados transversales, el panel consolidado, la configuración, el historial unificado o el catálogo de reportes.
- Inventar respuestas, cifras o registros para las consultas cuyo contrato sigue pendiente.
- Alterar `compose.yaml`, el pipeline CI/CD o los roadmaps para marcar RF de `MS-BECA` como completados.

## Capabilities

### New Capabilities

<!-- Ninguna capability nueva. -->

### Modified Capabilities

- `frontend/becas`: amplía la especificación del portal de becas para cubrir la integración real con la capa de API y el proxy BFF, las consultas planificadas con estado pendiente explícito, las operaciones de escritura con idempotencia/OTP y validaciones de dominio, el seguimiento académico, los permisos por rol, la normalización de respuestas y el lenguaje de dominio.

## Impact

- **Capa de API:** nuevos archivos en `frontend/src/lib/api/ms-becas/` (`types.ts`, `catalogo.ts`, `http.ts`, `formatters.ts` y servicios de becas, ofertas, desembolsos, renovaciones, pausas, reportes académicos, panel, historial, reportes y configuración).
- **Proxy BFF y errores:** `frontend/src/app/api/proxy/[service]/[...path]/route.ts` y `frontend/src/lib/api/problem-details.ts`.
- **Componentes y vistas:** nuevos componentes compartidos bajo `frontend/src/components/becas/` y actualización de `panel-becas-view.tsx`, `beca-section-view.tsx`, `beca-section-configs.ts` y las nueve vistas seccionales.
- **Rutas:** las nueve páginas bajo `frontend/src/app/(dashboard)/becas/*/page.tsx` renderizan sus vistas conectadas; `/becas/page.tsx` mantiene el panel conectado.
- **Backend e infraestructura:** sin cambios en `Apps/`, `compose.yaml`, `deploy/keycloak/` ni `.github/workflows/`.
- **Roadmaps:** se revisaron `openspec/roadmaps/por_integrante.md` y `openspec/roadmaps/por_microservicio.md`; los RF de `MS-BECA` permanecen sin marcar como completados porque faltan contratos backend y verificación E2E con los servicios levantados.
