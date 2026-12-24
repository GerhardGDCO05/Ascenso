# Roadmap Maestro Frontend — Integrante 1 (`RF-01`..`RF-05`, `RF-32`, `RF-37`, `RF-38`)

> **Propósito:** Mantener trazabilidad exacta de las **5 fases frontend** de Integrante 1 en `frontend/` (Next.js 15 App Router + React 19 + TypeScript estricto + Tailwind CSS v4 + proxy BFF `/api/proxy/{service}/...`), alineadas 100% con `docs/design_system.md` y con los componentes compartidos en `frontend/src/components/ui/`.
>
> **Regla operativa:** Implementar **1 fase = 1 cambio OpenSpec = 1 rama/PR hacia `develop`**. Al cerrar cada fase, marcar `[x]` aquí, archivar el cambio OpenSpec y continuar con la siguiente fase pendiente.

---

## Checklist Global de Fases

- [x] **Fase 1 (Archivada — PR #112):** `pantallas-plt-admin-int1-frontend` — Base de navegación por rol/permiso + Administración de Plataforma (`RF-37.1`, `RF-37.2`, `RF-38.1`, `RF-38.2` en `MS-PLT`)
- [x] **Fase 2 (Archivada — PR #113):** `pantallas-convocatorias-int1-frontend` — Gestión de Convocatorias y Documentos Requeridos (`RF-02.1`, `RF-03.1` en `MS-PRG`)
- [x] **Fase 3 (Archivada — PR #121):** `pantallas-postulante-int1-frontend` — Portal del Postulante (`RF-01.1`, `RF-01.2`, `RF-02.2`, `RF-03.2`, `RF-03.3`, `RF-04`, `RF-05` en `MS-POS`)
- [x] **Fase 4 (Archivada — PR #122):** `pantallas-revision-doc-int1-frontend` — Bandeja/Visor de Revisión Documental y Anulación de Elegibilidad (`RF-03.4`, `RF-04` en `MS-POS`)
- [x] **Fase 5 (Archivada):** `pantallas-mensajeria-int1-frontend` — Mensajería Contextual en Tiempo Real con SignalR (`RF-32.1`, `RF-32.2` en `MS-PLT`)

---

## Detalle Técnico por Fase

### Fase 1 — `pantallas-plt-admin-int1-frontend` (`MS-PLT`: `RF-37` y `RF-38`)
- **Rama sugerida:** `feature/fe-plt-admin-int1`
- **Rutas Next.js:**
  - `/administracion/roles` (`RF-37.1`: catálogo de permisos + matriz de roles base/personalizados con `versionEsperada`)
  - `/administracion/usuarios` (`RF-37.2`: listado paginado/filtrable, alta con alcance `GLOBAL`/`PROGRAMA` y 2FA, edición de asignaciones, desactivación/reactivación inmediata)
  - `/administracion/calendario` (`RF-38.1` + `RF-38.2`: secuencia de periodos `PROGRAMADO`/`VIGENTE`/`FINALIZADO`, alerta preventiva desde `/estado-activacion`, extensión auditada de `fechaFin` en `VIGENTE` y activación manual con doble confirmación)
- **Infraestructura transversal incluida (Fase 0):**
  - Menú `Topbar` consciente de permisos/rol (agrupando las 3 vistas bajo un ítem `Plataforma` con `AdministracionSubnav` estilo `EvaluacionSubnav`, y preparando vista limpia para `POSTULANTE`/`BECARIO`).
  - Variables `MS_PLT_API_URL` y `MS_POSTULACIONES_API_URL` documentadas en `frontend/.env.example` y `frontend/README.md`.
  - Etiquetas completas de los 9 roles base en `frontend/src/lib/auth/token.ts`.
  - Servicios tipados en `frontend/src/lib/api/ms-plt/` (`types.ts`, `roles.service.ts`, `usuarios-internos.service.ts`, `periodos-academicos.service.ts`).

### Fase 2 — `pantallas-convocatorias-int1-frontend` (`MS-PRG`: `RF-02.1` y `RF-03.1`)
- **Rama sugerida:** `feature/fe-convocatorias-int1`
- **Rutas Next.js:**
  - `/convocatorias` (listado paginado/filtrable por programa y estado, modal crear/editar convocatoria seleccionando programa desde `ms-prg` y periodo `PROGRAMADO`/`VIGENTE` desde `ms-plt`, drawer/panel de CRUD de documentos requeridos `RF-03.1`, y modal de publicación oficial).
- **Endpoints reales (`prg`):**
  - `GET/POST /api/v1/convocatorias`, `GET/PUT /api/v1/convocatorias/{id}`, `POST /api/v1/convocatorias/{id}/publicar`
  - `GET/POST /api/v1/convocatorias/{id}/documentos-requeridos`, `PUT/DELETE /api/v1/convocatorias/{id}/documentos-requeridos/{docId}`
- **Permisos PBAC:** `convocatorias:leer`, `convocatorias:crear`, `convocatorias:editar`, `convocatorias:publicar`.

### Fase 3 — `pantallas-postulante-int1-frontend` (`MS-POS`: `RF-01`, `RF-02.2`, `RF-03.2`, `RF-03.3`, `RF-04`, `RF-05`)
- **Rama sugerida:** `feature/fe-postulante-int1`
- **Rutas Next.js (Portal Postulante):**
  - `/mi-perfil` (`HU 1.1` registro datos personales/académicos + `HU 1.2` perfil socioeconómico y grupo familiar).
  - `/convocatorias-abiertas` (`HU 2.2` exploración de convocatorias abiertas y botón "Iniciar / Retomar postulación").
  - `/mis-postulaciones` y `/mis-postulaciones/[id]` (wizard de borrador con carga `multipart/form-data` PDF/JPG y previsualización `HU 3.2`, resumen previo y envío formal con congelamiento `HU 3.3`, resultado de elegibilidad `RF-04`, subsanación de documentos rechazados antes de fecha límite `HU 3.4` lado postulante, y retiro voluntario con `versionEsperada` `RF-05`).
  - Redirección inteligente en `/` (`HomePage`) para que `POSTULANTE` aterrice en `/convocatorias-abiertas`.
- **Endpoints reales (`postulaciones`):**
  - `POST /api/v1/postulantes`, `GET /api/v1/postulantes/mio`, `PUT /api/v1/postulantes/mio/socioeconomico`
  - `GET /api/v1/convocatorias/abiertas`, `GET /api/v1/convocatorias/{id}`
  - `POST /api/v1/borradores-postulacion`, `GET /mios`, `GET /{id}`, `PUT/DELETE /{id}/documentos/{docReqId}`, `GET /{id}/documentos/{docReqId}/previsualizacion`, `GET /{id}/resumen-envio`, `POST /{id}/enviar`
  - `GET /api/v1/postulaciones/mias`, `GET /{id}`, `GET /{id}/verificacion-elegibilidad`, `PUT /{id}/documentos/{docReqId}/subsanar`, `POST /{id}/retirar`

### Fase 4 — `pantallas-revision-doc-int1-frontend` (`MS-POS`: `RF-03.4` lado equipo y `RF-04` anulación)
- **Rama sugerida:** `feature/fe-revision-doc-int1`
- **Nota técnica importante:** `MS-POS` expone `GET /api/v1/postulaciones/{id}` pero aún no tiene un `GET /api/v1/postulaciones` paginado/filtrable (por `convocatoriaId` y `estado`) para el Coordinador. En esta fase se evalúa/agrega ese query ligero de solo lectura en `MS-POS` (o búsqueda asistida + listado) para evitar ingreso manual de UUIDs.
- **Rutas Next.js:**
  - `/postulaciones` y `/postulaciones/[id]` (bandeja del coordinador, visor de documentos congelados e historial de versiones, aprobar documento, rechazar con motivo obligatorio y fecha límite de subsanación, reapertura excepcional de plazo, y anulación excepcional de elegibilidad con justificación).
- **Permisos PBAC:** `postulaciones:leer_todas`, `postulaciones:revisar_documentos`.

### Fase 5 — `pantallas-mensajeria-int1-frontend` (`MS-PLT`: `RF-32.1` y `RF-32.2`)
- **Rama sugerida:** `feature/fe-mensajeria-int1`
- **Nota técnica importante (SignalR + Auth.js BFF):**
  - Instalar `@microsoft/signalr` en `frontend/`.
  - Crear Route Handler BFF seguro `GET /api/realtime/token` que lea `getToken()` server-side y entregue el `accessToken` a `accessTokenFactory` únicamente para sesiones autenticadas, más `NEXT_PUBLIC_MS_PLT_HUB_URL` y origen `http://localhost:3000` en `Cors:AllowedOrigins` de `MS-PLT`.
  - Mantener sincronización REST de respaldo (`GET /api/v1/consultas/{id}/mensajes?despuesDe=...`) al reconectar.
- **Rutas Next.js:**
  - `/consultas` (interfaz dividida bandeja + conversación en tiempo real: modo Postulante/Becario con creación de consulta ligada a postulación o beca y transición `RESPONDIDA -> ABIERTA`; modo Equipo con filtros por estado/programa, enlace contextual al expediente, respuesta en vivo `ABIERTA -> RESPONDIDA` y cierre con nota opcional y control `version` `409 CONCURRENCY_CONFLICT`).
- **Permisos PBAC:** `postulaciones:leer_propias` (postulante), `mensajeria:atender_postulaciones`, `mensajeria:atender_becas`.
