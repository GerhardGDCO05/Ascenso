# Design

## Context

El frontend de Ascenso (`frontend/`, Next.js 15 + React 19 + Tailwind v4) ya cuenta desde el PR #149 (`b6426063` en `origin/develop`) con `/becas` dentro de `RUTAS_SOLO_EQUIPO_INTERNO` y `/mis-ofertas` + `/mis-becas` reservados en `RUTAS_PORTAL_POSTULANTE` de `middleware.ts`, además de guardas PBAC con fallo cerrado para Integrante 1/2 (`administracion`, `indicadores`, `convocatorias`, `postulaciones`, `rubricas`, `comites`, `evaluaciones`, `conflictos-interes`, `ranking`).

Sin embargo, la auditoría reveló brechas concretas que deben cerrarse sin pisar el PR #149:
1. **Rutas del portal aún inexistentes y enlaces desactualizados:** `/mis-becas` y `/mis-ofertas` no existen aún, y `Topbar` sigue enlazando **Mis Becas** a `/becas/otorgadas` y **Mis Ofertas** a `/becas/ofertas` (que ahora son bloqueadas por `middleware.ts`).
2. **Bug heredado en `PERMISOS_SOLO_EXTERNOS`:** En `middleware.ts`, `src/app/page.tsx` y `topbar.tsx`, `PERMISOS_SOLO_EXTERNOS` tiene el typo `consentimientos:gestionar_propio` (en plural, cuando `CatalogoRbacSistema` define `consentimiento:gestionar_propio`) y omite `mensajeria:atender_becas`. Además, `topbar.tsx` exige `esPostulante` en `mostrarPortalPostulante`. Por ello un `BECARIO` real con esos permisos de Keycloak todavía no es clasificado como `esSoloExterno`.
3. **Redirección genérica de `/becas/*`:** `middleware.ts` manda a externos desde cualquier `/becas/*` hacia `/convocatorias-abiertas` en lugar de redirigir `/becas/ofertas` → `/mis-ofertas` y `/becas*` → `/mis-becas` (preservando `?becaId=` / `?ofertaId=`).
4. **Fugas RBAC en vistas internas del Integrante 3:** `MIEMBRO_COMITE` (`EVALUADOR`) ve **Panel de Becas**, **Donantes**, **Universidades** y **Control Presupuestario** en `Topbar`; `/becas/reportes` deja **Generar reporte** habilitado para todos los roles; `/becas/desembolsos`, `/becas/renovaciones` y `/becas/pausas` muestran botones de escritura deshabilitados a roles sin permiso; y `/donantes`, `/universidades` y `/presupuesto` carecen de gates RBAC en sus controles de mutación.

## Goals / Non-Goals

**Goals:**
- Adoptar la **Opción B (separación total de prefijos)**: mantener **todo `/becas` y `/becas/*` 100% sellado para equipo interno** en `middleware.ts` (cero excepciones para `POSTULANTE`/`BECARIO`), maximizando la seguridad (*fail-closed* y aislamiento de código).
- Crear `/mis-becas` y `/mis-ofertas` como vistas 100% dedicadas al *Portal del Postulante*, replicando el estilo visual limpio de `MisPostulacionesView` (`/mis-postulaciones`) y usando únicamente **endpoints reales existentes** sin modificar el backend.
- Dotar a `/mis-becas` de todas las capacidades propias del `BECARIO` (compromiso firmado, línea de tiempo propia, solicitud de renovación, solicitud de pausa y entrega de reporte académico) para que nunca necesite acceder a `/becas/*`.
- Centralizar y corregir `PERMISOS_SOLO_EXTERNOS` y la detección de sesión externa en `frontend/src/lib/auth/roles-portal.ts`, consumido por `middleware.ts`, `src/app/page.tsx`, `topbar.tsx` y `beca-session.ts`, preservando intactas todas las guardas PBAC del PR #149.
- Eliminar fugas de navegación y botones de escritura no autorizados en `Topbar`, `/becas/*`, `/donantes`, `/universidades` y `/presupuesto`.

**Non-Goals:**
- No se crean ni modifican endpoints en `ms-becas`, `ms-aud`, `ms-prg`, `ms-plt` ni `ms-pos`.
- No se modifica `compose.yaml`, Keycloak ni el realm.
- No se alteran las guardas PBAC de Integrante 1/2 agregadas en el PR #149.

## Decisions

### 1. Separación estricta de prefijos (Opción B) y preservación del PR #149
- En `middleware.ts` (basado en `b6426063`):
  - Se conservan intactas `RUTAS_SOLO_EQUIPO_INTERNO` (con `/becas` completo), `RUTAS_PORTAL_POSTULANTE` (con `/mis-ofertas` y `/mis-becas`), `config.matcher` y todas las guardas PBAC de `/administracion/*`, `/indicadores`, Admisión y Evaluación/Comité.
  - Se reemplaza la constante duplicada `PERMISOS_SOLO_EXTERNOS` por el helper compartido `esSesionExclusivamenteExterna` de `frontend/src/lib/auth/roles-portal.ts` (que corrige `consentimiento:gestionar_propio` e incluye `mensajeria:atender_becas`).
  - Cuando `esSoloExterno && esRutaInterna`:
    - Si `coincidePrefijo(pathname, "/becas/ofertas")` → redirigir a `/mis-ofertas${search}`.
    - Si `coincidePrefijo(pathname, "/becas")` → redirigir a `/mis-becas${search}`.
    - Para cualquier otra ruta interna (`/programas`, `/donantes`, `/universidades`, `/presupuesto`, etc.) → redirigir a `/mis-becas` si tiene rol `BECARIO`, o a `/convocatorias-abiertas` si es únicamente `POSTULANTE`.
- En `src/app/page.tsx`: usar el mismo helper compartido; si `esSoloExterno`, redirigir a `/mis-becas` cuando tenga rol `BECARIO` y a `/convocatorias-abiertas` cuando sea únicamente `POSTULANTE`.

### 2. Estrategia de endpoints reales para `/mis-becas` (sin modificar backend)
Tras revisar todos los controladores de `Apps/services/ms-becas/Ascenso.Becas.Api/Controllers/v1/` y `Apps/services/ms-aud/Ascenso.Auditoria.Api/Controllers/v1/`:
- **`ms-becas` NO expone listado propio ni general** (`GET /api/v1/becas` y `GET /api/v1/becas/mis-becas` no existen). Solo expone `GET /api/v1/becas/{becaId:guid}` (autorizado por `PropiedadPostulante` —claim `postulante_id`— o por `AlcancePrograma`), y comandos propios de becario (`POST /api/v1/becas/{becaId}/compromisos`, `POST /api/v1/becas/{becaId}/renovaciones`, `POST /api/v1/becas/{becaId}/pausas`, `POST /api/v1/becas/{becaId}/reportes-academicos`).
- **`ms-aud` SÍ expone `GET /api/v1/historial/mi-historial`**, protegido por `historial:leer_propio` (asignado por defecto a `BECARIO`) y acotado al claim `postulante_id` del JWT. Devuelve `PaginaResultado<HechoHistorialDto>` con `becaId`, `programaBecaId`, `periodoAcademicoId`, `estadoNuevo` y `fechaHecho`.

**Flujo seguro en `MisBecasView` (`/mis-becas`):**
1. Consultar `consultarProgramas({ pagina: 1, tamanoPagina: 100 })` (`programas:leer`, disponible para `POSTULANTE` y `BECARIO`) para nombres legibles de programa.
2. Si el usuario tiene `historial:leer_propio` o rol `BECARIO`, invocar `obtenerMiHistorialBecario({ pagina: 1, tamanoPagina: 100 })`, extraer los `becaId` propios únicos e hidratar cada beca en paralelo con `Promise.allSettled(ids.map((id) => obtenerBeca(id)))`. Además conservar los hechos recibidos para mostrar la sección colapsable/pestaña **Mi historial** sin salir de `/mis-becas`.
3. Si el usuario es únicamente `POSTULANTE` (sin `historial:leer_propio`), **no invocar `mi-historial`** (cero `403`): si llega `?becaId=<uuid>` en la URL, consultar directamente `obtenerBeca(becaId)`; si no, mostrar `EmptyState` limpio con accesos a `/convocatorias-abiertas`, `/mis-ofertas` y un buscador puntual opcional por identificador.
4. En cada tarjeta de beca propia (solo para `BECARIO`), ofrecer acciones propias mediante modales dedicados dentro de `/mis-becas`:
   - **Ver detalle** (condiciones de permanencia de la oferta, carta PDF, plantilla/PDF del compromiso, últimos movimientos).
   - **Cargar compromiso** (cuando compromiso sea `null`, `PENDIENTE_CARGA` o `RECHAZADO`; `POST /api/v1/becas/{becaId}/compromisos`).
   - **Solicitar renovación** (`POST /api/v1/becas/{becaId}/renovaciones`).
   - **Solicitar pausa** (`POST /api/v1/becas/{becaId}/pausas`, con PDF <= 5 MB y SHA-256).
   - **Registrar reporte académico** (`POST /api/v1/becas/{becaId}/reportes-academicos`, con PDF <= 5 MB y SHA-256).

### 3. Estrategia de endpoints reales para `/mis-ofertas` (sin modificar backend)
- **`ms-becas` (`OfertasBecaController`)** no expone un listado propio de ofertas; expone `GET /api/v1/becas/ofertas/{ofertaId}` (`PropiedadPostulante`), `POST /api/v1/becas/ofertas/{ofertaId}/aceptar` (`RolPostulante` + `PropiedadPostulante`) y `POST /api/v1/becas/ofertas/{ofertaId}/rechazar` (`RolPostulante` + `PropiedadPostulante`).
- **`MisOfertasView` (`/mis-ofertas`)**:
  - Replica la estética limpia de `MisPostulacionesView` (sin `BecaSectionShell`, sin KPIs globales, sin `Emitir`/`Anular`, sin llamar a `GET /api/v1/becas/ofertas`).
  - Lee `?ofertaId=<uuid>` automáticamente si viene en la URL y ofrece un buscador limpio por identificador de oferta.
  - Muestra carta PDF, montos, duración, condiciones de permanencia y fecha de vencimiento; si el estado es `PENDIENTE_RESPUESTA` y el usuario tiene rol `POSTULANTE`, muestra **Aceptar oferta** y **Rechazar oferta**. Tras aceptar, enlaza a `/mis-becas?becaId={becaId}`.

### 4. Visibilidad en `Topbar`, vistas `/becas/*` internas y vistas `MS-PRG`
- **`Topbar` (`topbar.tsx`):**
  - `NAV_ITEMS_POSTULANTE`: **Mis Ofertas** → `/mis-ofertas`, **Mis Becas** → `/mis-becas`.
  - `RUTAS_PORTAL_POSTULANTE`: incluir `/mis-ofertas` y `/mis-becas`, quitar `/becas/ofertas` y `/becas/otorgadas`.
  - `mostrarPortalPostulante = soloExterno` (cubre `POSTULANTE`, `BECARIO` y ambos).
  - En `NAV_ITEMS` internos: marcar **Panel de Becas** con `soloEquipoInterno: true` y restringir **Panel de Becas**, **Donantes y Aportes**, **Universidades y Convenios** y **Control Presupuestario** para que no se muestren a `MIEMBRO_COMITE` (`EVALUADOR`) sin permisos sobre esos módulos.
- **Vistas internas `/becas/*`:**
  - Al estar 100% selladas por `middleware.ts`, ya no necesitan modo externo; se refuerzan con ocultamiento estricto de botones no autorizados por rol (`reportes-view.tsx`: **Generar reporte** solo para `esAdminBeca || esAdminFinanciero` y **Registrar reporte académico** solo para `puedeEntregarReporte`; `desembolsos-view.tsx`: ocultar botones cuando `!puedeGestionarDesembolsos`; `renovaciones-view.tsx` y `pausas-view.tsx`: ocultar acciones de otro rol en lugar de deshabilitarlas) y bloqueo limpio en `panel-becas-view.tsx` / `configuracion-view.tsx` para `MIEMBRO_COMITE`.
- **Vistas `MS-PRG`:**
  - `donantes-view.tsx`: mostrar **Registrar donante**, **+ Aporte**, **Editar contacto** y **Desactivar/Reactivar** solo a `ADMIN_FINANCIERO`, `COORDINADOR_PROGRAMA` y `DIRECCION`.
  - `universidades-view.tsx`: mostrar **Registrar universidad**, **Nuevo convenio**, **Marcar como VENCIDO**, **Agregar carrera** y publicación de costos solo a `COORDINADOR_PROGRAMA` y `DIRECCION`.
  - `presupuesto-view.tsx`: mostrar **Ejecutar cierre de período** solo a `ADMIN_FINANCIERO`, `COORDINADOR_PROGRAMA` y `DIRECCION`.

## Risks / Trade-offs

- **Dependencia de `ms-aud` para listar becas en `/mis-becas` y consulta por ID en `/mis-ofertas`:** Mientras `ms-becas` no publique listados propios (`GET /api/v1/becas/mis-becas`, `GET /api/v1/becas/ofertas/mias`), `/mis-becas` descubre `becaId`s vía `ms-aud` (`mi-historial`) con respaldo de consulta directa por `?becaId=`, y `/mis-ofertas` opera por `?ofertaId=` / consulta directa. *Mitigación:* UX limpia sin `403`, hidratación resiliente con `Promise.allSettled` y degradación controlada si `ms-aud` o `ms-becas` no responden.
- **Mantenimiento de pruebas unitarias existentes de `becas`:** Al ocultar botones en lugar de mostrarlos deshabilitados en `desembolsos-view`, `renovaciones-view`, `pausas-view` y `reportes-view`, se revisarán y actualizarán las pruebas unitarias de frontend correspondientes durante el `apply`.
