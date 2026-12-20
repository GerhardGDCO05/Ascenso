# Bitácora de Cierre — `pantallas-rf07-rf06-int2-frontend`

- **Fecha de cierre:** 2026-12-20
- **Rama:** `feature/fe-rf07-rf06-rubricas-comites`
- **Alcance cerrado:** Pantallas funcionales de **RF-07 (Rúbricas de Evaluación en `/rubricas`)** y **RF-06 (Comités Evaluadores, Carga, Asignaciones y Excepción de Evaluador Único en `/comites`)** conectadas 1:1 a `ms-postulaciones` vía proxy BFF `"postulaciones"`, más infraestructura aditiva compartida (`RoleGate`, `EvaluacionSubnav`, rutas protegidas en `middleware.ts`, etiquetas de roles en `token.ts` y enlace único `Evaluación y Comité` en `topbar.tsx`).
- **Auditoría y ajustes aplicados:** Se aplicaron todos los ajustes menores detectados en revisión de solo lectura (preservación de `mensajeExito` tras asignar evaluadores, restauración de `cantidadEvaluadores` ante `404 EXCEPCION_NO_ENCONTRADA`, manejo visible de errores en `GET .../carga`, precarga de catálogos auxiliares condicionada a `COORDINADOR_PROGRAMA`, desacople del reinicio de modales frente a carga asíncrona de catálogos y limpieza de copy técnico al lenguaje ubicuo en español).
- **Specs sincronizadas:**
  - `openspec/specs/frontend/gestion-rubricas/spec.md`
  - `openspec/specs/frontend/gestion-comites/spec.md`
- **Verificación:** `npm run typecheck` (0 errores), `npm run lint` (0 errores, 0 advertencias), `npm run build` (0 errores, rutas `/rubricas` y `/comites` compiladas) y `openspec validate --all` (0 errores).
