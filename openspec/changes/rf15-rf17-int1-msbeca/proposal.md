# Proposal

## Why

Las vistas actuales del Bloque A de becas (`/becas/ofertas`, `/becas/otorgamiento` y `/becas/otorgadas`) mezclan el portal del postulante/becario con la gestión del equipo interno y obligan a los usuarios a copiar y pegar UUIDs porque `MS-BEC` solo expone consultas `GET` por identificador (`{ofertaId}` y `{becaId}`). Separar las rutas estudiantiles (`/mis-ofertas` y `/mis-becas`) e incorporar listados paginados reales en `MS-BEC` permite operar el flujo completo de otorgamiento, respuesta a oferta y seguimiento de compromiso con lenguaje de negocio claro y cero UUIDs visibles.

## What Changes

### Backend `MS-BEC` (solo responsabilidades propias de `MS-BEC`, CQRS-Lite)
- Nuevo endpoint paginado **`GET /api/v1/becas/ofertas`**:
  - Filtros opcionales: `busqueda` (código de beca, número de documento del estudiante o nombre de programa), `programaBecaId`, `periodoAcademicoId`, `estado`, `pagina` (por defecto `1`) y `tamanoPagina` (por defecto `10`, rango `1..50`).
  - Respuesta `PaginadoDto<OfertaResumenDto>` (`items`, `pagina`, `tamanoPagina`, `totalRegistros`) con resolución de URL de lectura para la carta PDF oficial.
  - Autorización simétrica fail-closed:
    - `POSTULANTE`/`BECARIO`: restringido exclusivamente al claim `postulante_id`; si el claim falta o es inválido, responde `403`.
    - `COORDINADOR_PROGRAMA`: restringido estrictamente al claim `programa_ids`; si viene vacío o solicita un `programaBecaId` fuera de alcance, responde `403` o resultado vacío según corresponda (fail-closed).
    - `DIRECCION`: acceso global.
- Nuevo endpoint paginado **`GET /api/v1/becas`**:
  - Filtros opcionales: `busqueda` (código de beca, número de documento del estudiante o nombre de programa), `programaBecaId`, `periodoAcademicoId`, `estado`, `estadoCompromiso`, `pagina` (por defecto `1`) y `tamanoPagina` (por defecto `10`, rango `1..50`).
  - Respuesta `PaginadoDto<BecaResumenDto>` con modalidad de cobertura, montos, avance de periodos, banderas/estado de compromiso (`requiereCompromisoFirmado`, `compromisoFirmadoAprobado`, `estadoCompromiso`, `compromisoId`) y fechas relevantes.
  - Misma política de autorización simétrica fail-closed por titularidad (`postulante_id`) o alcance (`programa_ids`).
- Pruebas unitarias en `Application.Tests` (Fakes/Stubs + valores límite de paginación y autorización), pruebas de integración con PostgreSQL 17 real (`ConsultasBeca` + `OfertasBecaController` + `BecasController`), auditoría de fábricas `WebApplicationFactory<Program>` y validación de los 5 pasos de CI en `Release`.

### Frontend (Next.js 15 + React 19 + Tailwind v4, cero UUIDs)
- Separación de rutas y navegación en `Topbar`:
  - Nuevas rutas del portal estudiantil: **`/mis-ofertas`** y **`/mis-becas`** (ya incluidas en `frontend/src/middleware.ts`).
  - Actualización de `frontend/src/components/layout/topbar.tsx` para apuntar a `/mis-ofertas` y `/mis-becas`, retirando `/becas/ofertas` y `/becas/otorgadas` de `RUTAS_PORTAL_POSTULANTE` para que el equipo interno vea **Gestión de Becas**.
- Rediseño incremental pantalla por pantalla (con capturas PNG de Stitch, `components/ui/*`, validadores de `frontend/src/lib/validation/*`, `humanizarErrorServidor` y `<ProblemAlert ocultarMetadatosTecnicos />`):
  1. **`/mis-ofertas`** (Portal del Postulante): tarjetas de ofertas propias, descarga de carta PDF, aceptar/rechazar con confirmación previa y validación en vivo.
  2. **`/mis-becas`** (Portal del Becario): ficha de beca vigente, progreso de periodos, carga de PDF de compromiso firmado (máx. 5 MB / firma `%PDF-`) y condiciones congeladas.
  3. **`/becas/otorgamiento`** (Equipo Interno): bandeja de postulaciones seleccionadas consumiendo `GET /api/v1/postulaciones` (`MS-POS`) cruzada con `GET /api/v1/becas/ofertas` (`MS-BEC`), buscador por nombre/cédula/código y modal contextual **Emitir oferta** (sin pegar UUIDs).
  4. **`/becas/ofertas`** (Equipo Interno): bandeja paginada con selectores de Programa (`MS-PRG`) y Periodo (`MS-PLT`) por nombre, drawer de detalle y anulación con confirmación + validación en vivo.
  5. **`/becas/otorgadas`** (Equipo Interno): cartera paginada con filtros por estado/compromiso, drawer de detalle con revisión de compromiso PDF y acciones de ciclo de vida (suspender, reanudar y revocar) con validación en vivo y cero UUIDs.

### Fuera de alcance (Cambio 2 / Bloque B)
- Pantallas `/becas/desembolsos`, `/becas/renovaciones`, `/becas/pausas`, `/becas/historial` (directorio + detalle `/becas/historial/[id]`) y `/becas/reportes` (Seguimiento Académico + Reportes Operativos), junto con sus endpoints `GET` de listado en `MS-BEC` / `MS-AUD`.
- No se modifica código interno ni base de datos de `MS-POS`, `MS-PRG`, `MS-PLT` ni `deploy/keycloak/ascenso-realm.json` en este cambio.

## Capabilities

### New Capabilities
<!-- Ninguna capacidad raíz nueva: ambas capacidades ya existen en openspec/specs/. -->

### Modified Capabilities
- `ms-beca/otorgamiento-beca`: agrega requisitos de consulta paginada y filtrada para ofertas de beca (`GET /api/v1/becas/ofertas`) y cartera de becas (`GET /api/v1/becas`) con autorización simétrica fail-closed.
- `frontend/becas`: separa las rutas del portal estudiantil (`/mis-ofertas`, `/mis-becas`) respecto a la gestión interna (`/becas/otorgamiento`, `/becas/ofertas`, `/becas/otorgadas`), elimina el uso de UUIDs manuales en esas 5 pantallas y añade reglas de validación en vivo y lenguaje ubicuo.

## Impact

- **Backend `Apps/services/ms-becas/`:**
  - `Application`: `PaginadoDto<T>`, `OfertaResumenDto`, `BecaResumenDto` (o extensión de DTOs de lectura), `ListarOfertasQuery`/`Handler`/`Validator`, `ListarBecasQuery`/`Handler`/`Validator` y ampliación de `IConsultasBeca`.
  - `Infrastructure`: implementación de `ListarOfertasAsync` y `ListarBecasAsync` en `ConsultasBeca.cs` usando `AsNoTracking()`, `EF.Functions.ILike` y paginación estricta en PostgreSQL.
  - `Api`: endpoints `[HttpGet]` en `OfertasBecaController` y `BecasController`, documentación OpenAPI y pruebas unitarias/integración.
- **Frontend `frontend/`:**
  - Capa tipada `src/lib/api/ms-becas/` (`types.ts`, `ofertas.service.ts`, `becas.service.ts`) y reuse de `ms-prg`/`ms-plt`/`ms-pos` vía BFF Proxy.
  - `src/components/layout/topbar.tsx`.
  - Nuevas páginas `src/app/(dashboard)/mis-ofertas/page.tsx`, `src/app/(dashboard)/mis-becas/page.tsx` y componentes dedicados en `src/components/becas/`.
  - Actualización de `otorgamiento-view.tsx`, `ofertas-view.tsx` y `otorgadas-view.tsx`.
- **Dependencias externas explícitas (sin acoplar bases de datos):**
  - La emisión `POST /api/v1/becas/ofertas` consume el contrato interno `MS-POS -> MS-BEC` (`GET /internal/v1/postulaciones/{id}/adjudicable`); cualquier incompatibilidad de campos en ese DTO deberá alinearse formalmente entre ambos equipos en un cambio separado de `MS-POS` (sin relajar el fallo cerrado de `MS-BEC`).
  - Los selectores legibles de Programa y Periodo Académico en el frontend reutilizan los catálogos existentes de `MS-PRG` y `MS-PLT` a través del proxy BFF.
- **Roadmap:** cubre el Bloque A del plan de rediseño y conexión real del módulo de Becas (RF-15, RF-16 y RF-17). El Bloque B se especificará en un cambio OpenSpec posterior.
