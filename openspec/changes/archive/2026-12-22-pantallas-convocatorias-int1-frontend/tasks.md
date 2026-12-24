# Tareas de Implementación — Fase 2 (`pantallas-convocatorias-int1-frontend`)

## 1. Navegación, Seguridad y Capa de Servicios (`MS-PRG`)
- [x] 1.1 Agregar el ítem **Admisión** (`/convocatorias`) en `frontend/src/components/layout/topbar.tsx` (oculto para roles externos) y proteger `/convocatorias` y `/convocatorias/:path*` en `frontend/src/middleware.ts`.
- [x] 1.2 Agregar DTOs y contratos de Convocatorias y Documentos Requeridos en `frontend/src/lib/api/ms-prg/types.ts`.
- [x] 1.3 Implementar `frontend/src/lib/api/ms-prg/convocatorias.service.ts` con los 9 endpoints de `ConvocatoriasController` vía proxy BFF `prg`.

## 2. Vista Principal de Convocatorias (`/convocatorias`)
- [x] 2.1 Implementar `frontend/src/components/convocatorias/convocatorias-view.tsx` con barra de filtros (búsqueda, programa de beca, estado), tabla paginada, estados de carga/vacío/error y acciones protegidas por `PermissionGate` (sin tarjetas KPI).
- [x] 2.2 Crear la ruta `frontend/src/app/(dashboard)/convocatorias/page.tsx`.

## 3. Modales y Drawer de Gestión (`RF-02.1` + `RF-03.1`)
- [x] 3.1 Implementar `frontend/src/components/convocatorias/convocatoria-modal.tsx` (crear/editar borrador con selectores por nombre de programa, periodo vigente/programado, universidades y carreras dinámicas; cero UUIDs manuales).
- [x] 3.2 Implementar `frontend/src/components/convocatorias/documentos-convocatoria-drawer.tsx` (listado y CRUD completo en `Borrador`, solo lectura en otros estados, formatos `PDF`/`JPG`/`PNG` y tamaño `1–5 MB`).
- [x] 3.3 Implementar `frontend/src/components/convocatorias/publicar-convocatoria-modal.tsx` (resumen previo, bloqueo informativo si tiene `0` documentos requeridos y confirmación de publicación).

## 4. Auditoría, Validación y Cierre
- [x] 4.1 Ejecutar auditoría de lenguaje ubicuo (PRD + DDD), contratos BFF y cero inputs UUID manuales.
- [x] 4.2 Ejecutar `npm run typecheck`, `npm run lint`, `npm run build` limpio y `openspec validate pantallas-convocatorias-int1-frontend --strict`.
