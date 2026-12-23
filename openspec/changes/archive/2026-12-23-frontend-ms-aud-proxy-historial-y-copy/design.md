# Design

## Context

Ver `proposal.md` (sección *Why*) para la motivación. El cambio se limita exclusivamente a `frontend/` y no modifica ningún microservicio en `Apps/services/` ni `compose.yaml`.

Estado actual observado en el código:
1. `frontend/src/app/api/proxy/[service]/[...path]/route.ts` copia solo `content-type` y `etag` desde `upstream.headers` hacia `responseHeaders`.
2. `frontend/src/lib/api/config.ts` ya incluye `"aud": "MS_AUD_API_URL"`, mientras que `frontend/.env.example` tiene `MS_AUD_API_URL=http://localhost:8084` (en `compose.yaml` el puerto de `ms-aud` se enlaza en `127.0.0.1:8084`).
3. `frontend/src/lib/api/ms-becas/historial.service.ts` llama a `apiGet("becas", "api/v1/becas/historial", ...)` (inexistente), y `frontend/src/components/becas/historial-view.tsx` asume `PaginaHistorialBecasDto` (`items`, `totalRegistros`). En cambio, `Apps/services/ms-aud/Ascenso.Auditoria.Api/Controllers/v1/HistorialController.cs` expone:
   - `GET /api/v1/historial/mi-historial?pagina=&tamanoPagina=` (`historial:leer_propio`, rol `BECARIO`) → `PaginaResultado<HechoHistorialDto>` (`elementos`, `pagina`, `tamanoPagina`, `totalElementos`, `totalPaginas`).
   - `GET /api/v1/historial/becarios?programaId=&periodoId=&pagina=&tamanoPagina=` (`historial:leer`, roles `COORDINADOR_PROGRAMA`, `ADMIN_FINANCIERO`, `DIRECCION`) → `PaginaResultado<EstadoBecaDto>`.
   - `GET /api/v1/historial/becarios/{postulanteId}?periodoId=&pagina=&tamanoPagina=` (`historial:leer`) → `FichaHistorialDto` (`postulanteEstudianteId`, `becas`, `hechos`, `alertasDobleBeneficio`, `tieneConflictoDobleBeneficio`).
4. `frontend/package.json` no tiene actualmente un runner de pruebas (`jest`/`vitest`) instalado ni archivos `*test*`.
5. Cinco textos visibles en `frontend/src/components/` mencionan `"Firebase"` / `"Firebase Storage"`: `file-upload-dropzone.tsx:116`, `donantes-view.tsx:205`, `registrar-aporte-drawer.tsx:67`, `registrar-universidad-modal.tsx:65` y `universidades-view.tsx:258`.

## Goals / Non-Goals

**Goals:**
- Reenviar de forma declarativa los 6 encabezados de respuesta requeridos en el proxy BFF (`content-type`, `etag`, `content-disposition`, `x-codigo-verificacion`, `x-hash-sha256`, `x-neto-desembolsado`).
- Conectar `/becas/historial` a los tres endpoints reales de `ms-aud` vía proxy `"aud"` con tipado fiel a los DTOs C# serializados en camelCase (`PaginaResultado`, `EstadoBecaDto`, `HechoHistorialDto`, `FichaHistorialDto`, `AlertaDobleBeneficioDto`).
- Alinear `frontend/.env.example` con `MS_AUD_API_URL=http://127.0.0.1:8084`.
- Reemplazar las 5 menciones visibles de infraestructura (`Firebase` / `Firebase Storage`) por copy neutro de dominio.

**Non-Goals:**
- Modificar controladores, DTOs o políticas de `ms-aud` o `ms-becas`, ni editar `compose.yaml`.
- Introducir un framework pesado de testing en `frontend/` si no existe; cualquier prueba unitaria del proxy BFF debe ser ligera y ejecutable con Node.js (por ejemplo, `node:test` sobre un helper puro de reenvío de headers exportado o extraído), sin agregar dependencias innecesarias.
- Renombrar variables de entorno (`NEXT_PUBLIC_FIREBASE_*`), módulos (`firebase-storage.adapter.ts`) o propiedades de DTOs (`urlComprobanteFirebase`, `urlDocumentoPdfFirebase`).

## Decisions

### 1. Lista declarativa de encabezados de respuesta en el proxy BFF
- **Decisión**: Definir `HEADERS_RESPUESTA_PERMITIDOS` con `["content-type", "etag", "content-disposition", "x-codigo-verificacion", "x-hash-sha256", "x-neto-desembolsado"]` y una función auxiliar pura (`copiarHeadersRespuesta(upstreamHeaders: Headers): Headers` en un módulo auxiliar o dentro de `lib/api/` reutilizado por `route.ts`) para facilitar pruebas unitarias deterministas sin depender del runtime completo de Next.js.
- **Alternativa considerada**: Dejar el `if` inline en `route.ts` sin helper extraído; se descartó porque dificulta verificar unitariamente el reenvío de los 4 nuevos encabezados dado que `frontend/` no tiene `vitest`/`jest` ni mocks de `next-auth/jwt`.

### 2. Mapeo exacto entre `HistorialController.cs` y `historial.service.ts`
- **Decisión**: Tipar los contratos reales de `ms-aud` (camelCase según `System.Text.Json`) y exponer tres funciones en `frontend/src/lib/api/ms-becas/historial.service.ts` usando `apiGet("aud", ...)`:
  - `buscarBecariosHistorial({ programaId?, periodoId?, pagina?, tamanoPagina? })` → `GET api/v1/historial/becarios` → `PaginaResultadoAuditoriaDto<EstadoBecaAuditoriaDto>`
  - `obtenerFichaHistorialBecario(postulanteId, { periodoId?, pagina?, tamanoPagina? })` → `GET api/v1/historial/becarios/${postulanteId}` → `FichaHistorialAuditoriaDto`
  - `obtenerMiHistorialBecario({ pagina?, tamanoPagina? })` → `GET api/v1/historial/mi-historial` → `PaginaResultadoAuditoriaDto<HechoHistorialAuditoriaDto>`
- **Comportamiento por rol en `historial-view.tsx`**:
  - Si el usuario tiene rol administrativo de historial (`esAdminBeca || esAdminFinanciero`, es decir `COORDINADOR_PROGRAMA`, `DIRECCION` o `ADMIN_FINANCIERO`): la vista principal consulta `GET /api/v1/historial/becarios` (filtros `Programa (UUID)` y `Periodo académico (UUID)`), muestra la tabla de becas con su último estado (`EstadoBecaAuditoriaDto`) y permite hacer clic en una persona (o ingresar un `postulanteId` UUID en el panel de ficha) para cargar `GET /api/v1/historial/becarios/{postulanteId}` mostrando:
    1. Alertas de doble beneficio (`alertasDobleBeneficio`, resaltadas cuando `tieneConflictoDobleBeneficio === true`).
    2. Resumen de becas de la persona (`becas` con `estadoActual` y `fechaUltimoCambio`).
    3. Línea de tiempo paginada de hechos (`hechos.elementos` con `fechaHecho`, `tipoEntidad`, transición `estadoAnterior -> estadoNuevo`, `motivoJustificado`, `estadoTerminalIrreversible`, `operacionConOtp`, `usuarioAutorId`).
  - Si el usuario tiene únicamente rol `BECARIO`: la vista consulta automáticamente `GET /api/v1/historial/mi-historial` y renderiza su línea de tiempo paginada de `HechoHistorialAuditoriaDto` en la tabla principal.
  - Se conserva además la consulta directa de beca por UUID (`obtenerBeca`) en la sección secundaria para no perder la funcionalidad existente de inspección de detalle en `ms-becas`.
- **Alternativa considerada**: Mantener un único adaptador que finja la forma vieja `PaginaHistorialBecasDto`; se descartó porque `EstadoBecaDto`, `FichaHistorialDto` y `AlertaDobleBeneficioDto` tienen semántica más rica (último estado por beca, alertas de doble beneficio, `operacionConOtp`) que se perdería al aplanarlos.

### 3. Validación de UUID en filtros de `ms-aud`
- **Decisión**: Validar opcionalmente que `programaId`, `periodoId` y `postulanteId` sean UUID válidos antes de enviar la consulta a `ms-aud` (ya que `HistorialController` espera `Guid?` / `Guid` y devuelve `400` ante cadenas no UUID).
- **Riesgo mitigado**: Evita errores `400 Bad Request` innecesarios cuando el usuario escribe texto libre en filtros UUID.

### 4. Copy neutro en UI de carga de documentos
- **Decisión**: Reemplazar exactamente las 5 cadenas visibles identificadas en `frontend/src/components/`:
  - `file-upload-dropzone.tsx`: `"Seleccionar documento"`
  - `donantes-view.tsx`: `"Registro de aportantes, liquidez disponible y respaldo documental inmutable."`
  - `registrar-aporte-drawer.tsx`: `"Subiendo comprobante..."`
  - `registrar-universidad-modal.tsx`: `"Subiendo PDF de convenio..."`
  - `universidades-view.tsx`: `"Directorio maestro-detalle, convenios en PDF, carreras elegibles y versionado histórico de aranceles."`

## Risks / Trade-offs

- [Ausencia de framework de testing en `frontend/`] → Extraer el helper puro de reenvío de encabezados del proxy BFF y validarlo con `node --test` (integrado en Node.js sin nuevas dependencias) además de `lint` y `build`.
- [Usuarios con múltiples roles, p. ej. `COORDINADOR_PROGRAMA` + `BECARIO`] → Priorizar la vista administrativa (`buscarBecariosHistorial` + ficha por `postulanteId`) y ofrecer acceso/pestaña o botón para consultar también `mi-historial` si el usuario tiene rol `BECARIO`, o resolver de forma clara según `esAdminHistorial` vs `esBecario`.
- [Serialización de `PaginaResultado<T>` en `ms-aud` usa `elementos` y `totalElementos` en lugar de `items` y `totalRegistros`] → Tipar explícitamente `PaginaResultadoAuditoriaDto<T>` con `elementos`, `pagina`, `tamanoPagina`, `totalElementos`, `totalPaginas` y mapear `totalElementos` al prop `totalRegistros` del paginador de `BecaSectionShell`.
