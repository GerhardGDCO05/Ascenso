# Proposal

## Why

El microservicio `ms-postulaciones` ya expone los 4 endpoints productivos de **Declaración y Gestión de Conflictos de Interés (`RF-39`: HU 39.1 y HU 39.2)** en `ConflictosInteresController` bajo autorización PBAC (`evaluaciones:calificar`, `comites:gestionar` y `conflictos_interes:gestionar`), pero el portal web (`frontend/`) aún no ofrece la interfaz para que evaluadores y coordinadores declaren conflictos irreversibles sobre una postulación ni la bandeja operativa de alertas y asignación de Autoridad Delegada en `/conflictos-interes`. Completar esta integración 100 % en `frontend/` cierra el ciclo de imparcialidad del Comité Evaluador (`RN-POS-06`) junto con `/rubricas`, `/comites` y `/evaluaciones` sin requerir modificaciones en los microservicios backend.

## What Changes

- **Contratos reales 1:1 y servicio API en `frontend/src/lib/api/ms-pos/`:**
  - Extender de forma estrictamente aditiva `frontend/src/lib/api/ms-pos/types.ts` con los tipos exactos de `ConflictosInteresController` y `ConflictoInteresDto`: `RolConflicto`, `EstadoSeguimientoConflictoInteres`, `TipoDelegado`, `ConflictoInteresDto`, `RegistrarConflictoInteresRequest` y `AsignarDelegadoConflictoInteresRequest`.
  - Crear `frontend/src/lib/api/ms-pos/conflictos-interes.service.ts` consumiendo exclusivamente vía `@/lib/api/client` (proxy BFF `"postulaciones"`) los 4 endpoints reales:
    - `POST /api/v1/postulaciones/{postulacionId}/conflictos-interes` (`{ motivoJustificado, rolDeclarante }`, `10..1000` caracteres tras `trim`, irreversible).
    - `GET /api/v1/postulaciones/{postulacionId}/conflictos-interes` (`ConflictoInteresDto[]`).
    - `GET /api/v1/conflictos-interes?convocatoriaId&estadoSeguimiento&pagina&tamano` (`PaginaPosDto<ConflictoInteresDto>`).
    - `POST /api/v1/postulaciones/{postulacionId}/conflictos-interes/{conflictoId}/delegacion` (`{ usuarioDelegadoId, tipoDelegado }`).
- **Integración contextual de conflictos de interés en `/evaluaciones` (`Evaluador` y `Coordinador`):**
  - En **Mis Asignaciones** (`evaluaciones-view.tsx`) y en `calificacion-drawer.tsx` (protegido con `evaluaciones:calificar`):
    - Incorporar la acción **"Declarar conflicto"** habilitada para asignaciones en `PENDIENTE`, `EN_PROGRESO` o `COMPLETADA` y oculta en `REASIGNADA_POR_CONFLICTO` (así como en evaluaciones ya en `INVALIDADA_POR_CONFLICTO`), abriendo el modal reutilizable de declaración con advertencia explícita de irreversibilidad e invalidación de la evaluación y enviando siempre `rolDeclarante: "EVALUADOR"`.
    - Al confirmarse el registro, refrescar automáticamente **Mis Asignaciones** y **Mis Evaluaciones** para reflejar la asignación en `REASIGNADA_POR_CONFLICTO` y la evaluación en `INVALIDADA_POR_CONFLICTO` en modo de solo lectura.
    - En filas en estado `REASIGNADA_POR_CONFLICTO`, habilitar la acción **"Ver conflicto"** bajo demanda que consulta `GET /api/v1/postulaciones/{postulacionId}/conflictos-interes` (evitando consultas N+1 al listar) y selecciona el registro del usuario autenticado (`usuarioDeclaranteId === session.user.id`, con respaldo al primer elemento).
  - En `supervision-evaluaciones-panel.tsx` (protegido con `comites:gestionar`): cuando exista una postulación consultada, habilitar el botón contextual **"Declarar conflicto"** que abre el mismo modal con `postulacionId` precargado y enviando `rolDeclarante: "COORDINADOR"`.
- **Nueva pantalla `/conflictos-interes` (100 % PBAC, sin Stitch, sistema visual *Ascenso Higher Ed Portal* y kit `components/ui/`):**
  - Crear `frontend/src/app/(dashboard)/conflictos-interes/page.tsx` (`<= 15` líneas, `await searchParams` para filtros iniciales opcionales) y sus componentes modulares en `frontend/src/components/conflictos-interes/`.
  - **Bloque Declaración de Coordinador (`PermissionGate permission="comites:gestionar"`):** botón **"Declarar conflicto de interés"** que abre el modal reutilizable con campo **"Identificador de postulación"** (validación de formato en cliente sin usar las palabras `UUID`/`GUID`), chips sugeridos leídos de forma segura *best-effort* desde `localStorage` (`ascenso.evaluaciones.supervision.historial.v1`) y envío explícito de `rolDeclarante: "COORDINADOR"`.
  - **Bloque Bandeja de Alertas y Delegación (`PermissionGate permission="conflictos_interes:gestionar"`):**
    - 4 `KpiCard` globales (`REEMPLAZO_PENDIENTE`, `DELEGACION_PENDIENTE`, `REEMPLAZADO`, `DELEGADO`) consultados en paralelo con `tamano=1` mediante `Promise.allSettled` para tolerar fallos individuales mostrando `—` sin bloquear la bandeja.
    - Filtros por convocatoria (*best-effort* vía `catalogos-auxiliares.service.ts`) y por `estadoSeguimiento`, tabla paginada (`Pagination`), drawer de detalle de conflicto sin PII del postulante ni `ipOrigen`, y acción **"Asignar delegación"** exclusivamente en filas `DELEGACION_PENDIENTE`.
    - Modal de asignación de delegación con selector de `tipoDelegado` (`COORDINADOR` | `DIRECCION`), carga *best-effort* de usuarios internos activos desde `ms-plt` filtrados por tipo de delegado y excluyendo a `conflicto.usuarioDeclaranteId`, degradación limpia a campo manual **"Identificador del usuario delegado"** con validación cliente si `ms-plt` falla o no está autorizado, y advertencia explícita cuando el usuario autenticado coincide con `usuarioDeclaranteId` (autodelegación prohibida por `CONFLICTO_INTERES_DECISOR`).
  - Cuando un usuario autenticado carece tanto de `conflictos_interes:gestionar` como de `comites:gestionar`, presentar un aviso informativo neutro en español sin disparar llamadas a `ms-postulaciones`.
- **Integración aditiva en navegación, middleware y manejo de errores RFC 7807:**
  - `frontend/src/middleware.ts`: añadir `"/conflictos-interes"` a `RUTAS_PROTEGIDAS` y `"/conflictos-interes/:path*"` a `config.matcher`.
  - `frontend/src/components/evaluacion/evaluacion-subnav.tsx`: añadir la 4.ª pestaña **Conflictos de Interés** (`/conflictos-interes`), visible con `conflictos_interes:gestionar` o `comites:gestionar`.
  - `frontend/src/components/layout/topbar.tsx`: añadir `"conflictos_interes:gestionar"` a `PERMISOS_EVALUACION_COMITE`, `"/conflictos-interes"` a `matchPrefixes` y fallback de entrada `/rubricas` → `/comites` → `/evaluaciones` → `/conflictos-interes`.
  - Mapear explícitamente todos los códigos de error RFC 7807 de registro y delegación a mensajes claros en español natural, manteniendo abiertos los modales y preservando los datos ingresados ante error, y cumpliendo estrictamente el lenguaje ubicuo sin códigos internos, jerga técnica ni nombres de roles fijos en textos visibles.
- **Fuera de alcance explícito:** cero cambios en `Apps/services/ms-postulaciones/` ni en otros microservicios, cero cambios en `package.json`, `package-lock.json`, `compose.yaml`, `deploy/keycloak/` ni `.env.local`.

## Capabilities

### New Capabilities
- `frontend/gestion-conflictos-interes`: Pantalla `/conflictos-interes` y componentes reutilizables de declaración irreversible, detalle bajo demanda y asignación de Autoridad Delegada para Conflictos de Interés (`RF-39`: HU 39.1 y HU 39.2), conectados 1:1 con `ConflictosInteresController` en `ms-postulaciones`, 100 % PBAC (`evaluaciones:calificar`, `comites:gestionar`, `conflictos_interes:gestionar`), con integración aditiva en `middleware.ts`, `evaluacion-subnav.tsx` y `topbar.tsx`, carga *best-effort* de convocatorias y usuarios internos (`ms-plt`), y manejo explícito de errores RFC 7807 en español ubicuo.

### Modified Capabilities
- `frontend/gestion-evaluaciones`: Extender `/evaluaciones` para incorporar la declaración irreversible de conflicto de interés del evaluador desde **Mis Asignaciones** y `CalificacionDrawer` (`rolDeclarante: "EVALUADOR"`), el refresco automático de ambas bandejas tras declarar, la consulta bajo demanda **"Ver conflicto"** en filas `REASIGNADA_POR_CONFLICTO`, la acción contextual **"Declarar conflicto"** (`rolDeclarante: "COORDINADOR"`) en el bloque de Supervisión, y la actualización de la prioridad de entrada en `Topbar` (`/rubricas` → `/comites` → `/evaluaciones` → `/conflictos-interes`).

## Impact

- **Nuevos archivos en `frontend/src/`:**
  - `lib/api/ms-pos/conflictos-interes.service.ts`
  - `app/(dashboard)/conflictos-interes/page.tsx`
  - `components/conflictos-interes/conflictos-utils.ts`
  - `components/conflictos-interes/declarar-conflicto-modal.tsx`
  - `components/conflictos-interes/detalle-conflicto-drawer.tsx`
  - `components/conflictos-interes/asignar-delegacion-modal.tsx`
  - `components/conflictos-interes/conflictos-interes-view.tsx`
- **Archivos existentes modificados de forma aditiva en `frontend/src/`:**
  - `lib/api/ms-pos/types.ts`
  - `lib/api/problem-details.ts`
  - `middleware.ts`
  - `components/evaluacion/evaluacion-subnav.tsx`
  - `components/layout/topbar.tsx`
  - `components/evaluaciones/evaluaciones-view.tsx`
  - `components/evaluaciones/calificacion-drawer.tsx`
  - `components/evaluaciones/supervision-evaluaciones-panel.tsx`
- **Sin impacto / Aislamiento estricto garantizado:** cero cambios en `Apps/services/`, `package.json`, `package-lock.json`, `compose.yaml`, `deploy/keycloak/`, `.env.local`, ni en módulos de otros integrantes dentro de `frontend/`.
