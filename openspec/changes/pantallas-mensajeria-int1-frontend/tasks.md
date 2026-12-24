# Tareas: `pantallas-mensajeria-int1-frontend` (Fase 5 — `RF-32.1` y `RF-32.2`)

## 1. Infraestructura SignalR, BFF y CORS
- [x] 1.1 Instalar `@microsoft/signalr` en `frontend/` y confirmar actualización limpia de `frontend/package.json` y `frontend/package-lock.json`.
- [x] 1.2 Crear el Route Handler BFF `frontend/src/app/api/realtime/token/route.ts` que entregue `{ accessToken }` desde `getToken()` con `Cache-Control: no-store` (y `401` si no hay sesión válida).
- [x] 1.3 Documentar `NEXT_PUBLIC_MS_PLT_HUB_URL` en `frontend/.env.example` (y configurar valor local en `frontend/.env.local` para pruebas en vivo).
- [x] 1.4 Habilitar `"Cors": { "AllowedOrigins": ["http://localhost:3000"] }` únicamente en `Apps/services/ms-plt/Ascenso.Plataforma.Api/appsettings.Development.json` sin alterar `appsettings.json`.

## 2. Capa API tipada, cliente en tiempo real y humanización de errores
- [x] 2.1 Extender `frontend/src/lib/api/ms-plt/types.ts` (o crear `consultas.types.ts`) con los DTOs 1:1 de `ConsultasController`, `ConsultasEquipoController` y `ConsultasHub`.
- [x] 2.2 Crear `frontend/src/lib/api/ms-plt/consultas.service.ts` usando el proxy BFF `/api/proxy/plt/...` para todas las operaciones REST (postulante/becario y equipo, incluyendo sincronización incremental).
- [x] 2.3 Crear helper cliente de conexión SignalR en `frontend/src/lib/realtime/consultas-hub.ts` con `accessTokenFactory`, reconexión automática, suscripción tipada a `MensajeRecibido` / `EstadoConsultaActualizado` y deduplicación por `id`.
- [x] 2.4 Agregar en `frontend/src/lib/api/problem-details.ts` los títulos y mensajes humanizados para los códigos de error de mensajería y conflictos de concurrencia.

## 3. Interfaz `/consultas` y navegación PBAC
- [x] 3.1 Crear `frontend/src/components/consultas/consultas-view.tsx` (bandeja filtrable paginada + panel de conversación en tiempo real con indicador de conexión, burbujas diferenciadas, banner superior de solo lectura cuando está `Cerrada` y respaldo REST).
- [x] 3.2 Crear `frontend/src/components/consultas/nueva-consulta-modal.tsx` (selección por nombre/código de postulaciones o becas reales sin UUIDs, validación `noValidate`, contadores de caracteres y preselección por query params).
- [x] 3.3 Crear `frontend/src/components/consultas/cerrar-consulta-modal.tsx` (confirmación explícita del cierre definitivo en solo lectura + nota interna opcional ≤ 500 caracteres visible solo para el equipo).
- [x] 3.4 Crear la página `frontend/src/app/(dashboard)/consultas/page.tsx` con detección automática de Modo Equipo vs Modo Postulante/Becario y aviso de acceso restringido humanizado para usuarios internos sin permisos de mensajería.
- [x] 3.5 Actualizar `frontend/src/components/layout/topbar.tsx` y `frontend/src/middleware.ts` para incluir y proteger `/consultas` respetando PBAC (`mensajeria:atender_postulaciones`, `mensajeria:atender_becas`, `POSTULANTE` y `BECARIO`).

## 4. Integración desde expediente y prueba en vivo
- [x] 4.1 Agregar enlace rápido *"Consultar sobre esta postulación"* en `frontend/src/components/postulante/expediente-postulacion-view.tsx` apuntando a `/consultas?nueva=1&tipo=POSTULACION&referenciaId=<id>`.
- [x] 4.2 Validar `npm run typecheck` y `npm run lint` sin errores ni warnings.
- [x] 4.3 Levantar el entorno local (`MS-PLT` + servicios requeridos + `next dev`) y probar en vivo ambos flujos (Modo Postulante/Becario y Modo Equipo, mensajería en tiempo real, reconexión, `Respondida -> Abierta`, cierre con nota interna y banner de solo lectura).

## 5. Auditoría, build limpio y cierre
- [x] 5.1 Ejecutar auditoría de lenguaje ubicuo, auditoría funcional UI ↔ Backend y búsqueda de llamadas directas prohibidas (`http://localhost:` en `frontend/src/`).
- [x] 5.2 Detener daemons locales (`next dev` y backends temporales) y ejecutar `npm run typecheck`, `npm run lint`, `npm run build` limpio y `openspec validate pantallas-mensajeria-int1-frontend --strict` (y build/tests de `MS-PLT` si aplica).
- [x] 5.3 Proponer título y descripción detallada del commit (excluyendo `.gitignore` raíz local), esperar confirmación del usuario, commitear, hacer push de `feature/frontend-mensajeria-int1` y entregar el enlace del PR hacia `develop`.
- [ ] 5.4 Tras merge a `develop`, marcar Fase 5 `[x]` en `openspec/roadmaps/frontend_integrante_1.md` y archivar el cambio OpenSpec.
