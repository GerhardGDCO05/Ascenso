# Proposal

## Why

El backend de `RF-40` (`HU 40.1`) en `MS-AUD` ya se encuentra mergeado con el endpoint de solo lectura `GET /api/v1/indicadores/direccion` y el hub en tiempo real `/hubs/indicadores-direccion`, protegidos mediante PBAC (`reportes:leer_institucional`), segundo factor (`RN-PLT-01`) y sin exposición de datos personales (`RN-AUD-02`). Sin embargo, la Dirección de la Fundación aún carece de una pantalla ejecutiva en el portal web `frontend/` que presente en tiempo real los postulantes activos del ciclo, la tasa de aprobación, el presupuesto disponible y su ejecución por moneda, y los becarios en riesgo de incumplimiento.

## What Changes

- **Capa API tipada de `ms-aud` (`frontend/src/lib/api/ms-aud/`):**
  - Nuevos módulos `types.ts` e `indicadores.service.ts` con contratos 1:1 contra `PanelIndicadoresDireccionDto` e `IndicadorDireccionActualizadoNotificacion`, consumiendo `GET /api/v1/indicadores/direccion` exclusivamente a través de `@/lib/api/client` con clave de proxy BFF `"aud"` (cero `fetch` directos).
- **Cliente en tiempo real resiliente (`frontend/src/lib/realtime/indicadores-hub.ts`):**
  - Reutilización de `@microsoft/signalr` y del endpoint BFF existente `GET /api/realtime/token`, leyendo `NEXT_PUBLIC_MS_AUD_HUB_URL` y escuchando el evento `IndicadoresDireccionActualizados`.
  - Secuencia segura anti-bucle: ejecutar siempre primero la consulta REST y abrir la conexión en tiempo real únicamente si REST responde `200 OK` (nunca ante `401 SEGUNDO_FACTOR_REQUERIDO` ni `403`).
  - *Debounce* (`~450 ms`) al recibir notificaciones antes de reconsultar REST con los filtros vigentes, con `AbortController` y guardia de secuencia frente a respuestas tardías.
  - Degradación automática a modo `"respaldo"` (refresco silencioso REST cada ~30 s y al recuperar foco/visibilidad con cooldown) cuando `NEXT_PUBLIC_MS_AUD_HUB_URL` no está configurada o se pierde la conexión.
- **Ruta, seguridad PBAC + 2FA y navegación:**
  - Registro de `/indicadores` en `frontend/src/middleware.ts` (`RUTAS_SOLO_EQUIPO_INTERNO`, verificación PBAC `reportes:leer_institucional` y `config.matcher`).
  - Entrada aditiva **Indicadores** en `frontend/src/components/layout/topbar.tsx`, visible únicamente cuando la sesión posee `reportes:leer_institucional`.
  - Nuevo Server Component `frontend/src/app/(dashboard)/indicadores/page.tsx` (`<= 15` líneas) leyendo `await searchParams` (`periodoAcademicoId`, `programaBecaId`, `moneda`) sin `useSearchParams()`.
  - Protección cliente mediante `<PermissionGate permission="reportes:leer_institucional">` esperando `status !== "loading"` antes de disparar peticiones.
- **Experiencia ejecutiva sin librerías externas de gráficos (`frontend/src/components/indicadores/`):**
  - Encabezado con título **Panel de Indicadores**, estado de sincronización discreto (**En vivo** / **Reconectando...** / **Actualización periódica**), marca de última actualización en `es-VE` (`America/Caracas`) y botón **Actualizar** con recarga no destructiva.
  - Barra de filtros (Periodo académico, Programa de becas, Moneda y **Limpiar filtros** condicional) sincronizada con URL vía `window.history.replaceState`, cargando catálogos en paralelo mediante `Promise.allSettled` (`tamanoPagina: 100` para programas), con `<Skeleton />` durante la carga y degradación limpia sin exponer UUIDs crudos.
  - Fila de 4 `KpiCard` ejecutivas reutilizadas del kit `components/ui/`: **Postulantes activos del ciclo**, **Tasa de aprobación**, **Presupuesto disponible** (separando monedas sin mezclar `USD` y `VES`) y **Becarios en riesgo de incumplimiento** (resaltado visual cuando es `> 0`).
  - Dos visualizaciones responsivas en **SVG + Tailwind CSS v4 puro** siguiendo `docs/design_system.md`: ejecución presupuestaria por moneda (`Ejecutado`, `Comprometido` si `> 0`, `Disponible` y `% ejecutado`) y desglose comparativo de tasa de aprobación por programa y periodo acompañado de tabla responsive (`overflow-x-auto`).
  - Estados estrictos para `401 SEGUNDO_FACTOR_REQUERIDO`, `403` (detectado por `error.status === 403`), error inicial (`<ProblemAlert ocultarMetadatosTecnicos />` + **Reintentar** sin KPIs falsos en cero), error de refresco preservando datos ya cargados y estado vacío (`<EmptyState />`).
- **Humanización de errores y configuración de entorno:**
  - Extensión aditiva en `frontend/src/lib/api/problem-details.ts` para códigos de `ms-aud` (`CONSULTA_INVALIDA` y errores de disponibilidad).
  - Documentación aditiva de `NEXT_PUBLIC_MS_AUD_HUB_URL` en `frontend/.env.example`.

## Capabilities

### New Capabilities
- `frontend/indicadores-direccion`: Panel ejecutivo de indicadores en tiempo real para la Dirección (`/indicadores`, `RF-40` / `HU 40.1`), abarcando contratos 1:1 y cliente HTTP de `ms-aud`, canal push con degradación segura a respaldo REST, filtros sincronizados con URL y degradación resiliente de catálogos, tarjetas KPI y visualizaciones en SVG + Tailwind CSS v4 puro, manejo estricto de PBAC/2FA/errores/vacío, privacidad (`RN-AUD-02`) y lenguaje ubicuo en español.

### Modified Capabilities
- `frontend/bootstrap-nextjs`: Registro protegido de `/indicadores` en `frontend/src/middleware.ts` (equipo interno, verificación PBAC `reportes:leer_institucional` y `config.matcher`) e incorporación aditiva del enlace **Indicadores** en `frontend/src/components/layout/topbar.tsx` visible exclusivamente con `reportes:leer_institucional`.

## Impact

- **Código afectado (100 % aislado en `frontend/` y `openspec/`):**
  - Nuevos archivos: `frontend/src/lib/api/ms-aud/types.ts`, `frontend/src/lib/api/ms-aud/indicadores.service.ts`, `frontend/src/lib/realtime/indicadores-hub.ts`, `frontend/src/app/(dashboard)/indicadores/page.tsx`, `frontend/src/components/indicadores/*`.
  - Modificaciones mínimas y aditivas: `frontend/src/middleware.ts`, `frontend/src/components/layout/topbar.tsx`, `frontend/src/lib/api/problem-details.ts`, `frontend/.env.example`.
- **Intactos (fuera de alcance):** `Apps/services/`, `compose.yaml`, `deploy/keycloak/`, `.env.local`, `frontend/package.json`, `frontend/package-lock.json`, `frontend/src/app/page.tsx`, `frontend/src/lib/auth/auth.ts`, `frontend/src/lib/auth/token.ts`, `frontend/src/components/ui/*`, `frontend/src/app/api/realtime/token/route.ts` y todos los módulos de otros integrantes.
- **Dependencias:** Cero librerías nuevas; reutiliza `@microsoft/signalr`, `lucide-react`, Next.js 15 App Router, React 19, Tailwind CSS v4 y el kit `components/ui/`.
- **Contratos externos consumidos:** `ms-aud` (`GET /api/v1/indicadores/direccion` y `/hubs/indicadores-direccion`), `ms-prg` (`GET /api/v1/programas?pagina=1&tamanoPagina=100`), `ms-plt` (`GET /api/v1/periodos-academicos`) y BFF `GET /api/realtime/token`.
