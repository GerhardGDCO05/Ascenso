# Propuesta: Pantallas de Gestión de Convocatorias y Documentos Requeridos (Fase 2 — Integrante 1)

## Problema y Motivación
El backend de `MS-PRG` ya implementa completamente los requisitos `RF-02.1` (creación de convocatorias en borrador, edición y publicación oficial) y `RF-03.1` (configuración de documentos requeridos por convocatoria). Sin embargo, el frontend aún no ofrece una vista administrativa para que el personal autorizado de la Fundación (Dirección y Coordinadores de Programa) cree convocatorias, configure sus criterios de elegibilidad, gestione los documentos exigidos y las publique.

## Alcance
1. **Navegación y seguridad (`Admisión`):**
   - Incorporar el módulo **Admisión** en el `Topbar` apuntando a `/convocatorias` (oculto para roles exclusivamente externos `POSTULANTE`/`BECARIO`), preparado para sumar `Postulaciones` en la Fase 4.
   - Proteger `/convocatorias` y `/convocatorias/:path*` en `frontend/src/middleware.ts`.
2. **Capa de servicios tipados 1:1 contra `MS-PRG`:**
   - Agregar `frontend/src/lib/api/ms-prg/convocatorias.service.ts` y ampliar `frontend/src/lib/api/ms-prg/types.ts` cubriendo los 9 endpoints de `ConvocatoriasController` a través del BFF proxy `/api/proxy/prg/...`.
3. **Gestión de Convocatorias (`/convocatorias` — `RF-02.1`):**
   - Vista compacta (sin tarjetas KPI) con filtros por búsqueda, Programa de Beca y estado (`Borrador`, `Publicada`, `Cerrada`, `Cancelada`) y tabla paginada.
   - Modal para crear/editar convocatorias en borrador seleccionando Programa de Beca (`MS-PRG`), Periodo Académico vigente/programado (`MS-PLT`), cronograma de 5 fechas, cupos, revisión documental previa y criterios de elegibilidad (promedio, edad, ingreso familiar, Universidades aliadas y Carreras permitidas por nombre, sin inputs manuales de UUID).
   - Modal de confirmación de publicación oficial verificando que exista al menos un documento requerido y advirtiendo la inmutabilidad tras publicar.
4. **Gestión de Documentos Requeridos (`RF-03.1`):**
   - Drawer lateral desde cada convocatoria para listar, agregar, editar y eliminar documentos requeridos (en modo solo lectura si la convocatoria ya no está en `Borrador`), con selector amigable de formatos (`PDF`, `JPG`, `PNG`) y límite de tamaño (`1–5 MB`).

## Fuera de alcance
- Portal público/externo del postulante (`/convocatorias-abiertas`, `/mi-perfil`, `/mis-postulaciones`) — Fase 3.
- Bandeja de revisión documental y anulación de elegibilidad (`/postulaciones`) — Fase 4.
- Modificaciones de backend en `MS-PRG`.
