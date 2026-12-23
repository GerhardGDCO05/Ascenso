# Ascenso Frontend (Next.js App Router)

Portal web institucional de Ascenso construido con **Next.js (App Router) + React 19 + TypeScript estricto + Tailwind CSS v4**, autenticación **OIDC BFF con Keycloak (Auth.js v5 + PKCE S256)**, cliente HTTP tipado con proxy BFF y adaptador encapsulado de **Firebase Storage**.

## Requisitos previos

- Node.js 20+ (probado con Node 24)
- Docker Desktop (para levantar Postgres, Keycloak y RabbitMQ localmente)
- .NET 10 SDK (solo si ejecutas `ms-prg` en modo híbrido con `dotnet run`)

## Configuración inicial

1. Copia el archivo de variables de entorno:
   ```powershell
   Copy-Item .env.example .env.local
   ```
2. Genera `AUTH_SECRET` y asígnalo en `.env.local`:
   ```powershell
   npx auth secret
   ```
3. Instala las dependencias:
   ```powershell
   npm install
   ```

## Scripts disponibles

| Script | Descripción |
| --- | --- |
| `npm run dev` | Inicia el servidor de desarrollo en `http://localhost:3000` |
| `npm run build` | Compila la aplicación para producción |
| `npm run start` | Ejecuta el build de producción |
| `npm run lint` | Ejecuta ESLint (`eslint-config-next`) |
| `npm run typecheck` | Verifica tipos con `tsc --noEmit` |

## Entorno local end-to-end con `MS-PRG`

### Modo híbrido recomendado (iteración rápida)

1. Desde la raíz del repositorio, levanta la infraestructura sin afectar el perfil `api` de `ms-becas`:
   ```powershell
   docker compose --profile ms-prg up -d postgres-prg keycloak rabbitmq
   ```
2. Ejecuta `ms-prg` localmente en `http://localhost:5121` apuntando a `postgres-prg` (`localhost:5434`):
   ```powershell
   dotnet run --project Apps/services/ms-prg/Ascenso.Programas.Api
   ```
3. En `frontend/.env.local`, mantén `MS_PRG_API_URL=http://localhost:5121`, `MS_POSTULACIONES_API_URL=http://localhost:5001` y `MS_PLT_API_URL=http://localhost:5000` (según los microservicios que ejecutes localmente) y ejecuta:
   ```powershell
   npm run dev
   ```

### Modo full-container

1. Levanta todo el stack de `ms-prg` junto a Keycloak:
   ```powershell
   docker compose --profile ms-prg up -d --build
   ```
2. Cambia `MS_PRG_API_URL=http://localhost:8083` en `frontend/.env.local` y ejecuta `npm run dev`.
3. Para MS-AUD (auditoría, historial y reportes) usa el perfil `ms-aud`: `docker compose --profile ms-aud up -d --build`. La API queda en `http://localhost:8084` (`MS_AUD_API_URL`) y aplica sus migraciones al arrancar.

> **Nota sobre `ascenso-realm.json`:** La fuente compartida es `deploy/keycloak/ascenso-realm.json` (sin usuarios ni secretos). Para pruebas locales con `compose.yaml`, el cliente público `ascenso-web` también está sincronizado en `Apps/services/ms-becas/deploy/keycloak/ascenso-realm.json`.
