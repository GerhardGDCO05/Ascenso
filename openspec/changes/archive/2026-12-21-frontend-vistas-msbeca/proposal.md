# Proposal

## Why

El portal web en `frontend/` ya cuenta con el shell Next.js (App Router), la autenticación OIDC BFF (`AuthGuard`), el sistema de diseño institucional y la entrada **Panel de Becas** en el `Topbar`, pero solo existe la vista inicial de `/becas` y sus accesos operativos no conducen a ninguna ruta. Las nueve secciones operativas de `MS-BECA` (ofertas, otorgamiento, becas otorgadas, desembolsos, renovaciones, pausas, historial, reportes y administración) aún no tienen una estructura visual navegable, lo que impide preparar la futura integración con los contratos reales del microservicio sin inventar datos ni endpoints.

## What Changes

- **Panel de Becas (`/becas`):** actualizar `panel-becas-view.tsx` para exponer nueve accesos operativos con enlace a sus respectivas rutas, ampliar el resumen a seis indicadores en estado pendiente (`—`) y conservar el estado vacío de actividad y el aviso de panel visual inicial sin datos ficticios.
- **Vista compartida de secciones de becas:** crear `frontend/src/components/becas/beca-section-view.tsx` con la estructura visual reutilizable (enlace de regreso, encabezado con badge y estado, acción deshabilitada opcional, KPIs, filtros, cabecera de tabla y estado vacío) y `frontend/src/components/becas/beca-section-configs.ts` con la configuración declarativa de las nueve secciones.
- **Rutas de secciones operativas de MS-BECA:** crear las páginas bajo `frontend/src/app/(dashboard)/becas/` para `/becas/ofertas`, `/becas/otorgamiento`, `/becas/otorgadas`, `/becas/desembolsos`, `/becas/renovaciones`, `/becas/pausas`, `/becas/historial`, `/becas/reportes` y `/becas/configuracion`, cada una renderizando la vista compartida con su configuración.

### Fuera de alcance

- Consumo de APIs reales de `MS-BECA`, `MS-POS`, `MS-PRG`, `MS-PLT` o cualquier otro microservicio; todas las rutas son estructuras visuales sin llamadas HTTP ni datos ficticios.
- Implementación de filtros, paginación, acciones de creación/edición o flujos operativos de los RF de `MS-BECA`.
- Modificación de `Apps/services/`, `compose.yaml`, `deploy/keycloak/` o del pipeline CI/CD.
- Cambios en `middleware.ts`: las rutas `/becas/*` quedan bajo el layout `(dashboard)` y heredan la protección de `AuthGuard`.
- Marcar como completados los RF de `MS-BECA` en los roadmaps; las vistas son preparatorias y los contratos siguen pendientes.

## Capabilities

### New Capabilities

- `frontend/becas`: Estructura visual navegable del portal para `MS-BECA` en `/becas` y sus nueve secciones operativas, con panel de accesos, vistas seccionales reutilizables, catálogo declarativo de filtros/columnas/KPIs y estados explícitos de contrato pendiente sin datos ficticios.

### Modified Capabilities

<!-- Ninguna capability existente en openspec/specs/ modifica sus requisitos; las rutas se apoyan en el shell protegido y los primitivos de UI ya especificados en frontend/bootstrap-nextjs. -->

## Impact

- **`frontend/src/components/becas/panel-becas-view.tsx`**: actualización del panel principal de becas con los nueve accesos operativos y seis KPIs en estado pendiente.
- **`frontend/src/components/becas/beca-section-view.tsx` y `frontend/src/components/becas/beca-section-configs.ts`**: nuevos componentes de vista seccional reutilizable y configuración declarativa de las nueve secciones.
- **`frontend/src/app/(dashboard)/becas/*/page.tsx`**: nueve nuevas páginas contenedoras mínimas que montan la vista compartida.
- **Backend / Infraestructura / CI**: cero cambios en `Apps/`, `compose.yaml`, `deploy/keycloak/` ni `.github/workflows/`.
- **Roadmaps:** se leyeron `openspec/roadmaps/por_integrante.md` y `openspec/roadmaps/por_microservicio.md`; no se altera el estado de los RF porque la integración funcional de `MS-BECA` permanece pendiente.
