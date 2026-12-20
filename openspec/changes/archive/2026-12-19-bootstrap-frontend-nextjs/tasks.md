# Tasks

## 1. Migración de `frontend/` a Next.js + TypeScript + Tailwind CSS

- [x] 1.1 Eliminar el scaffold residual de React + Vite en `frontend/` (`vite.config.js`, `index.html`, `.oxlintrc.json`, `src/App.jsx`, `src/App.css`, `src/main.jsx`, `src/index.css`).
- [x] 1.2 Inicializar la estructura de Next.js (App Router) + React 19 + TypeScript estricto + Tailwind CSS v4 en `frontend/` (`package.json`, `tsconfig.json`, `next.config.ts`, `postcss.config.mjs`, `eslint.config.mjs`, `src/app/globals.css`, `src/app/layout.tsx`) instalando `next`, `react`, `react-dom`, `next-auth`, `firebase`, `lucide-react` y sus dependencias de desarrollo.
- [x] 1.3 Configurar los scripts estándar `dev`, `build`, `start`, `lint` (`eslint .`) y `typecheck` (`tsc --noEmit`) en `frontend/package.json` verificando que `.github/workflows/ci-cd.yml` siga sin afectarse.
- [x] 1.4 Crear `frontend/.env.example` documentando las variables de Keycloak/Auth (`AUTH_SECRET`, `AUTH_URL`, `AUTH_KEYCLOAK_ID`, `AUTH_KEYCLOAK_ISSUER`), microservicios (`MS_PRG_API_URL`, `MS_BECAS_API_URL`, `MS_POSTULACIONES_API_URL`, `MS_PLT_API_URL`, `MS_AUD_API_URL`) y Firebase Storage (`NEXT_PUBLIC_FIREBASE_*`, `NEXT_PUBLIC_STORAGE_MAX_BYTES`) sin credenciales reales ni secretos.

## 2. Autenticación OIDC con Keycloak y PBAC

- [x] 2.1 Agregar el cliente público `ascenso-web` en `deploy/keycloak/ascenso-realm.json` (`publicClient: true`, `standardFlowEnabled: true`, `directAccessGrantsEnabled: false`, PKCE S256, `redirectUris` y `webOrigins` para `http://localhost:3000`, `post.logout.redirect.uris`, `defaultClientScopes: ["ascenso-permissions"]` y protocol mappers consistentes con `ms-bec`), sin agregar usuarios ni secretos.
- [x] 2.2 Documentar y/o sincronizar el fixture local de Keycloak utilizado por `compose.yaml` (`Apps/services/ms-becas/deploy/keycloak/ascenso-realm.json`) para incorporar `ascenso-web` en pruebas locales sin mezclar usuarios en `deploy/keycloak/ascenso-realm.json`.
- [x] 2.3 Implementar `frontend/src/auth.ts`, `frontend/src/app/api/auth/[...nextauth]/route.ts` y `frontend/src/middleware.ts` con `next-auth` (Auth.js v5) usando proveedor Keycloak en modo BFF (PKCE S256, `token_endpoint_auth_method: "none"`, cookies `HttpOnly`, refresco de `access_token` y manejo de `RefreshAccessTokenError`).
- [x] 2.4 Implementar `frontend/src/lib/auth/token.ts`, `frontend/src/lib/auth/permissions.ts` y `frontend/src/lib/auth/logout.ts` para extraer `roles` y `permissions` desde el `access_token` JWT (normalizando `[]` si falta el claim), evaluar permisos PBAC y construir la URL de cierre de sesión federado (RP-Initiated Logout).
- [x] 2.5 Implementar `frontend/src/components/auth/auth-guard.tsx`, `frontend/src/components/auth/permission-gate.tsx` y `frontend/src/app/login/page.tsx` para bloquear rutas privadas sin sesión y habilitar renderizado condicional por permisos.

## 3. Capa HTTP tipada, proxy BFF, `ProblemDetails` y CORS en `ms-prg`

- [x] 3.1 Implementar `frontend/src/lib/api/config.ts` con el mapa cerrado de microservicios permitidos (`prg`, `becas`, `postulaciones`, `plt`, `aud`) resuelto desde variables de entorno del servidor.
- [x] 3.2 Implementar `frontend/src/lib/api/problem-details.ts` con el tipo RFC 7807 (`status`, `title`, `detail`, `instance`, `codigo`, `errors`), la clase `ApiProblemError` y helpers discriminadores para `400`, `401`, `403` (`PERMISO_DENEGADO`), `404`, `409`, `412` y `422`, con fallback seguro ante respuestas no JSON o errores de red.
- [x] 3.3 Implementar el proxy BFF `frontend/src/app/api/proxy/[service]/[...path]/route.ts` que valide el servicio contra la lista blanca, inyecte `Authorization: Bearer <access_token>` desde la sesión del servidor y reenvíe método, query string, headers permitidos y body sin exponer tokens al navegador.
- [x] 3.4 Implementar `frontend/src/lib/api/client.ts` con wrapper `fetch` tipado (soporte para `timeout` / `AbortSignal`, parseo uniforme de `ProblemDetails` y helpers `GET`/`POST`/`PUT`/`DELETE`).
- [x] 3.5 Agregar `"http://localhost:3000"` a `Cors:AllowedOrigins` en `Apps/services/ms-prg/Ascenso.Programas.Api/appsettings.json` (conservando `"http://localhost:5173"` durante la transición).

## 4. Adaptador encapsulado de Firebase Storage

- [x] 4.1 Implementar `frontend/src/lib/storage/types.ts`, `frontend/src/lib/storage/validation.ts` y `frontend/src/lib/storage/paths.ts` definiendo la interfaz `StorageAdapter`, validación previa (archivo no vacío, tipo MIME y tamaño máximo de `10 MB`) y generación de rutas canónicas para RF-13 (`/donantes/{donanteId}/aportes/{uuid}.{ext}`) y RF-14 (`/universidades/{universidadId}/convenios/{uuid}.pdf`).
- [x] 4.2 Implementar `frontend/src/lib/storage/firebase-storage.adapter.ts` usando SDK modular de Firebase (`firebase/app` y `firebase/storage`) con inicialización perezosa (lazy init), retorno de URI inmutable y error controlado si faltan variables `NEXT_PUBLIC_FIREBASE_*`.

## 5. Shell base y rutas placeholder

- [x] 5.1 Implementar `frontend/src/components/layout/sidebar.tsx` (navegación colapsable/responsiva hacia `/programas`, `/presupuesto`, `/donantes`, `/universidades`) y `frontend/src/components/layout/header.tsx` (datos básicos de usuario autenticado, indicador de roles/permisos y botón de cierre de sesión federado).
- [x] 5.2 Implementar `frontend/src/app/(dashboard)/layout.tsx` integrando `AuthGuard`, `Sidebar` y `Header`, y actualizar `frontend/src/app/page.tsx` para redirigir a `/programas`.
- [x] 5.3 Crear las rutas placeholder limpias bajo `frontend/src/app/(dashboard)/`: `programas/page.tsx` (FR-11), `presupuesto/page.tsx` (FR-12), `donantes/page.tsx` (FR-13) y `universidades/page.tsx` (FR-14), listas para montar las pantallas de Google Stitch.

## 6. Entorno local end-to-end y verificación final

- [x] 6.1 Crear `Apps/services/ms-prg/Dockerfile` (multi-stage .NET 10) y agregar el perfil opt-in `profiles: ["ms-prg"]` en `compose.yaml` con `postgres-prg` (`127.0.0.1:5434:5432`, volumen dedicado `prg-postgres-data`) y `ms-prg` (`127.0.0.1:8083:8080`), sin modificar ni romper los servicios actuales ni el perfil `api` de `ms-becas`.
- [x] 6.2 Actualizar `frontend/README.md` documentando el modo híbrido recomendado (`docker compose --profile ms-prg up -d postgres-prg keycloak rabbitmq` + `dotnet run` en `ms-prg` + `npm run dev` en `frontend`) y el modo full-container.
- [x] 6.3 Verificar en `frontend/` la ejecución exitosa de `npm run typecheck`, `npm run lint` y `npm run build`, así como `docker compose config` para confirmar que `compose.yaml` sigue válido para los perfiles `api` y `ms-prg`.
- [x] 6.4 Verificar la carga correcta de `deploy/keycloak/ascenso-realm.json` (JSON válido, cliente `ascenso-web` presente, cero usuarios y cero secretos) y comprobar las pruebas unitarias/validación de arranque local con Keycloak y `ms-prg`.
