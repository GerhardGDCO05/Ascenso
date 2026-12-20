# Design

## Context

El directorio `frontend/` actual contiene un scaffold mínimo de React 19 + Vite 8 + `oxlint` sin TypeScript, sin Tailwind CSS, sin enrutamiento y sin integración con Keycloak ni `ms-prg`. Por otro lado:

- `deploy/keycloak/ascenso-realm.json` define el realm `ascenso` con 9 roles base (6 internos compuestos con `EXIGE_2FA`), el catálogo de permisos en el cliente `ascenso-permissions`, el client scope `ascenso-permissions` (que emite el claim `permissions` **únicamente en el `access_token`**, con `id.token.claim = "false"` y `userinfo.token.claim = "false"`), y los clientes `ms-bec`, `ms-bec-internal` y `ascenso-permissions`. No existe aún un cliente web para `http://localhost:3000`.
- `Apps/services/ms-prg/Ascenso.Programas.Api` escucha en `http://localhost:5121` en desarrollo (`launchSettings.json`), expone `/api/v1/programas`, `/api/v1/donantes`, `/api/v1/universidades` y `/api/v1/convocatorias`, permite actualmente solo `http://localhost:5173` en `Cors:AllowedOrigins`, y serializa errores como `ProblemDetails` / `ValidationProblemDetails` con extensión `codigo` (`ManejadorExcepcionesDominio.cs` y `ManejadorResultadoAutorizacionConvocatorias.cs`, donde `403` PBAC retorna `codigo: "PERMISO_DENEGADO"`).
- `compose.yaml` actualmente define la infraestructura de `ascenso-ms-becas` (`postgres` en `5433`, `rabbitmq` en `5673`/`15673`, `dev-stubs` en `8082`, `keycloak` en `8080`, y `api` bajo `profiles: ["api"]` en `8081`).
- `.github/workflows/ci-cd.yml` descubre soluciones `.sln`/`.slnx` bajo `Apps/services/` y no toca `frontend/`.
- En `MS-PRG`, los contratos reales exigen:
  - `RF-13` (`donantes/spec.md`): `urlComprobanteFirebase` obligatoria bajo `/donantes/{donanteId}/aportes/{uuid}.pdf` (se permitirá también validación parametrizada para imágenes si el caso lo habilita, conservando `.pdf` como formato principal validado).
  - `RF-14` (`universidades/spec.md`): `urlDocumentoPdfFirebase` obligatoria con extensión `.pdf`.

## Goals / Non-Goals

**Goals:**
- Migrar `frontend/` a **Next.js (App Router) + React 19 + TypeScript estricto + Tailwind CSS** con scripts `dev`, `build`, `lint` y `typecheck`.
- Implementar autenticación OIDC BFF segura contra Keycloak (`ascenso-realm.json`) con lectura de `roles` y `permissions` desde el `access_token`, soporte nativo de 2FA/TOTP (`EXIGE_2FA`) y logout federado.
- Centralizar el consumo HTTP hacia `ms-prg` (extensible a `ms-becas`, `ms-postulaciones`, `ms-plt` y `ms-aud`) con proxy BFF, variables de entorno documentadas en `.env.example` y parseo uniforme de `ProblemDetails`.
- Encapsular Firebase Storage con validación previa de tipo MIME y tamaño, devolviendo URIs inmutables para `RF-13` y `RF-14`.
- Proveer shell base (`Sidebar`, `Header`, `AuthGuard`) y rutas placeholder para `FR-11`..`FR-14`, más una estrategia de entorno local en `compose.yaml` sin romper `ms-becas`.

**Non-Goals:**
- Construir las pantallas definitivas de Google Stitch ni los formularios CRUD de `FR-11`..`FR-14`.
- Agregar usuarios de prueba o secretos en `deploy/keycloak/ascenso-realm.json`.
- Agregar credenciales reales de Firebase en el repositorio.
- Modificar el dominio, aplicación o pipelines `.NET` existentes.

## Decisions

### 1. Estructura de carpetas y dependencias clave en `frontend/`

**Estructura propuesta:**

```text
frontend/
├── .env.example
├── eslint.config.mjs
├── next.config.ts
├── package.json
├── package-lock.json
├── postcss.config.mjs
├── tsconfig.json
└── src/
    ├── auth.ts                                      # Configuración Auth.js v5 (Keycloak BFF + PKCE)
    ├── middleware.ts                                # Protección opcional/redirección para rutas privadas
    ├── app/
    │   ├── layout.tsx                               # RootLayout + fuente + SessionProvider
    │   ├── globals.css                              # Directivas Tailwind CSS v4
    │   ├── page.tsx                                 # Redirección o dashboard inicial
    │   ├── login/
    │   │   └── page.tsx                             # Acceso/disparo de inicio de sesión con Keycloak
    │   ├── api/
    │   │   ├── auth/[...nextauth]/route.ts          # Handlers GET/POST de Auth.js
    │   │   └── proxy/[service]/[...path]/route.ts   # Proxy BFF autenticado hacia microservicios
    │   └── (dashboard)/
    │       ├── layout.tsx                           # Shell con AuthGuard + Sidebar + Header
    │       ├── programas/page.tsx                   # Placeholder FR-11
    │       ├── presupuesto/page.tsx                 # Placeholder FR-12
    │       ├── donantes/page.tsx                    # Placeholder FR-13
    │       └── universidades/page.tsx               # Placeholder FR-14
    ├── components/
    │   ├── auth/
    │   │   ├── auth-guard.tsx                       # Bloqueo/redirección si no hay sesión válida
    │   │   └── permission-gate.tsx                  # Render condicional PBAC (permiso requerido)
    │   └── layout/
    │       ├── sidebar.tsx                          # Navegación colapsable FR-11..FR-14
    │       └── header.tsx                           # Identidad del usuario + logout federado
    └── lib/
        ├── auth/
        │   ├── permissions.ts                       # Helpers PBAC (tienePermiso, tieneAlgunPermiso)
        │   ├── token.ts                             # Decodificación segura de claims del access_token
        │   └── logout.ts                            # Construcción de RP-Initiated Logout URL
        ├── api/
        │   ├── config.ts                            # Mapa de servicios (prg, becas, postulaciones, plt, aud)
        │   ├── problem-details.ts                   # Tipo ProblemDetails y clase ApiProblemError
        │   └── client.ts                            # Fetch wrapper tipado con timeout y parseo uniforme
        └── storage/
            ├── types.ts                             # StorageAdapter, perfil de carga y resultado
            ├── validation.ts                        # Validación previa MIME, vacío y tamaño máx. (10 MB)
            ├── paths.ts                             # Rutas canónicas RF-13 (/donantes/...) y RF-14 (/universidades/...)
            └── firebase-storage.adapter.ts          # Implementación modular Firebase v11+ (lazy init)
```

**Dependencias clave:**
- **Producción:** `next` (App Router, última estable compatible con React 19), `react` (`^19`), `react-dom` (`^19`), `next-auth` (Auth.js v5 / `beta`), `firebase` (SDK modular v11+, importando únicamente `firebase/app` y `firebase/storage`), `lucide-react` (iconos ligeros para el shell).
- **Desarrollo:** `typescript`, `@types/node`, `@types/react`, `@types/react-dom`, `tailwindcss` (`^4`), `@tailwindcss/postcss`, `eslint`, `eslint-config-next`.
- **Scripts en `package.json`:** `dev` (`next dev`), `build` (`next build`), `start` (`next start`), `lint` (`eslint .`), `typecheck` (`tsc --noEmit`).

**Alternativas consideradas:**
- *Mantener Vite + React Router:* descartado por incumplir la decisión arquitectónica obligatoria del proyecto y carecer de capa BFF nativa para ocultar tokens y evitar CORS.
- *Conservar `oxlint` únicamente:* se migra a `eslint` + `eslint-config-next` porque cubre reglas específicas de Next.js App Router, hooks y Core Web Vitals integradas con CI.

---

### 2. Autenticación OIDC con Keycloak (`next-auth` v5 BFF + cliente `ascenso-web`)

- **Librería elegida:** `next-auth` (Auth.js v5) con el proveedor `Keycloak` operando en modo **BFF (Backend-for-Frontend)**. Las sesiones y tokens residen en cookies `HttpOnly`, `SameSite=Lax` y cifradas con `AUTH_SECRET`, nunca en `localStorage` ni `sessionStorage`.
- **Flujo OIDC:** Authorization Code + PKCE (`checks: ["pkce", "state"]`) y `token_endpoint_auth_method: "none"` (cliente público). El desafío **2FA/TOTP** para roles internos con `EXIGE_2FA` ocurre completamente en la UI de Keycloak; el frontend no recolecta códigos OTP.
- **Cliente en `deploy/keycloak/ascenso-realm.json`:** Se decide **agregar un cliente público dedicado `ascenso-web`** en lugar de reutilizar `ms-bec`:
  - `publicClient: true`, `standardFlowEnabled: true`, `directAccessGrantsEnabled: false`, `serviceAccountsEnabled: false`.
  - `attributes: { "pkce.code.challenge.method": "S256", "post.logout.redirect.uris": "http://localhost:3000/*" }`.
  - `redirectUris: ["http://localhost:3000/*"]`, `webOrigins: ["http://localhost:3000"]`.
  - `defaultClientScopes: ["ascenso-permissions"]`.
  - Protocol mappers alineados con `ms-bec`: `roles`, `postulante_id`, `programa_ids`, `amr`, `subject`, `audience-ascenso-api` y `audience-ms-bec`.
  - **Sin usuarios ni secretos hardcodeados** (cumple `docs/est_ndar_de_permisos_y_realm.md`).
  - *Nota de coordinación:* para desarrollo local de `MS-BEC`, `Apps/services/ms-becas/deploy/keycloak/ascenso-realm.json` es generado desde la fuente compartida; tras editar `deploy/keycloak/ascenso-realm.json`, debe regenerarse/sincronizarse el fixture local con su script correspondiente sin mezclar usuarios de prueba en la fuente compartida.
- **Extracción de `roles` y `permissions`:** Dado que en `ascenso-realm.json` el mapper `permissions` tiene `access.token.claim: "true"`, `id.token.claim: "false"` y `userinfo.token.claim: "false"`, el callback `jwt` de Auth.js decodifica el payload del `access_token` (JWT) para poblar `token.roles` y `token.permissions` (default `[]`). La sesión expuesta al cliente solo incluye datos de usuario, `roles`, `permissions` y estado de error de refresh —el `access_token` se mantiene server-side para el proxy BFF.
- **Cierre de sesión federado:** Endpoint/acción de logout que llama al `end_session_endpoint` de Keycloak con `id_token_hint` y `post_logout_redirect_uri=http://localhost:3000/login` tras limpiar la cookie local.

**Alternativa descartada:**
- *`oidc-client-ts` en cliente puro (SPA):* expone el `access_token` al JavaScript del navegador (mayor superficie XSS), complica SSR/App Router y obliga a gestionar CORS en todos los microservicios.

---

### 3. Capa HTTP tipada, proxy BFF hacia `ms-prg` y CORS

- **Proxy BFF (en lugar de `rewrites` simples en `next.config.ts`):**
  - Se implementa el Route Handler `src/app/api/proxy/[service]/[...path]/route.ts`.
  - Los `rewrites` estáticos de Next.js **no pueden** leer la sesión BFF ni inyectar dinámicamente `Authorization: Bearer <access_token>` desde una cookie cifrada. El Route Handler resuelve `service` contra una lista blanca cerrada (`prg`, `becas`, `postulaciones`, `plt`, `aud`), obtiene el `access_token` de la sesión del servidor, reenvía método, query string, headers permitidos y body hacia la URL server-side (`MS_PRG_API_URL`, etc.), y devuelve el status/body original.
  - Rechaza servicios desconocidos con `404` y nunca acepta URLs arbitrarias (prevención de SSRF).
- **Variables de entorno en `frontend/.env.example`:**
  - Auth/Keycloak: `AUTH_SECRET`, `AUTH_URL`, `AUTH_KEYCLOAK_ID=ascenso-web`, `AUTH_KEYCLOAK_ISSUER=http://localhost:8080/realms/ascenso`.
  - Microservicios: `MS_PRG_API_URL=http://localhost:5121`, `MS_BECAS_API_URL=http://localhost:8081`, `MS_POSTULACIONES_API_URL=`, `MS_PLT_API_URL=`, `MS_AUD_API_URL=`.
- **CORS en `ms-prg`:**
  - Se agrega `"http://localhost:3000"` a `Cors:AllowedOrigins` en `Apps/services/ms-prg/Ascenso.Programas.Api/appsettings.json`, conservando `"http://localhost:5173"` durante la transición. Aunque el flujo normal del navegador pasa por el proxy BFF (same-origin, sin CORS), habilitar `localhost:3000` evita bloqueos si se realizan llamadas directas de diagnóstico o desde herramientas locales.
- **Parseo uniforme de `ProblemDetails`:**
  - `ApiProblemError` extiende `Error` y normaliza: `status`, `title`, `detail`, `instance`, `codigo` y `errors?: Record<string, string[]>`.
  - Helpers semánticos para distinguir: `400` (validación con `errors`), `401` (sesión inválida/expirada), `403` con `codigo === "PERMISO_DENEGADO"` (`esPermisoDenegado`), `404`, `409` (conflictos de unicidad/estado), `412` (precondición/concurrencia) y `422` (regla de negocio como `CONVENIO_VENCIDO`).
  - Fallback defensivo si el cuerpo no es JSON válido (`502`, `503`, timeouts o errores de red).

---

### 4. Adaptador de Firebase Storage (`frontend/src/lib/storage/`)

- **Interfaz desacoplada:** `StorageAdapter` expone `subirDocumento(archivo, opciones)` y retorna `{ uri, ruta, nombreOriginal, tipoMime, tamanoBytes }`. Permite intercambiar Firebase por un mock o emulador en pruebas unitarias sin acoplar componentes al SDK.
- **Perfiles de validación previa (fail-fast antes de red):**
  - `comprobante-aporte` (`RF-13`): `application/pdf`, `image/png`, `image/jpeg`, `image/webp`; ruta `/donantes/{donanteId}/aportes/{uuid}.{ext}`; tamaño máximo `10 MB`. *(Nota: los specs actuales de `ms-prg/donantes` mencionan comprobantes PDF en los escenarios; el perfil admite imágenes según requerimiento del frontend, dejando al usuario/UI priorizar PDF cuando el contrato de backend lo exija estrictamente.)*
  - `convenio-universidad` (`RF-14`): estrictamente `application/pdf`; ruta `/universidades/{universidadId}/convenios/{uuid}.pdf`; tamaño máximo `10 MB`.
  - Rechazo inmediato de archivos con `size === 0` o tipo MIME fuera de la lista permitida.
- **Inicialización perezosa (lazy init):** `firebase/app` y `firebase/storage` solo se inicializan al invocar una carga, de modo que la aplicación arranca y compila correctamente aunque las variables `NEXT_PUBLIC_FIREBASE_*` estén vacías en desarrollo local.
- **Variables en `frontend/.env.example` (vacías, sin credenciales reales):**
  - `NEXT_PUBLIC_FIREBASE_API_KEY`
  - `NEXT_PUBLIC_FIREBASE_AUTH_DOMAIN`
  - `NEXT_PUBLIC_FIREBASE_PROJECT_ID`
  - `NEXT_PUBLIC_FIREBASE_STORAGE_BUCKET`
  - `NEXT_PUBLIC_FIREBASE_APP_ID`
  - `NEXT_PUBLIC_STORAGE_MAX_BYTES=10485760`

---

### 5. Entorno local end-to-end (`compose.yaml` y `ms-prg`)

- **Preservación de `ms-becas`:** No se alteran los servicios base actuales (`postgres:5433`, `rabbitmq:5673`, `dev-stubs:8082`, `keycloak:8080`) ni el perfil `profiles: ["api"]` de `ms-becas` (`8081`).
- **Nuevo perfil opt-in `profiles: ["ms-prg"]` en `compose.yaml`:**
  - `postgres-prg`: imagen `postgres:17-alpine`, puerto `127.0.0.1:5434:5432`, base `ascenso_programas`, volumen dedicado `prg-postgres-data` (respeta el aislamiento de BD por microservicio DDD y evita colisionar con `becas-postgres-data`).
  - `ms-prg`: build desde `Apps/services/ms-prg/Dockerfile` (multi-stage .NET 10), puerto `127.0.0.1:8083:8080`, `ConnectionStrings__Programas` apuntando a `postgres-prg:5432`, `Keycloak__Authority=http://keycloak:8080/realms/ascenso`, `Keycloak__RequireHttpsMetadata=false`, `Cors__AllowedOrigins__0=http://localhost:3000`, `depends_on` saludable de `postgres-prg` y `keycloak`.
- **Modos de trabajo soportados:**
  1. **Modo híbrido recomendado (iteración rápida):** levantar solo infraestructura (`docker compose --profile ms-prg up -d postgres-prg keycloak rabbitmq`), ejecutar `dotnet run --project Apps/services/ms-prg/Ascenso.Programas.Api` en `http://localhost:5121` (actualizando `ConnectionStrings:Programas` a puerto `5434`) y `npm run dev` en `frontend/` (`http://localhost:3000`).
  2. **Modo full-container:** `docker compose --profile ms-prg up -d --build`, apuntando `MS_PRG_API_URL=http://localhost:8083` en `frontend/.env.local`.

## Risks / Trade-offs

- **Divergencia de `Issuer` entre Docker y host en Keycloak:** Dentro de Docker, `ms-prg` alcanza Keycloak por `http://keycloak:8080/realms/ascenso`, mientras que el navegador y `frontend` usan `http://localhost:8080/realms/ascenso`. **Mitigación:** Configurar `KC_HOSTNAME`/validación de issuer explícita o usar el modo híbrido en desarrollo local (`http://localhost:8080`) para evitar rechazos `401` por mismatch de `iss`.
- **Refresh de tokens expirados en sesiones largas:** Sin rotación automática de `refresh_token`, el `access_token` expira y `ms-prg` devuelve `401`. **Mitigación:** Implementar refresco en el callback `jwt` de Auth.js y marcar un error de sesión (`RefreshAccessTokenError`) para forzar re-autenticación limpia en `AuthGuard`.
- **Desalineación temporal entre `deploy/keycloak/ascenso-realm.json` y el fixture local de `ms-becas`:** El `compose.yaml` monta `./Apps/services/ms-becas/deploy/keycloak`, no `./deploy/keycloak`. **Mitigación:** Documentar explícitamente en `tasks.md` la validación o sincronización del cliente `ascenso-web` al levantar Keycloak local.
- **Compatibilidad de `RF-13` con imágenes vs PDF:** El escenario existente de `ms-prg/donantes` menciona extensión `.pdf` y ruta `/donantes/{donanteId}/aportes/{uuid}.pdf`. **Mitigación:** El adaptador construye la ruta canónica y preserva la extensión real, documentando claramente en el contrato de `validation.ts` qué formatos acepta cada perfil para alinear con cualquier validación futura en `ms-prg`.
- **Dependencia de `next-auth` v5:** La versión v5 puede publicarse bajo tag `beta` en npm. **Mitigación:** Fijar versión exacta verificada durante `apply` y probar `npm run typecheck && npm run build` con React 19 + Next.js.
