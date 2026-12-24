# Tareas: Portal del Postulante (`pantallas-postulante-int1-frontend`)

## 1. Base transversal y contratos tipados (`MS-POS`)
- [x] 1.1 Actualizar `frontend/src/lib/api/problem-details.ts` con títulos legibles de dominio de `MS-POS` (perfil incompleto, convocatoria cerrada, documento inválido, conflicto de versión, subsanación vencida).
- [x] 1.2 Crear `frontend/src/lib/api/ms-pos/postulante.types.ts` con los DTOs 1:1 de `PostulantesController`, `ConvocatoriasController`, `BorradoresPostulacionController` y `PostulacionesController`.
- [x] 1.3 Crear servicios tipados vía proxy BFF `postulaciones`: `postulantes.service.ts`, `convocatorias-publicas.service.ts`, `borradores.service.ts` y `postulaciones-propias.service.ts` (incluyendo `FormData` con campo `Archivo`).
- [x] 1.4 Actualizar `frontend/src/components/layout/topbar.tsx`, `frontend/src/app/page.tsx` y `frontend/src/middleware.ts` para navegación exclusiva de `POSTULANTE` (**Convocatorias**, **Mis Postulaciones**, **Mi Perfil**), redirección inteligente en `/` y protección de rutas del portal.

## 2. Pantalla 1 — Mi Perfil (`/mi-perfil`)
- [x] 2.1 Implementar `frontend/src/app/(dashboard)/mi-perfil/page.tsx` y componentes en `frontend/src/components/postulante/` para registro inicial (`RF-01.1`) con catálogos de Universidad, Carrera y Periodo Académico (cero UUIDs) y consentimiento de datos.
- [x] 2.2 Implementar sección de perfil socioeconómico y grupo familiar (`RF-01.2`) con alta/edición/eliminación de integrantes, cálculo de totales y auto-guardado de borrador en `localStorage`.

## 3. Pantalla 2 — Convocatorias Abiertas (`/convocatorias-abiertas`)
- [x] 3.1 Implementar `frontend/src/app/(dashboard)/convocatorias-abiertas/page.tsx` y catálogo en tarjetas (`RF-02.2`) con búsqueda, detalle de criterios de elegibilidad y documentos exigidos, aviso si falta completar perfil y acción **Postularme / Retomar borrador**.

## 4. Pantallas 3 y 4 — Mis Postulaciones (`/mis-postulaciones` y `/mis-postulaciones/[id]`)
- [x] 4.1 Implementar `frontend/src/app/(dashboard)/mis-postulaciones/page.tsx` listando borradores en curso y postulaciones enviadas con estados legibles y nombres reales de convocatoria/programa.
- [x] 4.2 Implementar `frontend/src/app/(dashboard)/mis-postulaciones/[id]/page.tsx` para modo **Borrador** (carga/reemplazo/eliminación de documentos `multipart/form-data`, previsualización, resumen previo, descarte lógico auditable de borrador `DELETE /api/v1/borradores-postulacion/{id}` con reactivación limpia y envío formal `RF-03.2`–`3.3`).
- [x] 4.3 Implementar modo **Postulación enviada** en `/mis-postulaciones/[id]` (verificación de elegibilidad `RF-04`, subsanación de documentos rechazados `RF-03.4` lado postulante, historial de estados y modal de retiro voluntario con `versionEsperada` `RF-05`).

## 5. Auditoría, Verificación y Cierre
- [x] 5.1 Ejecutar auditoría de lenguaje ubicuo (PRD/DDD), cero UUIDs visibles, cero llamadas directas a `localhost` y errores humanizados en todas las vistas creadas.
- [x] 5.2 Ejecutar compuerta limpia (`npm run typecheck`, `npm run lint`, `npm run build`, `openspec validate pantallas-postulante-int1-frontend --strict`) con `exit 0`.
