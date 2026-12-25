# Design

## Context

Ver `proposal.md` para la motivación y alcance del cambio. El portal web de **Plataforma ASCENSO** (`frontend/`) corre sobre Next.js 15 App Router, React 19, TypeScript estricto (`strict: true`, `noUncheckedIndexedAccess: true`, `allowJs: false`), Tailwind CSS v4 y Auth.js v5 BFF + Keycloak. Todas las peticiones HTTP a microservicios transitan obligatoriamente por `@/lib/api/client` (`/api/proxy/<service>/...`) y la identidad visual sigue `docs/design_system.md` (*Ascenso Higher Ed Portal*) junto al kit compartido `frontend/src/components/ui/`.

En `Apps/services/ms-plt/Ascenso.Plataforma.Api/Controllers/v1/`, los dos controladores públicos de `RF-31` ya están implementados y verificados en producción:
- **`NotificacionesController`** (`/api/v1/notificaciones`): `[Authorize]` + `[TypeFilter(typeof(FiltroSegundoFactorRequerido))]` (sin política PBAC ni roles quemados). Expone `GET mias` y `POST {notificacionId:guid}/lectura` (`204 No Content`).
- **`ConfiguracionRecordatoriosController`** (`/api/v1/programas/{programaBecaId:guid}/configuracion-recordatorios`): `[Authorize(Policy = "PoliticaAtencionPostulaciones")]` (`mensajeria:atender_postulaciones`) + `[TypeFilter(typeof(FiltroSegundoFactorRequerido))]`. Expone `GET evaluacion-comite` y `PUT evaluacion-comite`.

En `frontend/src/lib/api/ms-plt/` ya existen `types.ts` (con `ListaPaginadaPltDto<T>`), `roles.service.ts`, `usuarios-internos.service.ts`, `periodos-academicos.service.ts` y `consultas.service.ts`, pero no existe aún ninguna pieza de `notificaciones` ni de `recordatorios`. Tampoco existe campana en `Topbar`, ruta `/notificaciones`, pestaña de recordatorios en `Administración` ni cobertura de los códigos de error RF-31 en `problem-details.ts`.

**Restricción de arquitectura:** este cambio es **100 % frontend**. No se modifican `Apps/services/ms-plt/`, ningún otro microservicio backend, `frontend/src/auth.ts`, `frontend/src/lib/auth/token.ts`, `package.json`, `package-lock.json`, `compose.yaml` ni `deploy/keycloak/`.

## Goals / Non-Goals

**Goals:**
- Alinear 1:1 los tipos TypeScript y servicios de `frontend/src/lib/api/ms-plt/` con los 4 endpoints reales, 6 enumeraciones `UPPER_SNAKE_CASE` y respuestas RFC 7807 de `ms-plt`.
- Proveer acceso inmediato a la bandeja interna mediante una campana fija en el bloque utilitario derecho de `Topbar` (fuera del `<nav>` principal para que no colapse en **Más**) sincronizada por evento personalizado `ascenso:notificaciones-actualizadas` y recuperación de foco/ruta, sin polling agresivo ni ruido ante `401 SEGUNDO_FACTOR_REQUERIDO`.
- Implementar `/notificaciones` como bandeja paginada (`tamanoPagina = 20`), filtrable (`Todas` / `No leídas`), con KPIs compactos, marcado individual de lectura (`204 No Content`), mapeo seguro de destino (`resolverDestinoNotificacion`) evitando `urlAccion` externas inexistentes, y manejo explícito de `401 SEGUNDO_FACTOR_REQUERIDO`.
- Implementar `/administracion/recordatorios` como 4.ª pestaña PBAC de `Administración` (`mensajeria:atender_postulaciones`), reutilizando `SelectorPrograma` + `cargarProgramasAuxiliares`, con aislamiento estricto de estado al cambiar `programaId`, señalización clara cuando `esPorDefecto === true` (`[5, 2]`), editor de chips `1..30` sin duplicados ordenados descendentemente y manejo explícito de `400`/`401`/`403` (por `error.status === 403`)/`404`/`409`/`503`.
- Agregar un acceso contextual discreto desde `/comites` hacia `/administracion/recordatorios` protegido por `PermissionGate`.
- Cumplir estrictamente el lenguaje ubicuo en español, sin `UPPER_SNAKE_CASE`, códigos internos, jerga técnica ni nombres de roles fijos en textos visibles.

**Non-Goals:**
- Modificar `Apps/services/ms-plt/` (incluido no retirar `FiltroSegundoFactorRequerido` de `NotificacionesController`, no agregar endpoint de conteo ni lectura masiva, y no agregar validación de `programa_ids`).
- Modificar `frontend/src/auth.ts` o `frontend/src/lib/auth/token.ts` para extraer `programa_ids` del JWT.
- Exponer controles de UI para `TipoPlazoVencimiento.EntregaReporteAcademico` (sin endpoint en `ms-plt`).
- Conectar notificaciones a `ConsultasHub` / SignalR (exclusivo de RF-32).
- Instalar dependencias en `package.json` / `package-lock.json` o alterar `compose.yaml` / `deploy/keycloak/`.

## Decisions

### 1. Contratos TypeScript 1:1 y Servicios API (`frontend/src/lib/api/ms-plt/`)

**Decisión:** Extender de forma estrictamente aditiva `frontend/src/lib/api/ms-plt/types.ts` (reutilizando `ListaPaginadaPltDto<T>`) y crear dos servicios dedicados (`notificaciones.service.ts` y `recordatorios.service.ts`), siguiendo el patrón existente de un servicio por recurso en `ms-plt`.

#### Tipos y enumeraciones exactas (verificados en `ComunicacionesDtos.cs`, `ComunicacionesMapeador.cs` y `Notificacion.cs`)

```ts
export type TipoHitoNotificacionCodigo =
  | "ASIGNACION_COMITE"
  | "RECORDATORIO_EVALUACION_COMITE"
  | "REPORTE_ACADEMICO_ENTREGADO"
  | "ALERTA_REPORTE_ACADEMICO_TARDIO"
  | "EVALUACION_PERMANENCIA_INCUMPLIMIENTO"
  | "CONSECUENCIA_PERMANENCIA_APLICADA";

export type CanalNotificacionCodigo = "CORREO_E_INTERNA";
export type PrioridadNotificacionCodigo = "NORMAL" | "ALTA";
export type EstadoEnvioNotificacionCodigo = "PENDIENTE" | "ENVIADA" | "FALLIDA";
export type TipoPlazoVencimientoCodigo = "EVALUACION_COMITE";
export type EntidadTipoNotificacion =
  | "CONVOCATORIA"
  | "BECA"
  | "REPORTE_ACADEMICO"
  | "EVALUACION_PERMANENCIA";

export interface NotificacionDto {
  id: string;
  tipoHito: TipoHitoNotificacionCodigo;
  canal: CanalNotificacionCodigo;
  prioridad: PrioridadNotificacionCodigo;
  estadoEnvio: EstadoEnvioNotificacionCodigo;
  titulo: string;
  mensaje: string;
  accionEsperada: string | null;
  urlAccion: string | null;
  entidadTipo: EntidadTipoNotificacion | string;
  entidadId: string;
  leida: boolean;
  fechaEnvio: string | null;
  fechaLectura: string | null;
  fechaCreacion: string;
}

export interface ConfiguracionRecordatorioDto {
  programaBecaId: string;
  tipoPlazo: TipoPlazoVencimientoCodigo;
  diasAnticipacion: number[];
  activo: boolean;
  esPorDefecto: boolean;
  fechaUltimaModificacion: string | null;
}

export interface ConfigurarRecordatoriosComiteRequest {
  diasAnticipacion: number[];
  activo: boolean;
}
```

#### Matriz de endpoints y servicios (exclusivamente vía `@/lib/api/client` hacia `"plt"`)

| # | Archivo | Función | Método y Ruta `ms-plt` (proxy `"plt"`) | Notas contractuales |
| :-: | :--- | :--- | :--- | :--- |
| 1 | `notificaciones.service.ts` | `listarMisNotificaciones(params?)` | `GET api/v1/notificaciones/mias` | Query `{ soloNoLeidas, pagina, tamanoPagina }`; normaliza `pagina >= 1` y acota `tamanoPagina` a `1..50` (default `20`). Retorna `ListaPaginadaPltDto<NotificacionDto>`. |
| 2 | `notificaciones.service.ts` | `contarMisNotificacionesNoLeidas(signal?)` | `GET api/v1/notificaciones/mias` | Envía `{ soloNoLeidas: true, pagina: 1, tamanoPagina: 1 }` y retorna `resultado.totalRegistros`. Aprovecha `ix_notificaciones_bandeja_usuario`. |
| 3 | `notificaciones.service.ts` | `marcarNotificacionLeida(notificacionId)` | `POST api/v1/notificaciones/${encodeURIComponent(notificacionId)}/lectura` | Sin cuerpo; `apiPost<void>` maneja `204 No Content` devolviendo `undefined` (verificado en `client.ts` líneas 82-84). |
| 4 | `recordatorios.service.ts` | `obtenerConfiguracionRecordatoriosComite(programaBecaId, signal?)` | `GET api/v1/programas/${encodeURIComponent(programaBecaId)}/configuracion-recordatorios/evaluacion-comite` | Retorna `ConfiguracionRecordatorioDto` (`esPorDefecto: true`, `[5, 2]` si no existe fila persistida). |
| 5 | `recordatorios.service.ts` | `configurarRecordatoriosComite(programaBecaId, payload)` | `PUT api/v1/programas/${encodeURIComponent(programaBecaId)}/configuracion-recordatorios/evaluacion-comite` | Envía `{ diasAnticipacion, activo }`. Retorna `ConfiguracionRecordatorioDto` con `esPorDefecto: false` y días ordenados descendentemente. |

### 2. Campana en `Topbar` y Sincronización sin Polling Agresivo

**Decisión:** Ubicar el botón de icono `Bell` en el contenedor derecho de utilidades de `frontend/src/components/layout/topbar.tsx` (inmediatamente antes del avatar de usuario y el botón **Cerrar sesión**), completamente fuera del `<nav ref={navDesktopRef}>`, visible solo cuando `!mostrarPortalPostulante && !soloExterno` (equipo interno).

- **Alternativa descartada:** Agregar **Notificaciones** como un ítem más de `NAV_ITEMS` o montar un `setInterval` cada 10 s. Se descartó porque en desktop el `ResizeObserver` podría colapsarlo dentro del menú **Más** perdiendo visibilidad inmediata, y un polling continuo multiplicaría llamadas innecesarias a `ms-plt`.
- **Mecanismo de sincronización:**
  - Exportar la constante `EVENTO_NOTIFICACIONES_ACTUALIZADAS = "ascenso:notificaciones-actualizadas"` y helper `notificarActualizacionNotificaciones()` en `frontend/src/components/notificaciones/notificaciones-utils.ts`.
  - El `Topbar` consulta `contarMisNotificacionesNoLeidas()` al montar (solo si sesión autenticada y usuario de equipo interno), al cambiar `pathname`, al recibir `window.addEventListener("ascenso:notificaciones-actualizadas", ...)` y al recuperar foco (`visibilitychange` cuando `document.visibilityState === "visible"` o `focus` con control básico para evitar ráfagas simultáneas).
  - **Degradación silenciosa:** si la consulta falla con `401` (`SEGUNDO_FACTOR_REQUERIDO` o sesión sin 2FA como enlace institucional) o cualquier fallo transitorio (`502`/`503`/red), se registra en estado local `conteoNoLeidas = null` (y ante `401 SEGUNDO_FACTOR_REQUERIDO` se marca una bandera `bloqueadoPor2FaRef` durante la sesión actual de componente para no reintentar en cada navegación), sin mostrar banners ni provocar cierre de sesión.
  - **Estética (`docs/design_system.md`):** botón `h-9 w-9` con `rounded-lg border`, estado inactivo `border-[#E2E8F0] bg-white text-[#475569] hover:bg-[#F8FAFC] hover:text-[#0F172A]`, estado activo en `/notificaciones` `border-[#FED7AA] bg-[#FFF7ED] text-[#EA580C]`, y badge pill `rounded-full bg-[#F97316] text-[10px] font-bold text-white` mostrando `conteo > 99 ? "99+" : String(conteo)`.

### 3. Bandeja `/notificaciones` y Mapeo Seguro de Destinos (`resolverDestinoNotificacion`)

**Decisión:**
- **`frontend/src/app/(dashboard)/notificaciones/page.tsx` (`<= 15` líneas):** Server Component `async` que resuelve `await searchParams` (`soloNoLeidas`, `pagina`) y renderiza `<NotificacionesView initialSoloNoLeidas={...} initialPagina={...} />`, evitando `useSearchParams()` sin `<Suspense>`.
- **`frontend/src/components/notificaciones/notificaciones-utils.ts`:**
  - Mapas de etiquetas en español natural y variantes de `Badge` para:
    - `TipoHitoNotificacionCodigo`:
      - `ASIGNACION_COMITE` → `"Asignación de comité"` (`info`)
      - `RECORDATORIO_EVALUACION_COMITE` → `"Recordatorio de evaluación"` (`warning`)
      - `REPORTE_ACADEMICO_ENTREGADO` → `"Reporte académico entregado"` (`success`)
      - `ALERTA_REPORTE_ACADEMICO_TARDIO` → `"Alerta de reporte tardío"` (`danger`)
      - `EVALUACION_PERMANENCIA_INCUMPLIMIENTO` → `"Incumplimiento de permanencia"` (`danger`)
      - `CONSECUENCIA_PERMANENCIA_APLICADA` → `"Consecuencia de permanencia"` (`warning`)
    - `PrioridadNotificacionCodigo`: `ALTA` → `"Prioridad alta"` (`danger` / acento destacado), `NORMAL` → `"Normal"` (`neutral`).
    - `EstadoEnvioNotificacionCodigo`: `ENVIADA` → `"Correo enviado"` (`success`), `PENDIENTE` → `"Correo pendiente"` (`warning`), `FALLIDA` → `"Correo no enviado"` (`danger`).
    - `EntidadTipoNotificacion`: `CONVOCATORIA` → `"Convocatoria"`, `BECA` → `"Beca"`, `REPORTE_ACADEMICO` → `"Reporte académico"`, `EVALUACION_PERMANENCIA` → `"Evaluación de permanencia"`.
  - Formateador de fechas en `es-VE` (`America/Caracas`).
  - **Mapeo seguro `resolverDestinoNotificacion(notificacion)`:**
    - `ms-plt` genera `urlAccion` absolutas como `https://plataforma.ascenso.edu/evaluaciones/convocatorias/{id}/rubrica` y `.../evaluaciones/convocatorias/{id}`, rutas que **no existen** en `frontend/src/app/(dashboard)/` (además de devolver `null` en los 4 hitos académicos). Por ello nunca se renderiza `urlAccion` directamente como `href`.
    - Regla determinista de `resolverDestinoNotificacion(notificacion): { href: string; etiqueta: string } | null`:
      - `tipoHito === "ASIGNACION_COMITE"` → `{ href: "/evaluaciones", etiqueta: "Ir a evaluaciones" }`
      - `tipoHito === "RECORDATORIO_EVALUACION_COMITE"` → `{ href: "/evaluaciones", etiqueta: "Ir a evaluaciones" }`
      - `tipoHito === "REPORTE_ACADEMICO_ENTREGADO"` o `tipoHito === "ALERTA_REPORTE_ACADEMICO_TARDIO"` → `{ href: "/becas/reportes", etiqueta: "Ir a reportes académicos" }`
      - `tipoHito === "EVALUACION_PERMANENCIA_INCUMPLIMIENTO"` o `tipoHito === "CONSECUENCIA_PERMANENCIA_APLICADA"` → `{ href: "/becas/otorgadas", etiqueta: "Ir a becas otorgadas" }`
      - Respaldo por `entidadTipo`: `"CONVOCATORIA"` → `{ href: "/comites", etiqueta: "Ir a comités" }`; `"REPORTE_ACADEMICO"` → `{ href: "/becas/reportes", etiqueta: "Ir a reportes académicos" }`; `"BECA"` o `"EVALUACION_PERMANENCIA"` → `{ href: "/becas/otorgadas", etiqueta: "Ir a becas otorgadas" }`; en cualquier otro caso `null` (no se muestra botón).
  - Limpieza ligera de mensajes de presentación: el cuerpo `mensaje` se muestra legiblemente evitando mostrar `entidadId` técnico como encabezado o código visible.
- **`frontend/src/components/notificaciones/notificaciones-view.tsx`:**
  - Sincroniza `soloNoLeidas` y `pagina` en URL vía `window.history.replaceState` para preservar filtros/página al recargar.
  - Carga en paralelo el listado actual (`tamanoPagina = 20`) y el conteo global de no leídas (`contarMisNotificacionesNoLeidas()`, o reutilizando `totalRegistros` cuando `soloNoLeidas === true` para ahorrar una petición) para alimentar las 2 `KpiCard` (**No leídas** y **Total en bandeja**).
  - Botón **Marcar como leída** (visible solo cuando `!notificacion.leida`) con estado de carga individual por `notificacionId`: ante `204`, actualiza optimistamente el ítem (o lo retira/refresca si el filtro activo es `soloNoLeidas === true`), actualiza KPIs y dispara `notificarActualizacionNotificaciones()`.
  - Ante `401 SEGUNDO_FACTOR_REQUERIDO`: presenta un estado informativo dedicado en español con icono `ShieldAlert`, sin bucle de recarga ni `signOut`. Ante `404 NOTIFICACION_NO_ENCONTRADA` o `409 CONCURRENCY_CONFLICT`, muestra `<ProblemAlert ocultarMetadatosTecnicos />` humanizado y ofrece refrescar la bandeja.

### 4. Configuración de Recordatorios en `/administracion/recordatorios` y Aislamiento de Estado

**Decisión:**
- **`frontend/src/app/(dashboard)/administracion/recordatorios/page.tsx` (`<= 15` líneas):** Server Component `async` que resuelve `await searchParams` (`programaId`) y renderiza `<RecordatoriosView initialProgramaId={programaId} />`.
- **Integración PBAC en el módulo Administración:**
  - `frontend/src/middleware.ts`: confirmar que `/administracion/recordatorios` queda cubierto por `"/administracion"` en `RUTAS_SOLO_EQUIPO_INTERNO` y `"/administracion/:path*"` en `config.matcher`; extender el bloque PBAC de `/administracion` (líneas 71-96) agregando `const tieneRecordatorios = permisos.includes("mensajeria:atender_postulaciones")`, incluir `"/administracion/recordatorios"` en `primeraAutorizada` y validar `pathname.startsWith("/administracion/recordatorios") && !tieneRecordatorios`. Además agregar `"/notificaciones"` a `RUTAS_SOLO_EQUIPO_INTERNO` y `"/notificaciones/:path*"` a `config.matcher`.
  - `frontend/src/components/administracion/administracion-subnav.tsx`: agregar la 4.ª pestaña `{ href: "/administracion/recordatorios", label: "Recordatorios", icon: BellRing, permisos: ["mensajeria:atender_postulaciones"] }` (corrigiendo de paso la guarda redundante dentro del `.map()` si corresponde, manteniéndolo mínimo).
  - `frontend/src/components/layout/topbar.tsx`: agregar `"mensajeria:atender_postulaciones"` a `PERMISOS_ADMINISTRACION` y el fallback `if (tienePermiso(permissions, "mensajeria:atender_postulaciones")) return "/administracion/recordatorios";` en `resolverHrefAdministracion`.
  - `frontend/src/app/(dashboard)/administracion/page.tsx`: agregar `if (tienePermiso(permisos, "mensajeria:atender_postulaciones")) redirect("/administracion/recordatorios");`.
  - `frontend/src/components/comites/comites-view.tsx`: agregar en el bloque derecho del encabezado (junto al botón **Conformar Comité**) un `<PermissionGate permission="mensajeria:atender_postulaciones">` con un `<Link>` de estilo botón secundario **Configurar recordatorios** apuntando a `/administracion/recordatorios` (o `/administracion/recordatorios?programaId=${encodeURIComponent(programaConsultaId)}` cuando `esGuidValido(programaConsultaId)`).
- **`frontend/src/components/administracion/recordatorios-view.tsx`:**
  - Protegida en raíz con `<PermissionGate permission="mensajeria:atender_postulaciones" fallback={<AvisoAccesoRestringido />} />` (esperando `status !== "loading"` antes de invocar `cargarProgramasAuxiliares` o `obtenerConfiguracionRecordatoriosComite`).
  - Reutiliza `AdministracionSubnav`, `SelectorPrograma` (`@/components/evaluacion/selector-programa`) y `cargarProgramasAuxiliares` (`@/lib/api/ms-pos/catalogos-auxiliares.service`).
  - **Nota explícita de alcance sobre `programa_ids`:** Ni `ms-plt` (`ConfiguracionRecordatoriosController`) ni `ms-prg` (`GET /api/v1/programas`) aplican hoy restricción por `programa_ids`, y `auth.ts`/`token.ts` quedan fuera de este cambio; por tanto el selector lista los programas devueltos por `cargarProgramasAuxiliares` (con respaldo manual de referencia en lenguaje natural cuando el catálogo no esté disponible).
  - **Sincronización URL y aislamiento estricto por `programaId`:**
    - Al seleccionar o limpiar programa, actualiza `?programaId=...` mediante `window.history.replaceState`.
    - El subcomponente de formulario recibe `key={programaSeleccionadoId}` (y las consultas usan `AbortController` + contador de secuencia) garantizando que al cambiar de Programa A a Programa B se desmonta/reinicia completamente el estado local (chips, input temporal, `activo`, errores de validación, `<ProblemAlert />` y banner de éxito) y se descartan respuestas tardías del programa anterior.
  - **Editor de `Recordatorios de Evaluación del Comité`:**
    - Título y subtítulo explícitos indicando alcance exclusivo a **Evaluación del Comité** (sin exponer controles para otros `TipoPlazoVencimiento`).
    - Cuando `configuracion.esPorDefecto === true`: muestra un banner y badge distintivo (*"Configuración predeterminada del sistema: 5 y 2 días antes del vencimiento; aún no personalizada para este programa"*).
    - Editor de chips `diasAnticipacion`:
      - Muestra los chips ordenados descendentemente (`5 días`, `2 días`, etc.) con botón de quitar chip (`X`).
      - Input numérico (`min={1}`, `max={30}`, `step={1}`) + botón **Agregar día** (y soporte `Enter`), validando inmediatamente en cliente: entero obligatorio, rango `1..30`, sin duplicados, y al menos 1 día antes de habilitar/enviar el guardado.
      - Botón secundario **Restablecer predeterminados (5 y 2 días)** para cargar `[5, 2]` con un clic antes de guardar.
    - Interruptor accesible (`role="switch"`, `aria-checked`) **Envío de recordatorios activo** y metadato de `fechaUltimaModificacion` en `es-VE` (`America/Caracas`, o *"Aún sin personalización guardada"* cuando es `null`).
    - **Manejo explícito de errores RFC 7807 (manteniendo datos del formulario):**
      - `error instanceof ApiProblemError && error.status === 403`: traducir explícitamente a mensaje de permisos insuficientes sin depender de `error.esPermisoDenegado` (que en `problem-details.ts` exige `codigo === "PERMISO_DENEGADO"`, ausente en el `403` del middleware de autorización de `ms-plt`).
      - `400` (`DIAS_ANTICIPACION_INVALIDOS`, `PROGRAMA_INVALIDO`, `NOTIFICACION_COMITE_INVALIDA`), `401` (`SEGUNDO_FACTOR_REQUERIDO`), `404` (`PROGRAMA_NO_ENCONTRADO`), `409` (`CONCURRENCY_CONFLICT`, `CONFLICTO_UNICIDAD`) y `503` (`DEPENDENCIA_NO_DISPONIBLE`) humanizados y mostrados en `<ProblemAlert ocultarMetadatosTecnicos />`.

### 5. Extensión de `frontend/src/lib/api/problem-details.ts`

Extender de forma estrictamente aditiva:
- `TITULOS_LEGIBLES_POR_CODIGO`:
  - `NOTIFICACION_NO_ENCONTRADA`: `"Notificación no encontrada"`
  - `DIAS_ANTICIPACION_INVALIDOS`: `"Días de anticipación inválidos"`
  - `PROGRAMA_NO_ENCONTRADO`: `"Programa de beca no encontrado"`
  - `PROGRAMA_INVALIDO`: `"Programa de beca inválido"`
  - `NOTIFICACION_COMITE_INVALIDA`: `"Datos de notificación inválidos"`
  - (Mantener `SEGUNDO_FACTOR_REQUERIDO`, `NO_AUTENTICADO`, `DEPENDENCIA_NO_DISPONIBLE`, `CONCURRENCY_CONFLICT` y `CONFLICTO_UNICIDAD` ya existentes.)
- `IDENTIFICADORES_TECNICOS_LEGIBLES`: añadir `ASIGNACION_COMITE`, `RECORDATORIO_EVALUACION_COMITE`, `REPORTE_ACADEMICO_ENTREGADO`, `ALERTA_REPORTE_ACADEMICO_TARDIO`, `EVALUACION_PERMANENCIA_INCUMPLIMIENTO`, `CONSECUENCIA_PERMANENCIA_APLICADA`, `CORREO_E_INTERNA`, `EVALUACION_COMITE`, `PENDIENTE`, `ENVIADA`, `FALLIDA`, `NORMAL`, `ALTA`.

## Risks / Trade-offs

- **Restricción 2FA de `NotificacionesController` frente a perfiles sin 2FA:** `ms-plt` exige `FiltroSegundoFactorRequerido` para todos los usuarios en `NotificacionesController`, lo cual impide que perfiles con `Exige2FA = false` (como `POSTULANTE`, `BECARIO` o `ENLACE_UNIVERSIDAD` sin 2FA) consulten sus notificaciones cuando `Seguridad:Validar2Fa=true`. *Mitigación en frontend:* restringir campana y `/notificaciones` a equipo interno, absorber silenciosamente `401 SEGUNDO_FACTOR_REQUERIDO` en `Topbar` (sin reintentos en bucle) y presentar un mensaje explicativo claro en `/notificaciones` para perfiles internos sin 2FA activo.
- **Sin endpoint dedicado de conteo ni push en tiempo real:** calcular el contador desde `GET .../mias?soloNoLeidas=true&pagina=1&tamanoPagina=1` implica una lectura ligera indexada por cambio de ruta/foco o evento local. *Mitigación:* evitar polling por intervalos cortos y reutilizar `totalRegistros` de la propia carga de `/notificaciones` cuando el filtro es `soloNoLeidas=true`.
- **Falta de filtrado por `programa_ids`:** como ni `ms-plt` RF-31 ni `ms-prg` restringen hoy por `programa_ids` y `auth.ts`/`token.ts` no se modifican, un coordinador autorizado verá el catálogo general de programas en `SelectorPrograma`. *Mitigación:* documentado explícitamente como decisión fuera de alcance hasta habilitar enforcement en `ms-plt` y exposición del claim en sesión.
- **Asimetría `GET` vs `PUT` para UUIDs inexistentes:** `GET .../evaluacion-comite` devuelve `[5, 2]` por defecto para cualquier GUID válido, mientras `PUT` valida existencia en `MS-PRG` y puede responder `404 PROGRAMA_NO_ENCONTRADO` o `503 DEPENDENCIA_NO_DISPONIBLE`. *Mitigación:* priorizar la selección desde `SelectorPrograma` y manejar explícitamente `404` y `503` al guardar conservando el formulario.
- **Rutas externas inexistentes en `urlAccion`:** depender de `urlAccion` llevaría a `plataforma.ascenso.edu/...` (404). *Mitigación:* resolver deterministamente el destino mediante `resolverDestinoNotificacion(notificacion)` hacia rutas reales verificadas del portal.
