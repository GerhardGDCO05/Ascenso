# Proposal

## Why

El portal web en `frontend/` ya cuenta con Next.js 15 (App Router), React 19, TypeScript estricto, Tailwind CSS v4, autenticación OIDC BFF con Keycloak (`next-auth` v5 + `ascenso-web`), proxy BFF multi-microservicio (`/api/proxy/postulaciones/...`) con parseo RFC 7807 (`ApiProblemError`) y las pantallas operativas de `MS-PRG`, mientras que el backend de `ms-postulaciones` ya expone todos los endpoints reales para **RF-07 (Rúbricas de Evaluación)** y **RF-06 (Comités Evaluadores, Asignaciones y Excepción de Evaluador Único)**. Sin embargo, el portal aún no ofrece pantallas operativas ni controles RBAC (`RoleGate`) para que `COORDINADOR_PROGRAMA`, `MIEMBRO_COMITE` y `DIRECCION` configuren rúbricas, conformen comités, asignen postulaciones en `EN_EVALUACION` o autoricen excepciones de evaluador único.

## What Changes

- **Navegación aditiva, rutas protegidas y autorización RBAC compartida (sin chocar con los módulos existentes de `MS-PRG`/`MS-BEC`):**
  - Agregar una única entrada al final de `NAV_ITEMS` en `frontend/src/components/layout/topbar.tsx`: **`Evaluación y Comité`** (`/rubricas`, resaltando también `/comites` como ruta activa del mismo dominio).
  - Crear la barra de sub-navegación horizontal compartida `frontend/src/components/evaluacion/evaluacion-subnav.tsx` para alternar entre **Rúbricas** (`/rubricas`) y **Comités y Asignaciones** (`/comites`), preparada para sumar en PRs posteriores Evaluaciones, Conflictos de Interés, Consolidación y Rankings.
  - Registrar `/rubricas` y `/comites` en `RUTAS_PROTEGIDAS` y `config.matcher` de `frontend/src/middleware.ts`.
  - Crear `frontend/src/components/auth/role-gate.tsx` basado en `tieneRol` (`COORDINADOR_PROGRAMA`, `DIRECCION`, `MIEMBRO_COMITE`) y añadir las etiquetas legibles de `DIRECCION` y `MIEMBRO_COMITE` en `ETIQUETAS_ROLES` dentro de `frontend/src/lib/auth/token.ts`.
- **Capa tipada de servicios para `MS-POS` (`frontend/src/lib/api/ms-pos/`):**
  - Definir `types.ts`, `rubricas.service.ts`, `comites.service.ts` y `asignaciones.service.ts` mapeados 1:1 contra los controladores, DTOs y enums reales de `Apps/services/ms-postulaciones/`, enrutando todas las llamadas por `@/lib/api/client` con la clave `"postulaciones"` (`/api/proxy/postulaciones/api/v1/...`), más lectura auxiliar de programas/convocatorias sin inventar endpoints.
- **Módulo RF-07 — Rúbricas de Evaluación (`/rubricas`):**
  - **HU 7.1:** Crear rúbrica de evaluación en estado `BORRADOR` (`POST /api/v1/rubricas`), consultar rúbrica por identificador con directorio reciente en memoria indexado por programa/convocatoria (`GET /api/v1/rubricas/{id}`), agregar/editar/eliminar criterios de evaluación (`POST`/`PUT`/`DELETE /api/v1/rubricas/{id}/criterios*`) con indicador en tiempo real de suma de pesos (`100.00%` y diferencia restante) y publicar rúbrica (`POST /api/v1/rubricas/{id}/publicar`) con confirmación explícita y manejo de `422 PESOS_INVALIDOS`.
  - **HU 7.2:** Modo de solo lectura automático cuando la rúbrica está `BLOQUEADA` (`soloLectura: true`), mostrando banner informativo con motivo (`INICIO_EVALUACION` / `PRIMERA_CALIFICACION`) y fecha de bloqueo, deshabilitando todas las mutaciones de criterios y publicación.
  - **HU 7.3:** Modal para clonar una rúbrica `PUBLICADA` o `BLOQUEADA` hacia otra convocatoria destino (con programa de beca destino y nombre opcionales) mediante `POST /api/v1/rubricas/{rubricaOrigenId}/clonar`, manejando `409 RUBRICA_DUPLICADA` y `422 RUBRICA_ORIGEN_NO_CLONABLE`.
- **Módulo RF-06 — Comités Evaluadores, Asignaciones y Excepción (`/comites`):**
  - **HU 6.1:** Crear comité evaluador con jefatura (`POST /api/v1/comites-evaluadores`), consultar comité por programa y convocatoria (`GET /api/v1/comites-evaluadores/programas/{programaBecaId}/convocatorias/{convocatoriaId}`) o por ID (`GET /api/v1/comites-evaluadores/{id}`), agregar miembros (`INTERNO`/`EXTERNO` vía `POST .../miembros`) y desvincular/desactivar miembros (`DELETE .../miembros/{miembroId}`) manejando `422 JEFATURA_NO_DESVINCULABLE` y `409 MIEMBRO_COMITE_DUPLICADO`.
  - **HU 6.2:** Consultar carga actual de evaluadores del comité (`GET /api/v1/asignaciones-evaluacion/comites/{comiteId}/carga`), consultar asignaciones vigentes por postulación (`GET /api/v1/asignaciones-evaluacion/postulaciones/{postulacionId}`) y asignar evaluadores en modo manual o automático balanceado (`POST /api/v1/asignaciones-evaluacion`) a postulaciones en `EN_EVALUACION`, desplegando errores de dominio RFC 7807 claros (`409 POSTULACION_NO_EN_EVALUACION`, `409 ASIGNACION_DUPLICADA`, `422 EVALUACIONES_INSUFICIENTES`, `422 EVALUADOR_CON_CONFLICTO_INTERES`, `422 EVALUADOR_NO_MIEMBRO_ACTIVO`).
  - **HU 6.3:** Panel y modal para autorizar **Excepción de Evaluador Único** (`POST /api/v1/asignaciones-evaluacion/postulaciones/{postulacionId}/excepcion-evaluador-unico`), restringido en UI a `DIRECCION` vía `RoleGate`, con justificación obligatoria (10–1000 caracteres) y manejo explícito de `403 CONFLICTO_INTERES_DECISOR`, `409 POSTULACION_NO_EN_EVALUACION`, `409 EXCEPCION_YA_AUTORIZADA` y `422 EXCEPCION_NO_APLICABLE`, más consulta del estado de excepción (`GET .../excepcion-evaluador-unico`) para habilitar la asignación de 1 solo evaluador.

### Fuera de alcance

- Modificaciones a controladores, DTOs, políticas de autorización, dominio o base de datos en `Apps/services/`, `compose.yaml` o `deploy/keycloak/`.
- Creación de endpoints ficticios para listados no expuestos por `ms-postulaciones` (listado de rúbricas, listado administrativo de postulaciones por convocatoria o directorio de usuarios evaluadores para coordinadores).
- Pantallas de `RF-08` (Evaluación Ciega), `RF-39` (Conflictos de Interés), `RF-09`/`RF-10` (Consolidación, Rankings, Casos Límite y Lista de Espera) y `RF-31` (Notificaciones del Comité), que se abordarán en cambios OpenSpec posteriores reutilizando `EvaluacionSubnav` y `RoleGate`.
- Modificación de los módulos de otros integrantes (`donantes/`, `universidades/`, `programas/`, `presupuesto/`, `becas/`).

## Capabilities

### New Capabilities

- `frontend/gestion-rubricas`: Gestión integral de Rúbricas de Evaluación en `/rubricas` (`RF-07`: HU 7.1, HU 7.2 y HU 7.3), incluyendo creación en borrador, consulta por identificador/directorio reciente de sesión, CRUD de criterios con indicador de suma de pesos en tiempo real (`100.00%`), publicación, vista de solo lectura ante estado `BLOQUEADA` y clonación a otra convocatoria.
- `frontend/gestion-comites`: Gestión de Comités Evaluadores, carga de evaluadores, asignaciones de evaluación y autorización de Excepción de Evaluador Único en `/comites` (`RF-06`: HU 6.1, HU 6.2 y HU 6.3), incluyendo control de acceso RBAC por rol (`COORDINADOR_PROGRAMA` y `DIRECCION`) y manejo de errores de dominio RFC 7807.

### Modified Capabilities

<!-- Sin cambios en requisitos de capabilities existentes; las adiciones en topbar.tsx, middleware.ts y token.ts son aditivas y no alteran los contratos especificados en frontend/bootstrap-nextjs. -->

## Impact

- **`frontend/src/components/layout/topbar.tsx`, `frontend/src/middleware.ts`, `frontend/src/lib/auth/token.ts`**: Cambios mínimos y estrictamente aditivos (un enlace `Evaluación y Comité` al final de `NAV_ITEMS`, rutas `/rubricas` y `/comites` protegidas y etiquetas de roles `DIRECCION` / `MIEMBRO_COMITE`).
- **`frontend/src/components/auth/role-gate.tsx` y `frontend/src/components/evaluacion/evaluacion-subnav.tsx`**: Componentes reutilizables para el bloque completo de Evaluación y Comité (este PR y los siguientes de RF-08, RF-39, RF-09, RF-10 y RF-31).
- **`frontend/src/lib/api/ms-pos/`**: Contratos TypeScript 1:1 y servicios tipados (`types.ts`, `rubricas.service.ts`, `comites.service.ts`, `asignaciones.service.ts`, `convocatorias.service.ts`) consumiendo el proxy BFF `"postulaciones"` (y soporte de lectura auxiliar de programas/convocatorias en `"prg"`).
- **`frontend/src/app/(dashboard)/rubricas/page.tsx`, `frontend/src/app/(dashboard)/comites/page.tsx`, `frontend/src/components/rubricas/` y `frontend/src/components/comites/`**: Nuevas rutas y vistas modulares sin tocar módulos existentes.
- **Backend / Infraestructura / CI**: Cero cambios en `Apps/`, `compose.yaml`, `deploy/keycloak/` ni `.github/workflows/`.
