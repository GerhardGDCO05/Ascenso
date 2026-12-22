# Proposal

## Why

El portal web en `frontend/` ya cuenta con Next.js 15 (App Router), React 19, TypeScript estricto, Tailwind CSS v4, autenticación OIDC BFF con Keycloak (`next-auth` v5 + `ascenso-web`), proxy BFF multi-microservicio (`/api/proxy/plt/...`) y las pantallas operativas de `MS-PRG`, `MS-BEC` y evaluación (`RF-06`/`RF-07`), mientras que `ms-plt` expone al 100% los endpoints reales para **RF-37 (Roles y Permisos RBAC + Usuarios Internos)** y **RF-38 (Calendario Académico Institucional y Activación Manual)**. Sin embargo, el portal aún carece de las interfaces gráficas administrativas y de la navegación filtrada por rol/permisos para que Dirección y operadores autorizados gestionen roles dinámicos, cuentas internas con alcance por programa/2FA y la secuencia de periodos académicos sin recurrir a llamadas HTTP manuales.

## What Changes

- **Base transversal de navegación, rutas protegidas, variables de entorno y etiquetas de rol (Fase 0):**
  - Documentar valores locales por defecto de `MS_PLT_API_URL` y `MS_POSTULACIONES_API_URL` en `frontend/.env.example` y `frontend/README.md` (sin incluir secretos reales).
  - Completar `ETIQUETAS_ROLES` en `frontend/src/lib/auth/token.ts` para los 9 roles base oficiales (`ADMIN_FINANCIERO`, `AUDITOR_INTERNO`, `AUDITOR_EXTERNO`, `ENLACE_UNIVERSIDAD`, `BECARIO`, además de los ya registrados).
  - Registrar `/administracion` (`/administracion/roles`, `/administracion/usuarios`, `/administracion/calendario`) en `RUTAS_PROTEGIDAS` y `config.matcher` de `frontend/src/middleware.ts`.
  - Extender `frontend/src/components/layout/topbar.tsx` de forma aditiva y consciente de permisos/rol: agregar la entrada **`Plataforma`** (`/administracion/calendario`, activa para `/administracion/*`) visible para usuarios internos, ocultando enlaces administrativos cuando la sesión pertenezca exclusivamente a `POSTULANTE` o `BECARIO` sin permisos administrativos (dejando lista la barra para las Fases 2–5 del roadmap `openspec/roadmaps/frontend_integrante_1.md`).
  - Crear la barra de sub-navegación horizontal `frontend/src/components/administracion/administracion-subnav.tsx` (siguiendo el patrón visual exacto de `EvaluacionSubnav` y `docs/design_system.md`) para alternar entre **Calendario Académico** (`/administracion/calendario`), **Roles y Permisos** (`/administracion/roles`) y **Usuarios Internos** (`/administracion/usuarios`).
- **Capa tipada de servicios 1:1 para `MS-PLT` (`frontend/src/lib/api/ms-plt/`):**
  - Definir `types.ts`, `roles.service.ts`, `usuarios-internos.service.ts` y `periodos-academicos.service.ts` mapeados exactamente contra los DTOs, requests y códigos en MAYÚSCULAS de `Apps/services/ms-plt/`, consumiendo `@/lib/api/client` con clave `"plt"` (`/api/proxy/plt/api/v1/...`), incluyendo la serialización numérica de `TipoUsuario` (`1 = INTERNO`, `2 = ENLACE_INSTITUCIONAL`) requerida por `RegistrarUsuarioInternoRequest` y la carga auxiliar de programas desde `ms-prg` para selectores de alcance.
- **Módulo RF-37.1 — Gestión Dinámica de Roles y Permisos (`/administracion/roles`):**
  - Listado de los 9 roles base protegidos (`esSistema: true`, inmutables en eliminación/código) y roles personalizados (`GET /api/v1/roles`) con KPIs resumen, detalle de matriz de permisos agrupados por `modulo` y resaltado de permisos sensibles (`esSensible: true` desde `GET /api/v1/permisos`), creación de rol personalizado (`POST /api/v1/roles`), edición de nombre/descripción/`exige2FA`/permisos con control optimista `versionEsperada` (`PUT /api/v1/roles/{rolId}`) y eliminación protegida de roles personalizados (`DELETE /api/v1/roles/{rolId}`), envuelto en `PermissionGate` (`roles:gestionar`).
- **Módulo RF-37.2 — Gestión de Usuarios Internos y Alcance (`/administracion/usuarios`):**
  - Tabla paginada y filtrable por estado (`PendienteActivacion`, `Activo`, `Inactivo`), rol y programa (`GET /api/v1/usuarios-internos`), modal de registro de usuario interno o enlace institucional (`POST /api/v1/usuarios-internos`) con selector múltiple de roles y selector condicional de programas cuando se asigna `COORDINADOR_PROGRAMA` o `MIEMBRO_COMITE`, drawer/modal de edición de asignaciones y 2FA con `versionEsperada` (`PUT /api/v1/usuarios-internos/{id}/asignaciones`), y acciones de desactivación con motivo opcional (`POST .../{id}/desactivar`) y reactivación (`POST .../{id}/activar`), envuelto en `PermissionGate` (`usuarios:asignar_roles`).
- **Módulo RF-38.1 y RF-38.2 — Calendario Académico y Activación Manual (`/administracion/calendario`):**
  - Vista de secuencia institucional ordenada por `ordenSecuencia` con filtro por estado (`PROGRAMADO`, `VIGENTE`, `FINALIZADO`), tarjeta destacada del periodo vigente (`GET /api/v1/periodos-academicos/actual`), banner de **alerta preventiva no bloqueante** alimentado por `GET /api/v1/periodos-academicos/estado-activacion` cuando un periodo `PROGRAMADO` alcanzó o superó su `fechaInicio`, modal de creación (`POST /api/v1/periodos-academicos`) aceptando solapamiento de fechas, modal de edición adaptativo según estado (`PROGRAMADO` editable completo; `VIGENTE` bloquea `codigo` y `ordenSecuencia` y exige `motivo` obligatorio para extender `fechaFin`; `FINALIZADO` solo lectura), eliminación física de periodos `PROGRAMADO` sin uso (`DELETE .../{id}` manejando `409 PERIODO_EN_USO`) y modal de **activación manual con doble confirmación explícita** (`POST .../{id}/activar` con `confirmacionExplicita: true`, `versionEntrante` y `versionSaliente`) restringido por `PermissionGate` (`calendario:activar_periodo`).

### Fuera de alcance

- Modificaciones a controladores, dominio, aplicación, infraestructura o migraciones de `Apps/services/`, `deploy/keycloak/` o `.github/workflows/`.
- Pantallas de las Fases 2 a 5 del roadmap `openspec/roadmaps/frontend_integrante_1.md` (Convocatorias `RF-02.1`/`RF-03.1`, Portal Postulante `RF-01`..`RF-05`, Revisión Documental `RF-03.4`/`RF-04` y Mensajería SignalR `RF-32`), que se ejecutarán en sus cambios OpenSpec dedicados.

## Capabilities

### New Capabilities
- `frontend/gestion-roles-rbac`: Interfaz administrativa en `/administracion/roles` para consultar el catálogo oficial de permisos atómicos y crear, editar (con matriz de permisos y concurrencia optimista) y eliminar roles personalizados protegiendo los 9 roles de sistema (`RF-37.1`).
- `frontend/gestion-usuarios-internos`: Interfaz administrativa en `/administracion/usuarios` para listar, filtrar, registrar, actualizar alcance por programa/roles/2FA, desactivar con revocación inmediata y reactivar usuarios internos y enlaces institucionales (`RF-37.2`).
- `frontend/gestion-calendario-academico`: Interfaz en `/administracion/calendario` para administrar la secuencia de periodos académicos (`PROGRAMADO`, `VIGENTE`, `FINALIZADO`), extender `fechaFin` del periodo vigente con motivo auditado, visualizar alertas preventivas y ejecutar la activación manual atómica con doble confirmación (`RF-38.1` y `RF-38.2`).

### Modified Capabilities
<!-- Sin cambios normativos sobre capabilities existentes; las extensiones en topbar.tsx, middleware.ts, token.ts y .env.example son aditivas y mantienen intactos los contratos de frontend/bootstrap-nextjs y frontend/autenticacion-oidc. -->

## Impact

- **`frontend/src/components/layout/topbar.tsx`, `frontend/src/middleware.ts`, `frontend/src/lib/auth/token.ts`, `frontend/.env.example`, `frontend/README.md`**: Integración aditiva de rutas `/administracion/*`, navegación filtrada por rol/permisos, etiquetas de los 9 roles base y variables `MS_PLT_API_URL` / `MS_POSTULACIONES_API_URL`.
- **`frontend/src/lib/api/ms-plt/`**: Nuevos contratos TypeScript 1:1 y clientes tipados (`types.ts`, `roles.service.ts`, `usuarios-internos.service.ts`, `periodos-academicos.service.ts`) sobre el proxy BFF `/api/proxy/plt/...`.
- **`frontend/src/components/administracion/` y `frontend/src/app/(dashboard)/administracion/`**: Barra `AdministracionSubnav` y vistas/modales modulares reutilizando `Badge`, `Modal`, `Drawer`, `KpiCard`, `Pagination`, `EmptyState`, `ProblemAlert`, `Skeleton` y `PermissionGate` bajo los tokens de `docs/design_system.md`.
- **Backend / CI**: Cero cambios en `Apps/services/`, `deploy/keycloak/` ni `.github/workflows/`.
