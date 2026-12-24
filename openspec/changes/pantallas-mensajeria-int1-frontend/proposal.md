# Propuesta: Fase 5 Frontend — Mensajería Contextual en Tiempo Real (`pantallas-mensajeria-int1-frontend`)

## Qué y por qué
Completar la **Fase 5** del roadmap `openspec/roadmaps/frontend_integrante_1.md` habilitando la pantalla `/consultas` para la mensajería contextual en tiempo real entre postulantes/becarios y el equipo de la Fundación (**RF-32.1** y **RF-32.2** en `MS-PLT`).

El backend `MS-PLT` ya expone la API REST (`ConsultasController` y `ConsultasEquipoController`) y el hub en tiempo real (`ConsultasHub` en `/hubs/consultas`). Esta propuesta conecta ambos modos de operación desde Next.js 15 respetando la arquitectura BFF, la autorización PBAC, la humanización de errores y el lenguaje ubicuo del proyecto (sin UUIDs manuales ni jerga técnica visible).

## Qué agrega
- **Dependencia de tiempo real:** incorporación de `@microsoft/signalr` en `frontend/` para conexión WebSocket con reconexión automática.
- **Token BFF para tiempo real:** Route Handler server-side `GET /api/realtime/token` en `frontend/src/app/api/realtime/token/route.ts` que obtiene el `accessToken` de la sesión autenticada mediante `getToken()` (sin exponer secretos al cliente).
- **Configuración de entorno y CORS de desarrollo:** variable `NEXT_PUBLIC_MS_PLT_HUB_URL` documentada en `frontend/.env.example` y configuración de `Cors:AllowedOrigins: ["http://localhost:3000"]` únicamente en `Apps/services/ms-plt/Ascenso.Plataforma.Api/appsettings.Development.json`.
- **Capa API y cliente SignalR tipados:** servicios y tipos en `frontend/src/lib/api/ms-plt/consultas.service.ts` y utilitario de conexión reutilizable fieles 1:1 a los DTOs y eventos de `MS-PLT`, más códigos de error humanizados en `frontend/src/lib/api/problem-details.ts`.
- **Pantalla `/consultas` (bandeja + conversación en tiempo real):**
  - **Modo Postulante / Becario:** bandeja filtrable por estado y tipo, modal **Nueva consulta** seleccionando la postulación o beca por nombre/código legible (sin UUIDs), envío en tiempo real (transición `Respondida` → `Abierta`), reconexión automática con sincronización REST y banner superior de solo lectura si está `Cerrada`.
  - **Modo Equipo de la Fundación:** bandeja filtrable por estado, tipo y programa (por nombre desde catálogo `MS-PRG`), enlace contextual al expediente (`/postulaciones/[id]` o `/becas/[id]`), respuesta en vivo con control de concurrencia (`versionEsperada` / `409 Conflict`), modal de confirmación **Cerrar consulta** con nota interna opcional y visualización de la nota interna al quedar cerrada.
- **Navegación PBAC y acceso contextual:**
  - Ítem **Consultas** en `Topbar` para el Portal del Postulante y para el Equipo (filtrado por `mensajeria:atender_postulaciones` o `mensajeria:atender_becas`).
  - Protección de `/consultas` en `frontend/src/middleware.ts`.
  - Acceso rápido *"Consultar sobre esta postulación"* en `/mis-postulaciones/[id]` que abre `/consultas?nueva=1&tipo=POSTULACION&referenciaId=<id>` con el expediente preseleccionado.

## Límites y fuera de alcance
- **Fuera de alcance:**
  - Carga de archivos adjuntos dentro del chat (el PRD/dominio `MS-PLT` solo admite mensajes de texto de hasta 2.000 caracteres).
  - Modificaciones a contratos REST o métodos/eventos de `ConsultasHub` en `MS-PLT` (ya implementados y probados).
  - Modificaciones a `ascenso-realm.json` o `frontend` de otros módulos ajenos a Integrante 1.
- **Fronteras arquitectónicas:**
  - Todas las operaciones REST continúan pasando por `/api/proxy/{service}/...`.
  - La única comunicación directa desde el navegador hacia `MS-PLT` es el canal en tiempo real de `/hubs/consultas` autenticado mediante el token entregado por `GET /api/realtime/token` y habilitado explícitamente por CORS.
  - Se respetan los archivos de solo lectura locales y el `.gitignore` raíz local permanece fuera de control de cambios.

## Impacto
- `frontend/package.json` y `frontend/package-lock.json` (`@microsoft/signalr`).
- `frontend/.env.example`.
- `frontend/src/app/api/realtime/token/route.ts`.
- `frontend/src/lib/api/ms-plt/consultas.service.ts` (y tipos/helpers SignalR).
- `frontend/src/lib/api/problem-details.ts`.
- `frontend/src/components/consultas/*` y `frontend/src/app/(dashboard)/consultas/page.tsx`.
- `frontend/src/components/layout/topbar.tsx` y `frontend/src/middleware.ts`.
- `frontend/src/components/postulante/expediente-postulacion-view.tsx` (enlace rápido a `/consultas`).
- `Apps/services/ms-plt/Ascenso.Plataforma.Api/appsettings.Development.json` (`Cors:AllowedOrigins`).
