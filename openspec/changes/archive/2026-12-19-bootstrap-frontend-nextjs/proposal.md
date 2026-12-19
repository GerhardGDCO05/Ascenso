# Proposal

## Why

El directorio `frontend/` contiene actualmente un scaffold vacío de React + Vite (`vite.config.js`, `src/App.jsx`, `oxlint`), lo cual incumple la decisión arquitectónica del proyecto de construir la interfaz web con **Next.js (App Router) + React 19 + TypeScript + Tailwind CSS**. Al mismo tiempo, `MS-PRG` ya cuenta con RF-02, RF-03 (HU 3.1), RF-11, RF-12, RF-13, RF-14 y los contratos internos `/internal/v1/...` implementados (verificados en `openspec/roadmaps/por_integrante.md` y `openspec/roadmaps/por_microservicio.md`), por lo que se necesita establecer la base técnica del frontend —autenticación OIDC con Keycloak, capa HTTP tipada con manejo uniforme de `ProblemDetails`, adaptador de Firebase Storage y shell base— antes de montar las pantallas de Google Stitch en el siguiente cambio.

## What Changes

- **BREAKING** Reemplazo completo del scaffold vacío de React + Vite en `frontend/` por **Next.js (App Router) + React 19 + TypeScript estricto + Tailwind CSS**, eliminando `vite.config.js`, `index.html` y archivos `.jsx`/`.css` residuales. Se exponen scripts estándar `dev`, `build`, `lint` y `typecheck` compatibles con CI (sin afectar `.github/workflows/ci-cd.yml`, que descubre soluciones `.sln`/`.slnx` bajo `Apps/services/`).
- Integración de autenticación OIDC contra `deploy/keycloak/ascenso-realm.json` (flujo Authorization Code + PKCE S256 con `next-auth` / Auth.js v5 en modo BFF), con soporte para sesión, inyección de token Bearer en llamadas al backend, lectura de claims `roles` y `permissions` para autorización PBAC, compatibilidad nativa con 2FA/TOTP (`EXIGE_2FA`) y cierre de sesión federado. Se agrega el cliente público `ascenso-web` a `deploy/keycloak/ascenso-realm.json` **sin usuarios ni secretos hardcodeados**.
- Capa HTTP tipada en `frontend/src/lib/api/` con proxy BFF configurable por entorno (`.env.example`) apuntando a `ms-prg` y extensible a `ms-becas`, `ms-postulaciones`, `ms-plt` y `ms-aud`, parseo uniforme de `ProblemDetails` RFC 7807 (`400`, `401`, `403 PERMISO_DENEGADO`, `404`, `409`, `412`, `422`) y actualización de `Cors:AllowedOrigins` en `Apps/services/ms-prg/Ascenso.Programas.Api/appsettings.json` para incluir `http://localhost:3000`.
- Adaptador encapsulado de Firebase Storage en `frontend/src/lib/storage/` para subir PDFs e imágenes validando tipo MIME y tamaño antes de la carga, retornando la URI inmutable requerida por RF-13 (`UrlComprobanteFirebase`) y RF-14 (`UrlDocumentoPdfFirebase`), con variables en `frontend/.env.example` sin credenciales reales.
- Shell base limpio (`Sidebar`, `Header` y `AuthGuard`) con rutas placeholder para Programas (FR-11), Presupuesto (FR-12), Donantes (FR-13) y Universidades (FR-14), listo para incorporar las pantallas de Google Stitch en el siguiente cambio.
- Estrategia de entorno local en `compose.yaml` bajo un nuevo perfil opt-in `ms-prg` (sin modificar ni romper el perfil `api` de `ms-becas` ni la infraestructura compartida de Postgres, RabbitMQ y Keycloak).

### Fuera de alcance

- Diseño e implementación de las pantallas finales de Google Stitch.
- Flujos CRUD completos de FR-11, FR-12, FR-13 y FR-14.
- Creación de usuarios de prueba o secretos en `deploy/keycloak/ascenso-realm.json`.
- Inclusión de credenciales reales de Firebase en el repositorio.
- Modificación de pipelines .NET existentes en `.github/workflows/ci-cd.yml`.
- Modificación de capas de dominio o aplicación de los microservicios backend (se respeta íntegramente la Arquitectura Hexagonal de Ascenso).

### Nota de trazabilidad

- Se leyeron `openspec/roadmaps/por_integrante.md` y `openspec/roadmaps/por_microservicio.md` antes de elaborar esta propuesta.
- Se conserva el nombre de cambio `bootstrap-frontend-nextjs` solicitado explícitamente por el usuario para esta fase técnica transversal de frontend.

## Capabilities

### New Capabilities

- `frontend/bootstrap-nextjs`: Scaffold base en Next.js (App Router) + React 19 + TypeScript + Tailwind CSS, scripts de verificación estándar y shell de navegación protegido con rutas placeholder para Programas, Presupuesto, Donantes y Universidades.
- `frontend/autenticacion-oidc`: Autenticación OIDC (Authorization Code + PKCE S256) contra el realm `ascenso` de Keycloak en modo BFF, lectura de claims `roles` y `permissions` para PBAC, compatibilidad con 2FA/TOTP y cierre de sesión federado.
- `frontend/cliente-api-http`: Cliente HTTP tipado con proxy BFF multi-microservicio (`ms-prg`, extensible a `ms-becas`, `ms-postulaciones`, `ms-plt` y `ms-aud`) y parseo uniforme de respuestas `ProblemDetails` del backend.
- `frontend/almacenamiento-firebase`: Adaptador encapsulado para carga de comprobantes y convenios en Firebase Storage con validación previa de tipo MIME y tamaño, retornando URIs inmutables para RF-13 y RF-14.

### Modified Capabilities

<!-- Ninguna capacidad existente en openspec/specs/ cambia sus requisitos funcionales de negocio. -->

## Impact

- **`frontend/`**: Reemplazo del scaffold Vite por Next.js App Router (`package.json`, `tsconfig.json`, `next.config.ts`, `postcss.config.mjs`, `eslint.config.mjs`, `.env.example`, `src/app/`, `src/components/`, `src/lib/`).
- **`deploy/keycloak/ascenso-realm.json`**: Incorporación del cliente público `ascenso-web` (`redirectUris` y `webOrigins` para `http://localhost:3000`, `defaultClientScopes: ["ascenso-permissions"]` y protocol mappers consistentes con `ms-bec`), sin usuarios ni secretos.
- **`Apps/services/ms-prg/Ascenso.Programas.Api/appsettings.json`**: Incorporación de `"http://localhost:3000"` en `Cors:AllowedOrigins` (conservando `"http://localhost:5173"` durante la transición).
- **`compose.yaml` y `Apps/services/ms-prg/Dockerfile`**: Nuevo perfil opt-in `ms-prg` con `postgres-prg` aislado y contenedor `ms-prg`, preservando intactos los servicios actuales de `ms-becas`.
- **CI/CD (`.github/workflows/ci-cd.yml`)**: Sin cambios requeridos ni riesgo de regresión; el pipeline continúa descubriendo exclusivamente soluciones `.sln`/`.slnx` bajo `Apps/services/`.
