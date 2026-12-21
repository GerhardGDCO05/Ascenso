# Tasks

## 1. Panel de Becas como punto de entrada

- [x] 1.1 Actualizar `frontend/src/components/becas/panel-becas-view.tsx` para exponer nueve accesos operativos con `href` a `/becas/ofertas`, `/becas/otorgamiento`, `/becas/otorgadas`, `/becas/desembolsos`, `/becas/renovaciones`, `/becas/pausas`, `/becas/historial`, `/becas/reportes` y `/becas/configuracion`, verificados con `grep` sobre el arreglo `ACCESOS_PENDIENTES`.
- [x] 1.2 Ampliar el resumen del panel a seis KPIs con valor `—`, pies descriptivos de contrato pendiente, estado vacío de actividad reciente y aviso de panel visual inicial sin datos ficticios; verificado por revisión del render de `PanelBecasView`.

## 2. Vista seccional reutilizable y configuración declarativa

- [x] 2.1 Crear `frontend/src/components/becas/beca-section-view.tsx` con enlace de regreso a `/becas`, encabezado con badge/título/descripción/estado, acción primaria opcional deshabilitada, cuatro KPIs en `—`, filtros con botón **Aplicar filtros** deshabilitado, cabecera de tabla y estado vacío; verificado con `npm run typecheck` y `npm run lint`.
- [x] 2.2 Crear `frontend/src/components/becas/beca-section-configs.ts` con las nueve configuraciones (`ofertas`, `otorgamiento`, `otorgadas`, `desembolsos`, `renovaciones`, `pausas`, `historial`, `reportes`, `configuracion`), incluyendo estado, variante, filtros, columnas, KPIs y acción opcional; verificado por inspección de tipos y compilación TypeScript.

## 3. Rutas de secciones operativas de MS-BECA

- [x] 3.1 Crear las nueve páginas contenedoras mínimas bajo `frontend/src/app/(dashboard)/becas/` (`ofertas`, `otorgamiento`, `otorgadas`, `desembolsos`, `renovaciones`, `pausas`, `historial`, `reportes`, `configuracion`) que montan `BecaSectionView` con su configuración correspondiente; verificado con `find frontend/src/app/'(dashboard)'/becas -name page.tsx`.
- [x] 3.2 Confirmar que las rutas heredan el layout `(dashboard)` con `AuthGuard` y `Topbar` sin modificar `middleware.ts`, y que el enlace **Panel de Becas** del `Topbar` resalta `/becas` y sus subrutas por prefijo; verificado por revisión de `layout.tsx`, `topbar.tsx` y `middleware.ts`.

## 4. Verificación de compuerta

- [x] 4.1 Ejecutar dentro de `frontend/` `npm run typecheck`, `npm run lint` y `npm run build` confirmando código de salida `0` sin errores ni advertencias bloqueantes.
- [x] 4.2 Verificar que las vistas no realizan llamadas HTTP ni muestran datos ficticios: KPIs en `—`, tabla sin filas y botones de filtro/acción deshabilitados; confirmado por revisión de los componentes y ausencia de imports de clientes API en `frontend/src/components/becas/`.
- [x] 4.3 Ejecutar `openspec validate --all` y confirmar `0` errores tras completar los artefactos y sincronizar la especificación duradera.

## Workflow follow-up

- Archivar el cambio con `openspec archive frontend-vistas-msbeca --yes` una vez validados los artefactos y la bitácora de cierre.
- Verificar el contenido de `openspec/changes/archive/2026-12-21-frontend-vistas-msbeca/` y `openspec/specs/frontend/becas/spec.md`.
