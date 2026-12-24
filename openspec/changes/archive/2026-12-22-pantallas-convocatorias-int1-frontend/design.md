# Diseño Técnico: Pantallas de Convocatorias y Documentos Requeridos (`MS-PRG`)

## Arquitectura y Contratos Reales (`MS-PRG` + `MS-PLT`)
- Toda comunicación pasa por el proxy BFF `/api/proxy/prg/api/v1/convocatorias...` y `/api/proxy/plt/api/v1/periodos-academicos` usando `apiGet`/`apiPost`/`apiPut`/`apiDelete`.
- **Paginación de `MS-PRG`:** usa `PaginadoResponse<T>` con propiedad `items`, `pagina`, `tamanoPagina`, `totalRegistros`, `totalPaginas`.
- **Estados de convocatoria:** `BORRADOR`, `PUBLICADA`, `CERRADA`, `CANCELADA` (retornados en mayúsculas por `EstadoConvocatoria.ACodigo()`; mostrados en la UI en formato título).
- **Endpoints reales de `ConvocatoriasController`:**
  - `GET /api/v1/convocatorias` (`pagina`, `tamanoPagina`, `estado`, `programaBecaId`, `busqueda`)
  - `POST /api/v1/convocatorias` (`CrearConvocatoriaRequest`)
  - `GET /api/v1/convocatorias/{convocatoriaId}` (`ConvocatoriaDetalleDto`)
  - `PUT /api/v1/convocatorias/{convocatoriaId}` (`EditarConvocatoriaRequest`)
  - `POST /api/v1/convocatorias/{convocatoriaId}/publicar` (`PublicarConvocatoriaRequest`)
  - `GET /api/v1/convocatorias/{convocatoriaId}/documentos-requeridos`
  - `POST /api/v1/convocatorias/{convocatoriaId}/documentos-requeridos`
  - `PUT /api/v1/convocatorias/{convocatoriaId}/documentos-requeridos/{documentoId}`
  - `DELETE /api/v1/convocatorias/{convocatoriaId}/documentos-requeridos/{documentoId}`
- **Catálogos auxiliares (cero UUIDs manuales):**
  - Programas de Beca: `consultarProgramas({ pagina: 1, tamanoPagina: 100 })` en `MS-PRG`.
  - Periodos Académicos: `listarPeriodosAcademicos()` en `MS-PLT` filtrando `estado !== "FINALIZADO"` para crear/editar, pero resolviendo nombres de todos los periodos en la tabla.
  - Universidades y Carreras elegibles: `consultarUniversidades({ pagina: 1, tamanoPagina: 100 })` y carga bajo demanda de carreras mediante `obtenerUniversidadPorId(id)` para las universidades seleccionadas. Si un catálogo auxiliar no responde, mostrar aviso en lenguaje natural con botón **Reintentar**.

## Permisos PBAC
- Vista general y lectura de documentos: `convocatorias:leer` (`PermissionGate`).
- Crear convocatoria borrador: `convocatorias:crear`.
- Editar convocatoria borrador y gestionar (crear/editar/eliminar) documentos requeridos: `convocatorias:editar`.
- Publicar convocatoria: `convocatorias:publicar`.

## Estructura de Archivos
- `frontend/src/lib/api/ms-prg/types.ts` (ampliación con DTOs y requests de Convocatorias y Documentos Requeridos)
- `frontend/src/lib/api/ms-prg/convocatorias.service.ts`
- `frontend/src/components/layout/topbar.tsx` (nuevo ítem `Admisión` → `/convocatorias`)
- `frontend/src/middleware.ts` (protección `/convocatorias` y `/convocatorias/:path*`)
- `frontend/src/app/(dashboard)/convocatorias/page.tsx`
- `frontend/src/components/convocatorias/convocatorias-view.tsx`
- `frontend/src/components/convocatorias/convocatoria-modal.tsx`
- `frontend/src/components/convocatorias/documentos-convocatoria-drawer.tsx`
- `frontend/src/components/convocatorias/publicar-convocatoria-modal.tsx`

## Decisiones de UX y Lenguaje Ubicuo
- Vista `/convocatorias` compacta: encabezado + barra de filtros + tabla paginada, sin tarjetas KPI.
- Formatos permitidos de documento presentados como checkboxes legibles (`PDF`, `JPG`, `PNG`) mapeados internamente a `application/pdf`, `image/jpeg`, `image/png`.
- Tamaño máximo permitido entre `1` y `5` MB (constante `DocumentoRequerido.TamanioMaximoPermitidoMb = 5`).
- Cero códigos técnicos, cero nombres de infraestructura y cero inputs manuales de UUID en la interfaz.
