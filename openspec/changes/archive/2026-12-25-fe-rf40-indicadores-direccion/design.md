# Design

## Context

Ver `proposal.md` para la motivación y alcance. En el estado actual del repositorio:

- **Backend `MS-AUD` (`RF-40`, mergeado):** expone `GET /api/v1/indicadores/direccion` (`IndicadoresDireccionController.cs`) y el hub SignalR `/hubs/indicadores-direccion` (`IndicadoresDireccionHub.cs`, evento `IndicadoresDireccionActualizados`). Ambos están protegidos con `PoliticaIndicadoresDireccion` (`reportes:leer_institucional` + `Requiere2FARequirement`, implementado en `ConfiguracionSeguridad.cs` y `SegundoFactor.cs`).
- **Infraestructura BFF ya existente en `frontend/`:**
  - `frontend/src/lib/api/config.ts` ya registra `"aud" -> "MS_AUD_API_URL"` y `frontend/.env.example` documenta `MS_AUD_API_URL=http://127.0.0.1:8084` (alineado con `compose.yaml`, puerto `8084:8080`).
  - `frontend/src/app/api/proxy/[service]/[...path]/route.ts` ya reenvía Bearer tokens server-side hacia `"aud"` sin exponerlos al cliente.
  - `frontend/src/app/api/realtime/token/route.ts` ya entrega `{ accessToken }` con `Cache-Control: no-store` a sesiones autenticadas para clientes SignalR.
  - `frontend/package.json` ya incluye `@microsoft/signalr` (`^11.0.0`), `lucide-react` (`^0.500.0`), `next` `15.3.0`, `react` `19.1.0`, `tailwindcss` `^4.1.0` y `typescript` `^5.8.0`.
- **Kit UI y sistema de diseño:** `docs/design_system.md`, `frontend/src/app/globals.css` y `frontend/src/components/ui/` proveen `KpiCard`, `Badge`, `EmptyState`, `ProblemAlert` y `Skeleton`. `KpiCardProps` admite `accentColor?: "slate" | "orange" | "amber" | "blue" | "emerald"` (sin variante `"red"`), y `components/ui/*` debe mantenerse intacto.

### Diagnóstico verificado de permisos de `DIRECCION` sobre catálogos auxiliares

Tras inspeccionar en modo solo lectura `CatalogoRbacSistema.cs`, `ProgramasController.cs`, `ConsultarProgramasQueryHandler.cs`, `ProveedorPoliticasPermiso.cs` y `PeriodosAcademicosController.cs`, se confirma:

| Catálogo | Endpoint y servicio frontend | Control de acceso real en backend | Acceso de `DIRECCION` |
| :--- | :--- | :--- | :--- |
| **Programas de becas (`ms-prg`)** | `GET /api/v1/programas?pagina=1&tamanoPagina=100` (`consultarProgramas`) | `ProgramasController` no aplica `[Authorize]` ni política de respaldo (`FallbackPolicy = null`) sobre `Consultar`. `ConsultarProgramasQueryHandler` valida `tamanoPagina` en `1..100` (el valor `100` es válido). En `CatalogoRbacSistema.cs`, `DIRECCION` ya posee `programas:leer` (y permisos de edición), por lo que seguirá autorizado incluso ante futuro endurecimiento PBAC. | **Sí autorizado** |
| **Periodos académicos (`ms-plt`)** | `GET /api/v1/periodos-academicos` (`listarPeriodosAcademicos`) | `PeriodosAcademicosController` exige únicamente `[Authorize]` a nivel de clase para `Listar` (JWT autenticado válido; ni política PBAC adicional ni filtro 2FA en el `GET`). Devuelve `IReadOnlyList<PeriodoAcademicoDto>` ordenado por `ordenSecuencia` ascendente. En `CatalogoRbacSistema.cs`, `DIRECCION` además posee `calendario:gestionar` y `calendario:activar_periodo`. | **Sí autorizado** |
| **Indicadores (`ms-aud`)** | `GET /api/v1/indicadores/direccion` y `/hubs/indicadores-direccion` | `PoliticaIndicadoresDireccion`: JWT válido + permiso `reportes:leer_institucional` (asignado por defecto **solo** a `DIRECCION` en `CatalogoRbacSistema.cs`) + segundo factor (`amr` en `otp`/`totp`/`mfa` o `acr` en `2fa`/`aal2`/`urn:ascenso:loa:2fa`). | **Sí autorizado (con 2FA)** |

**Estrategia de degradación de catálogos:**
Aunque `DIRECCION` tiene acceso confirmado a ambos catálogos, un rol personalizado creado por `RF-37` (con `reportes:leer_institucional` sin `programas:leer` ante futuro endurecimiento), una caída temporal de `ms-prg`/`ms-plt` (`502`/`503`) o la existencia de más de 100 programas históricos no deben impedir ver el panel. Por ello:
1. Los catálogos se cargan en paralelo con `Promise.allSettled([listarPeriodosAcademicos(), consultarProgramas({ pagina: 1, tamanoPagina: 100 })])` de forma totalmente desacoplada de `obtenerIndicadoresDireccion(...)`.
2. Mientras los catálogos cargan, la barra de filtros muestra `<Skeleton />` (cero flash de inputs manuales crudos).
3. Si un catálogo falla (`rejected` por `403`, `502`/`503` o red), el panel continúa operando con sus KPIs, gráficos y los filtros restantes; el selector afectado se muestra deshabilitado con una etiqueta discreta no bloqueante (`"Catálogo temporalmente no disponible"`), salvo si trae un filtro activo desde URL, en cuyo caso conserva una opción sintética legible (`"Programa seleccionado"` / `"Periodo seleccionado"`) para que el usuario pueda ver y limpiar el filtro.
4. Si un indicador referencia un `programaBecaId` o `periodoAcademicoId` ausente del mapa de catálogo, se le asigna una etiqueta legible determinista en orden de aparición (`"Programa de beca #1"`, `"Periodo académico #1"`) sin exponer UUIDs técnicos crudos como etiqueta principal.

## Goals / Non-Goals

**Goals:**
- Paridad 1:1 en TypeScript estricto (`strict: true`, `noUncheckedIndexedAccess: true`) con los DTOs y el evento SignalR de `ms-aud`.
- Sincronización en tiempo real robusta sin bucles de reconexión ante `401 SEGUNDO_FACTOR_REQUERIDO` o `403`, con *debounce* (`~450 ms`), protección contra carreras (`AbortController` + secuencia) y respaldo automático (`"respaldo"`).
- Seguridad en profundidad: `middleware.ts` + visibilidad exclusiva en `Topbar` + `<PermissionGate permission="reportes:leer_institucional">` esperando `status !== "loading"` + estados dedicados `401 2FA` y `403`.
- Interfaz ejecutiva limpia y 100 % responsive usando `KpiCard` existente + visualizaciones en **SVG y Tailwind CSS v4 puro** sin añadir dependencias npm.
- Cumplimiento absoluto de lenguaje ubicuo en español y privacidad (`RN-AUD-02`).

**Non-Goals:**
- Modificar `Apps/services/`, `compose.yaml`, `deploy/keycloak/`, `.env.local`, `frontend/package.json`, `frontend/package-lock.json`, `frontend/src/app/page.tsx`, `auth.ts`, `token.ts`, `components/ui/*` ni `api/realtime/token/route.ts`.
- Instalar librerías externas de visualización (Chart.js, Recharts, ECharts, ApexCharts, D3, etc.).
- Implementar exportación PDF/Excel (`RF-33`/`RF-36`) o vistas de reportes históricos de `RF-34` (fuera del alcance de `RF-40` / `HU 40.1`).

## Decisions

### D1. Contratos 1:1 y cliente HTTP de `ms-aud` (`frontend/src/lib/api/ms-aud/`)
- **Decisión:** Crear `frontend/src/lib/api/ms-aud/types.ts` e `indicadores.service.ts` reflejando exactamente la serialización JSON `camelCase` de `PanelIndicadoresDireccionDto.cs` e `INotificadorIndicadoresDireccion.cs`:
  - `PresupuestoIndicadorMonedaDto`: `moneda`, `presupuestoGestionado`, `presupuestoEjecutado`, `presupuestoComprometido`, `presupuestoDisponible`, `porcentajeEjecutado`.
  - `ResumenGlobalIndicadoresDireccionDto`: `postulantesRecibidos`, `postulantesActivosCiclo`, `becasActivadas`, `tasaAprobacionPorcentaje`, `becariosEnRiesgoIncumplimiento`, `totalesFinancierosPorMoneda`, `ultimaActualizacionTiempoRealUtc: string | null`.
  - `IndicadorDireccionItemDto`: `id`, `programaBecaId`, `periodoAcademicoId`, `postulantesRecibidos`, `postulantesActivosCiclo`, `becasActivadas`, `tasaAprobacionPorcentaje`, `becariosEnRiesgoIncumplimiento`, `presupuestosPorMoneda`, `ultimaActualizacionTiempoRealUtc`.
  - `FiltrosIndicadoresDireccionDto`: `periodoAcademicoId: string | null`, `programaBecaId: string | null`, `moneda: string | null`.
  - `PanelIndicadoresDireccionDto`: `resumenGlobal`, `indicadores`, `filtrosAplicados`.
  - `IndicadorDireccionActualizadoNotificacion`: `programaBecaId`, `periodoAcademicoId`, `ultimaActualizacionTiempoRealUtc`, `tipoEvento`.
- **Servicio:** `obtenerIndicadoresDireccion(filtros?: ConsultarIndicadoresDireccionParams, options?: { signal?: AbortSignal })` invoca `apiGet<PanelIndicadoresDireccionDto>("aud", "api/v1/indicadores/direccion", { query: { periodoAcademicoId, programaBecaId, moneda }, signal })`, normalizando `moneda` con `.trim().toUpperCase()`.
- **Alternativa descartada:** Usar `fetch` directo al puerto `8084` desde el cliente. Descartado porque violaría el patrón BFF y expondría el manejo de tokens al navegador.

### D2. Cliente en tiempo real SignalR con secuencia REST-primero, debounce y respaldo (`frontend/src/lib/realtime/indicadores-hub.ts`)
- **Decisión:** Modelar `indicadores-hub.ts` siguiendo el mismo patrón de `consultas-hub.ts` (reutilizando `@microsoft/signalr` y `GET /api/realtime/token`), leyendo `process.env.NEXT_PUBLIC_MS_AUD_HUB_URL?.trim() || ""` y documentando `NEXT_PUBLIC_MS_AUD_HUB_URL=http://127.0.0.1:8084/hubs/indicadores-direccion` en `frontend/.env.example`.
- **Secuencia segura anti-bucle:**
  1. Al montar el contenido autorizado, la vista ejecuta primero `obtenerIndicadoresDireccion(...)`.
  2. Solo cuando esa llamada devuelve `200 OK` se habilita el estado `canalAutorizado = true` que dispara la conexión al hub SignalR.
  3. Si REST responde `401 SEGUNDO_FACTOR_REQUERIDO` o `403`, se marca el bloqueo de seguridad (`requiereSegundoFactor` o `accesoRestringido`) y **jamás** se intenta abrir SignalR ni iniciar polling de respaldo.
- **Conexión estable frente a cambios de filtros:** Los filtros vigentes se mantienen sincronizados en un `useRef`, de modo que cambiar filtros reconsulta REST sin desconectar ni reconstruir la conexión SignalR.
- **Debounce y frescura:**
  - Al llegar `IndicadoresDireccionActualizados`, se programa/reinicia un temporizador de `450 ms` (`DEBOUNCE_ACTUALIZACION_MS = 450`) antes de reconsultar REST en modo silencioso con los filtros vigentes.
  - Cada consulta REST crea su propio `AbortController` (cancelando cualquier consulta previa en vuelo) y verifica un contador monotónico `secuenciaConsultaRef` para descartar respuestas tardías.
  - En `onreconnected`, dispara una reconsulta REST silenciosa inmediata para recuperar eventos emitidos durante la desconexión.
- **Modo `"respaldo"`:** Si `NEXT_PUBLIC_MS_AUD_HUB_URL` está vacía, falla `connection.start()` o se ejecuta `onclose`, el estado transiciona a `"respaldo"` (**Actualización periódica**), activando:
  - Refresco REST silencioso cada `30_000 ms` mientras `document.visibilityState === "visible"` y no haya error terminal de seguridad (`401 2FA`/`403`).
  - Refresco silencioso en `window.focus` y `document.visibilitychange` (`visible`) con cooldown mínimo de `15_000 ms`.
- **Alternativa descartada:** Conectar SignalR en paralelo con la primera llamada REST o actualizar contadores incrementando localmente desde el payload del push. Descartado porque: (a) sin 2FA SignalR entraría en errores/reintentos repetidos contra `/hubs/indicadores-direccion`; (b) el evento `IndicadoresDireccionActualizados` es una señal ligera post-commit sin montos ni conteos (por diseño del backend `RF-40`), por lo que la fuente de verdad de los datos agregados siempre es `GET /api/v1/indicadores/direccion`.

### D3. Protección de ruta, navegación exclusiva y Server Component mínimo
- **`frontend/src/middleware.ts`:**
  - Añadir `"/indicadores"` a `RUTAS_SOLO_EQUIPO_INTERNO` y `"/indicadores/:path*"` a `config.matcher`.
  - Añadir guardia PBAC aditiva análoga a `/administracion`: si `permisos.length > 0 && (pathname === "/indicadores" || pathname.startsWith("/indicadores/")) && !permisos.includes("reportes:leer_institucional")`, redirigir a `new URL("/", request.url)`.
- **`frontend/src/components/layout/topbar.tsx`:**
  - Añadir ítem `{ href: "/indicadores", label: "Indicadores", icon: BarChart3, matchPrefixes: ["/indicadores"], soloEquipoInterno: true, permisosVisibilidad: ["reportes:leer_institucional"] }` a `NAV_ITEMS`.
  - **Detalle crítico verificado en código:** el filtro `navItemsVisibles` de `topbar.tsx` tiene un fallback `!soloExterno || ...` que mostraría ítems internos a cualquier usuario interno si no hay un `if` explícito. Por tanto, se añadirá explícitamente:
    ```ts
    if (item.label === "Indicadores") {
      return tienePermiso(permissions, "reportes:leer_institucional");
    }
    ```
    garantizando visibilidad **únicamente** con `reportes:leer_institucional` (incluso si `permissions` está vacío o pertenece a otro rol interno).
- **`frontend/src/app/(dashboard)/indicadores/page.tsx` (`<= 15` líneas):**
  - Server Component `async` que resuelve `await searchParams` (`periodoAcademicoId`, `programaBecaId`, `moneda`) sin `useSearchParams()`, extrayendo el primer valor si llega como arreglo y pasándolos a `<IndicadoresView />`.
- **Espera de sesión + `<PermissionGate>`:**
  - Dado que `frontend/src/components/auth/permission-gate.tsx` lee `useSession()` sin esperar `status === "loading"` (y no debe modificarse), `IndicadoresView` consulta `const { status } = useSession()`. Mientras `status === "loading"` renderiza el esqueleto completo de pantalla; solo cuando `status !== "loading"` renderiza `<PermissionGate permission="reportes:leer_institucional" fallback={<EstadoAccesoRestringido />}><IndicadoresContenido ... /></PermissionGate>`, asegurando que ningún `useEffect` de red se ejecute antes de resolver la sesión ni sin permiso.

### D4. Sincronización de filtros con URL y preservación de monedas disponibles
- **Decisión:** Sincronizar filtros activos hacia `/indicadores?...` mediante `window.history.replaceState(null, "", nuevaUrl)` (igual que `notificaciones-view.tsx`), evitando recargas del App Router que desmontarían la conexión SignalR.
- **Saneamiento inicial:** Al recibir `initialPeriodoAcademicoId`, `initialProgramaBecaId` e `initialMoneda` desde `page.tsx`, validar que los IDs tengan formato UUID antes de preseleccionarlos y que `moneda` tenga formato ISO 4217 (o limpiar silenciosamente valores vacíos) para no atascar la vista con URLs rotas; si llega una moneda explícita inválida y se consulta, el manejo de `400 CONSULTA_INVALIDA` cubre igualmente el escenario.
- **Opciones de moneda:** Mantener un conjunto acumulado (`monedasDisponibles`) alimentado con las monedas devueltas en `resumenGlobal.totalesFinancierosPorMoneda` y `indicadores[].presupuestosPorMoneda` (además de la moneda activa si existe), ordenado alfabéticamente (`USD`, `VES`, etc.), para que al filtrar por una moneda concreta el usuario siga pudiendo alternar a otra moneda o volver a **Todas**.

### D5. Composición visual, `KpiCard` y gráficos SVG + Tailwind CSS v4 puro
Siguiendo `docs/design_system.md` y `frontend/src/app/globals.css` (primario `#F97316`, hover `#EA580C`, superficie `#FFFFFF`, lienzo `#F8FAFC`, borde `#E2E8F0`, texto `#0F172A`/`#475569`, éxito `#10B981`, advertencia `#F59E0B`, error `#EF4444`, `font-display` Plus Jakarta Sans + `font-sans` Inter):

1. **Encabezado ejecutivo:**
   - Título `font-display` **Panel de Indicadores** + subtítulo ejecutivo breve en español.
   - Píldora discreta de sincronización usando `<Badge dot>`:
     - `"en_vivo"` → `variant="success"` · **En vivo**
     - `"reconectando"` / `"conectando"` → `variant="warning"` · **Reconectando...**
     - `"respaldo"` → `variant="neutral"` · **Actualización periódica**
   - Marca de última actualización: `ultimaActualizacionTiempoRealUtc` formateada con `Intl.DateTimeFormat("es-VE", { timeZone: "America/Caracas", day: "2-digit", month: "short", year: "numeric", hour: "2-digit", minute: "2-digit" })` (o `"Sin actualizaciones registradas"` si es `null`).
   - Botón **Actualizar** con ícono `RefreshCw` (`animate-spin` durante refresco silencioso, manteniendo intactos los datos ya visibles).
2. **Fila de 4 `KpiCard` (`grid-cols-1 sm:grid-cols-2 xl:grid-cols-4 gap-4`):**
   - **Postulantes activos del ciclo** (`accentColor="blue"`): valor entero `es-VE`, `footer`: `"X postulaciones recibidas"`.
   - **Tasa de aprobación** (`accentColor="emerald"`): valor `XX,XX %` (`es-VE`, 2 decimales), `footer`: `"X becas activadas de Y recibidas"`.
   - **Presupuesto disponible** (`accentColor="orange"`):
     - 0 monedas → valor `"Sin registros"`, `footer`: `"Sin movimientos presupuestarios proyectados"`.
     - 1 moneda → valor formateado a 2 decimales + `unit={moneda}`, `footer`: `"XX,XX % ejecutado sobre <gestionado> <moneda>"`.
     - Múltiples monedas (`>= 2`) → valor principal de la primera moneda + `unit={moneda}` y `footer` con desglose explícito por cada moneda adicional (`"<moneda> <disponible>"` en badges/líneas limpias, nunca sumando `USD` + `VES`).
   - **Becarios en riesgo de incumplimiento**:
     - Cuando `> 0`: `accentColor="amber"`, ícono `AlertTriangle` en `#EF4444` y `footer` con `<Badge variant="danger" dot>Requiere seguimiento</Badge>` (resaltado visual claro sin modificar `KpiCard`).
     - Cuando `=== 0`: `accentColor="emerald"`, ícono `ShieldCheck` en `#10B981` y `footer` con texto positivo `"Sin alertas de incumplimiento"`.
3. **Visualización 1 — Ejecución presupuestaria por moneda (`grafico-presupuesto-moneda.tsx`):**
   - Tarjeta blanca `rounded-xl border border-[#E2E8F0] p-6`.
   - Por cada moneda en `totalesFinancierosPorMoneda`: cabecera con código de moneda, `% ejecutado` destacado y total gestionado; barra horizontal **SVG puro** (`viewBox="0 0 1000 28"`, `preserveAspectRatio="none"` o proporciones calculadas en utilidad pura) con segmentos proporcionales:
     - `Ejecutado` (`#F97316`)
     - `Comprometido` (`#F59E0B`, renderizado únicamente cuando `presupuestoComprometido > 0`)
     - `Disponible` (`#10B981`)
     - Pista base `#F1F5F9` cuando `gestionado === 0`.
   - Leyenda inferior responsive con montos exactos a 2 decimales (`es-VE`) por categoría y atributos accesibles (`role="img"`, `aria-label`).
4. **Visualización 2 — Desglose por programa y periodo (`grafico-desglose-programas.tsx`):**
   - **Gráfico comparativo SVG:** filas ordenadas por tasa de aprobación o por periodo/programa mostrando etiqueta legible (`Nombre del programa · Periodo`), barra SVG proporcional `[0..100]` en `#F97316` (o `#10B981` en tasas altas) con pista `#F1F5F9` y etiqueta numérica `XX,XX %` (`tabular-nums`), totalmente legible en móvil y escritorio sin etiquetas rotadas ni solapadas.
   - **Tabla ejecutiva responsive (`overflow-x-auto`):** columnas claras en español: *Programa de becas*, *Periodo académico*, *Postulantes (activos / recibidos)*, *Becas activadas*, *Tasa de aprobación*, *En riesgo* (badge de alerta si `> 0`) y *Presupuesto por moneda* (sub-líneas separadas por moneda con ejecutado, comprometido si `> 0` y disponible).

### D6. Estructura de archivos y humanización de errores
- **Ola 1 (contratos, realtime, seguridad y navegación):**
  - `frontend/src/lib/api/ms-aud/types.ts` (nuevo)
  - `frontend/src/lib/api/ms-aud/indicadores.service.ts` (nuevo)
  - `frontend/src/lib/realtime/indicadores-hub.ts` (nuevo)
  - `frontend/src/lib/api/problem-details.ts` (aditivo: `CONSULTA_INVALIDA`, `INDICADOR_DIRECCION_INVALIDO`, `UPSTREAM_NO_DISPONIBLE`, `SERVICIO_NO_CONFIGURADO`)
  - `frontend/src/middleware.ts` (aditivo: `/indicadores` en `RUTAS_SOLO_EQUIPO_INTERNO`, guardia PBAC `reportes:leer_institucional` y `config.matcher`)
  - `frontend/src/components/layout/topbar.tsx` (aditivo: ítem **Indicadores** condicionado estrictamente a `reportes:leer_institucional`)
  - `frontend/.env.example` (aditivo: sección/variable `NEXT_PUBLIC_MS_AUD_HUB_URL=http://127.0.0.1:8084/hubs/indicadores-direccion`)
- **Ola 2 (pantalla, componentes SVG y verificación):**
  - `frontend/src/app/(dashboard)/indicadores/page.tsx` (nuevo, `<= 15` líneas)
  - `frontend/src/components/indicadores/indicadores-utils.ts` (nuevo: utilidades puras de formato, detección de errores, segmentos SVG, URL y etiquetas fallback sin UUID)
  - `frontend/src/components/indicadores/grafico-presupuesto-moneda.tsx` (nuevo: SVG + Tailwind v4 puro)
  - `frontend/src/components/indicadores/grafico-desglose-programas.tsx` (nuevo: gráfico comparativo SVG + tabla responsive)
  - `frontend/src/components/indicadores/indicadores-view.tsx` (nuevo: orquestador cliente, `<PermissionGate>`, filtros, KPIs, estados 2FA/403/error/vacío y ciclo SignalR/respaldo)

## Risks / Trade-offs

- **[Riesgo: `NEXT_PUBLIC_MS_AUD_HUB_URL` ausente o CORS distinto de `http://localhost:3000`]** → Mitigación: el cliente `indicadores-hub.ts` detecta URL vacía o fallo en `start()`/`onclose` y degrada silenciosamente a modo `"respaldo"` (refresco REST cada ~30 s + foco/visibilidad con cooldown), mostrando **Actualización periódica** sin alertas intrusivas.
- **[Riesgo: Usuario autorizado con `reportes:leer_institucional` pero sin 2FA activo]** → Mitigación: la secuencia REST-primero detecta `401 SEGUNDO_FACTOR_REQUERIDO`, muestra el aviso dedicado de verificación en dos pasos y bloquea el inicio de SignalR y del respaldo periódico, evitando bucles de `401`.
- **[Riesgo: Respuesta `403 Forbidden` de `MS-AUD` sin cuerpo JSON ni `codigo: "PERMISO_DENEGADO"`]** → Mitigación: `esErrorAccesoRestringido(error)` evalúa `error instanceof ApiProblemError && error.status === 403` en lugar de depender exclusivamente de `error.esPermisoDenegado`.
- **[Riesgo: Flash de acceso restringido en `PermissionGate` durante carga de sesión]** → Mitigación: `IndicadoresView` intercepta `status === "loading"` de `useSession()` antes de montar `<PermissionGate>`, mostrando esqueletos `<Skeleton />` y bloqueando cualquier efecto de red.
- **[Riesgo: Fallo de `ms-prg`/`ms-plt` o programas fuera de los primeros 100 registros]** → Mitigación: carga independiente con `Promise.allSettled`, degradación no bloqueante de selectores y etiquetas legibles deterministas sin UUIDs crudos.
- **[Riesgo: Ráfagas de eventos de proyección o cambios rápidos de filtros causando condiciones de carrera]** → Mitigación: *debounce* de `450 ms`, `AbortController` para cancelar solicitudes previas y guardia por número de secuencia monotónico.
