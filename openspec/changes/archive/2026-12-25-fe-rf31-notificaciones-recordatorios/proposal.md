# Proposal

## Why

El microservicio `ms-plt` ya expone en producción los 4 endpoints de **Bandeja Interna de Notificaciones y Configuración de Recordatorios Preventivos del Comité (`RF-31`: HU 31.1 y HU 31.2)** en `NotificacionesController` y `ConfiguracionRecordatoriosController`, pero el portal web (`frontend/`) aún no cuenta con la campana ni la bandeja `/notificaciones` para consultar y marcar como leídas las notificaciones del equipo interno, ni con la pantalla `/administracion/recordatorios` para administrar los días de anticipación y el estado activo de los recordatorios de evaluación del comité por Programa de Beca. Incorporar ambas capacidades —100 % en `frontend/`— cierra la experiencia operativa de comunicaciones del comité y seguimiento académico sobre contratos reales verificados 1:1 sin modificar ningún microservicio backend, la autenticación OIDC ni las dependencias del proyecto.

## What Changes

- **Contratos reales 1:1 y dos servicios dedicados en `frontend/src/lib/api/ms-plt/`:**
  - Extender de forma estrictamente aditiva `frontend/src/lib/api/ms-plt/types.ts` (reutilizando `ListaPaginadaPltDto<T>`) con los 6 tipos/enums exactos en `UPPER_SNAKE_CASE` (`TipoHitoNotificacionCodigo`, `CanalNotificacionCodigo`, `PrioridadNotificacionCodigo`, `EstadoEnvioNotificacionCodigo`, `TipoPlazoVencimientoCodigo`, `EntidadTipoNotificacion`), los DTOs reales (`NotificacionDto`, `ConfiguracionRecordatorioDto`) y el contrato de solicitud (`ConfigurarRecordatoriosComiteRequest`), sin `any` ni `@ts-ignore`.
  - Crear `frontend/src/lib/api/ms-plt/notificaciones.service.ts` consumiendo exclusivamente `@/lib/api/client` (proxy BFF `"plt"`) con `encodeURIComponent(...)`:
    - `listarMisNotificaciones(params?)` → `GET api/v1/notificaciones/mias` (`soloNoLeidas`, `pagina`, `tamanoPagina` acotado `1..50`, default `20`).
    - `contarMisNotificacionesNoLeidas()` → `GET api/v1/notificaciones/mias?soloNoLeidas=true&pagina=1&tamanoPagina=1` retornando `totalRegistros`.
    - `marcarNotificacionLeida(notificacionId)` → `POST api/v1/notificaciones/{notificacionId}/lectura` (manejo limpio de `204 No Content`).
  - Crear `frontend/src/lib/api/ms-plt/recordatorios.service.ts` consumiendo exclusivamente `@/lib/api/client` (proxy BFF `"plt"`) con `encodeURIComponent(...)`:
    - `obtenerConfiguracionRecordatoriosComite(programaBecaId)` → `GET api/v1/programas/{programaBecaId}/configuracion-recordatorios/evaluacion-comite`.
    - `configurarRecordatoriosComite(programaBecaId, payload)` → `PUT api/v1/programas/{programaBecaId}/configuracion-recordatorios/evaluacion-comite`.
- **Campana en `Topbar` y Bandeja de Notificaciones en `/notificaciones`:**
  - Registrar `"/notificaciones"` en `RUTAS_SOLO_EQUIPO_INTERNO` y `"/notificaciones/:path*"` en `config.matcher` de `frontend/src/middleware.ts`.
  - Agregar en `frontend/src/components/layout/topbar.tsx` un botón de icono `Bell` en el bloque de utilidades derecho (fuera del `<nav>` principal para que nunca caiga en el menú `"Más"`), visible únicamente para equipo interno, enlazando directo a `/notificaciones` con badge circular `#F97316` (`99+` si supera 99) alimentado por `contarMisNotificacionesNoLeidas()`.
  - Sincronizar el contador del `Topbar` mediante el evento personalizado de ventana `ascenso:notificaciones-actualizadas` al marcar una notificación como leída y al recuperar foco o cambiar de ruta (sin polling agresivo), absorbiendo silenciosamente `401 SEGUNDO_FACTOR_REQUERIDO` o errores transitorios en `Topbar` sin reintentos en bucle ni alertas disruptivas.
  - Crear `frontend/src/app/(dashboard)/notificaciones/page.tsx` como Server Component (`<= 15` líneas) con `await searchParams` (`soloNoLeidas`, `pagina`) sin `useSearchParams`, montando `frontend/src/components/notificaciones/notificaciones-view.tsx`:
    - KPIs compactos (`KpiCard`: no leídas totales y total en bandeja), filtro rápido **Todas** / **No leídas**, lista paginada (`Pagination`, `tamanoPagina = 20`), badges legibles en español para prioridad (`ALTA` destacada), hito, estado de entrega por correo (`ENVIADA`/`PENDIENTE`/`FALLIDA`) y tipo de entidad sin mostrar valores crudos `UPPER_SNAKE_CASE` ni `entidadId` técnico como identificador principal.
    - Botón **Marcar como leída** (solo cuando `!leida`) actualizando optimistamente/refrescando la fila, disparando `ascenso:notificaciones-actualizadas` y manejando `404 NOTIFICACION_NO_ENCONTRADA` y `409 CONCURRENCY_CONFLICT`.
    - Mapeo seguro `resolverDestinoNotificacion(notificacion)` hacia rutas reales del portal (`/evaluaciones`, `/becas/reportes`, `/becas/otorgadas`, `/comites`) en lugar de enlazar directamente `urlAccion` absolutas inexistentes (`plataforma.ascenso.edu/...`).
    - Manejo explícito de `401 SEGUNDO_FACTOR_REQUERIDO` con mensaje claro en español sin bucle de recarga.
- **Configuración de Recordatorios del Comité en `/administracion/recordatorios` y acceso contextual en `/comites`:**
  - Crear `frontend/src/app/(dashboard)/administracion/recordatorios/page.tsx` como Server Component (`<= 15` líneas) con `await searchParams` para `programaId`, montando `frontend/src/components/administracion/recordatorios-view.tsx`.
  - Confirmar cobertura de `"/administracion/recordatorios"` bajo `RUTAS_SOLO_EQUIPO_INTERNO` y `"/administracion/:path*"` en `frontend/src/middleware.ts`, actualizando la lógica de redirección PBAC de `/administracion/*` para reconocer `mensajeria:atender_postulaciones` → `/administracion/recordatorios`.
  - Agregar la 4.ª pestaña **Recordatorios** en `frontend/src/components/administracion/administracion-subnav.tsx` protegida por `mensajeria:atender_postulaciones`, y actualizar de forma mínima y aditiva `PERMISOS_ADMINISTRACION`, `resolverHrefAdministracion` en `frontend/src/components/layout/topbar.tsx` y `frontend/src/app/(dashboard)/administracion/page.tsx`.
  - Agregar en `frontend/src/components/comites/comites-view.tsx` un botón secundario discreto **Configurar recordatorios** envuelto en `<PermissionGate permission="mensajeria:atender_postulaciones">` que navega a `/administracion/recordatorios` (con `?programaId=...` cuando haya programa seleccionado).
  - En `recordatorios-view.tsx`: proteger acceso con `<PermissionGate permission="mensajeria:atender_postulaciones">` sin disparar consultas no autorizadas, reutilizar `SelectorPrograma` + `cargarProgramasAuxiliares`, sincronizar `?programaId=...` en la URL con aislamiento estricto de estado al cambiar de programa, etiquetar claramente el formulario como **Recordatorios de Evaluación del Comité**, destacar cuando `esPorDefecto === true` (`[5, 2]` aún no personalizada), ofrecer editor de chips `diasAnticipacion` (enteros `1..30`, al menos 1 día, sin duplicados, orden descendente y atajo para restablecer `[5, 2]`), interruptor `activo`, `fechaUltimaModificacion` en `es-VE` (`America/Caracas`), y manejo explícito de errores RFC 7807 (`400`, `401 SEGUNDO_FACTOR_REQUERIDO`, `403` detectado por `error.status === 403`, `404 PROGRAMA_NO_ENCONTRADO`, `409 CONCURRENCY_CONFLICT`/`CONFLICTO_UNICIDAD`, `503 DEPENDENCIA_NO_DISPONIBLE`).
- **Lenguaje ubicuo y humanización de errores:**
  - Extender de forma aditiva `frontend/src/lib/api/problem-details.ts` con los códigos `NOTIFICACION_NO_ENCONTRADA`, `DIAS_ANTICIPACION_INVALIDOS`, `PROGRAMA_NO_ENCONTRADO`, `PROGRAMA_INVALIDO`, `NOTIFICACION_COMITE_INVALIDA` (verificando además `SEGUNDO_FACTOR_REQUERIDO`) y los identificadores legibles de enums de comunicaciones.
  - Garantizar cero valores `UPPER_SNAKE_CASE`, cero códigos internos (`RF-31`, `HU`, `RN-`), cero jerga técnica (`Guid`, `UUID`, `DTO`, `payload`, `null`) y cero menciones a roles fijos en textos visibles.
- **Fuera de alcance explícito:** cero cambios en `Apps/services/ms-plt/`, otros microservicios backend, `frontend/src/auth.ts`, `frontend/src/lib/auth/token.ts`, `package.json`, `package-lock.json`, `compose.yaml`, `deploy/keycloak/` ni `.env.local`.

## Capabilities

### New Capabilities
- `frontend/notificaciones-recordatorios`: Bandeja interna de notificaciones en `/notificaciones` con acceso desde campana en `Topbar`, y configuración de recordatorios de evaluación del comité por Programa de Beca en `/administracion/recordatorios` (con acceso contextual desde `/comites`), conectadas 1:1 con los 4 endpoints reales de `ms-plt` vía proxy BFF `"plt"`, con mapeo seguro de destinos internos, control PBAC/2FA, aislamiento de estado por programa y lenguaje ubicuo 100 % en español.

### Modified Capabilities
- `frontend/bootstrap-nextjs`: Incorporar en `Topbar` la campana de notificaciones para equipo interno fuera del `<nav>` principal con contador sincronizado y degradación silenciosa ante `401 SEGUNDO_FACTOR_REQUERIDO`, y ampliar el bloque **Administración** para reconocer `mensajeria:atender_postulaciones` hacia `/administracion/recordatorios`.
- `frontend/gestion-calendario-academico`: Ampliar el requisito de navegación PBAC del módulo **Administración** (`AdministracionSubnav`, `Topbar`, `/administracion/page.tsx` y `middleware.ts`) para contemplar la 4.ª pestaña **Recordatorios** (`/administracion/recordatorios`) habilitada por `mensajeria:atender_postulaciones`.
- `frontend/gestion-comites`: Añadir en `/comites` un acceso secundario contextual **Configurar recordatorios** protegido por `PermissionGate` (`mensajeria:atender_postulaciones`) que enlaza a `/administracion/recordatorios` preservando el `programaId` seleccionado cuando exista.

## Impact

- **Nuevos archivos previstos en `frontend/src/`:**
  - `lib/api/ms-plt/notificaciones.service.ts`
  - `lib/api/ms-plt/recordatorios.service.ts`
  - `app/(dashboard)/notificaciones/page.tsx`
  - `app/(dashboard)/administracion/recordatorios/page.tsx`
  - `components/notificaciones/notificaciones-utils.ts`
  - `components/notificaciones/notificaciones-view.tsx`
  - `components/administracion/recordatorios-view.tsx`
- **Archivos existentes modificados de forma mínima y aditiva en `frontend/src/`:**
  - `lib/api/ms-plt/types.ts`
  - `lib/api/problem-details.ts`
  - `middleware.ts`
  - `components/layout/topbar.tsx`
  - `components/administracion/administracion-subnav.tsx`
  - `app/(dashboard)/administracion/page.tsx`
  - `components/comites/comites-view.tsx`
- **Aislamiento estricto garantizado:** cero modificaciones en `Apps/services/`, `frontend/src/auth.ts`, `frontend/src/lib/auth/token.ts`, `package.json`, `package-lock.json`, `compose.yaml`, `deploy/keycloak/` ni `.env.local`.
