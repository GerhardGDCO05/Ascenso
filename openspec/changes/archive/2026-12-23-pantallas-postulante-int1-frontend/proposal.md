# Propuesta: Portal del Postulante (`MS-POS` — Fase 3 Integrante 1)

## Why

El microservicio `MS-POS` ya expone al 100% los endpoints del ciclo de vida del postulante (`RF-01`, `RF-02.2`, `RF-03.2`, `RF-03.3`, `RF-03.4` lado estudiante, `RF-04` y `RF-05`), pero la aplicación frontend (`Next.js 15`) todavía redirige la raíz `/` a `/programas` y no ofrece las vistas ni la separación de navegación necesarias para que un usuario externo con rol `POSTULANTE` complete su perfil, explore convocatorias abiertas, cargue documentos, envíe su postulación, subsane rechazos o se retire voluntariamente sin acceder a menús administrativos internos.

## What Changes

Se implementa la **Fase 3** del roadmap frontend de Integrante 1 (`openspec/roadmaps/frontend_integrante_1.md`) en el proyecto `frontend/`, compuesta por:

1. **Separación de navegación y protección de rutas del Portal del Postulante:**
   - Menú exclusivo para sesiones externas (`POSTULANTE`) en `Topbar`: **Convocatorias** (`/convocatorias-abiertas`), **Mis Postulaciones** (`/mis-postulaciones`) y **Mi Perfil** (`/mi-perfil`), ocultando los menús administrativos internos.
   - Redirección inteligente en `/` (`src/app/page.tsx`) según el rol de la sesión autenticada (`POSTULANTE` → `/convocatorias-abiertas`, equipo interno → `/programas`).
   - Protección en `src/middleware.ts` de las rutas `/mi-perfil`, `/convocatorias-abiertas` y `/mis-postulaciones` (con validación de sesión autenticada).
2. **Capa tipada de servicios 1:1 contra `MS-POS` vía proxy BFF (`/api/proxy/postulaciones/...`):**
   - `frontend/src/lib/api/ms-pos/postulante.types.ts`
   - `frontend/src/lib/api/ms-pos/postulantes.service.ts` (`POST /api/v1/postulantes`, `GET /api/v1/postulantes/mio`, `PUT /api/v1/postulantes/mio/socioeconomico`)
   - `frontend/src/lib/api/ms-pos/convocatorias-publicas.service.ts` (`GET /api/v1/convocatorias/abiertas`, `GET /api/v1/convocatorias/{id}`)
   - `frontend/src/lib/api/ms-pos/borradores.service.ts` (`POST /api/v1/borradores-postulacion`, `GET /mios`, `GET /{id}`, `PUT/DELETE /{id}/documentos/{docReqId}`, `GET /{id}/documentos/{docReqId}/previsualizacion`, `GET /{id}/resumen-envio`, `POST /{id}/enviar`)
   - `frontend/src/lib/api/ms-pos/postulaciones-propias.service.ts` (`GET /api/v1/postulaciones/mias`, `GET /{id}`, `GET /{id}/verificacion-elegibilidad`, `PUT /{id}/documentos/{docReqId}/subsanar`, `POST /{id}/retirar`)
3. **Cuatro pantallas del Portal del Postulante reutilizando `frontend/src/components/ui/*`:**
   - `/mi-perfil`: registro de datos personales/académicos (`HU 1.1`) y perfil socioeconómico + grupo familiar (`HU 1.2`), con selección de Universidad, Carrera y Periodo Académico desde catálogos reales (cero UUIDs manuales) y auto-guardado de borrador en `localStorage`.
   - `/convocatorias-abiertas`: catálogo en tarjetas de convocatorias abiertas (`HU 2.2`), detalle de requisitos/criterios y acción idempotente **Postularme / Retomar borrador** con verificación previa de perfil.
   - `/mis-postulaciones`: bandeja unificada de **Borradores en curso** y **Postulaciones enviadas**, mostrando nombres legibles de convocatoria/programa y acceso rápido a cada expediente.
   - `/mis-postulaciones/[id]`: vista dual que atiende tanto borradores (`?tipo=borrador` o carga de documentos `multipart/form-data`, previsualización, resumen previo y envío formal `HU 3.2`–`3.3`) como postulaciones enviadas (resultado de elegibilidad `RF-04`, subsanación de documentos rechazados `HU 3.4` lado estudiante, historial de estados y retiro voluntario con `versionEsperada` `RF-05`).

## Out of Scope

- Revisión documental y anulación de elegibilidad del lado del equipo coordinador (Fase 4: `/postulaciones` y `/postulaciones/[id]`).
- Mensajería en tiempo real con SignalR (Fase 5: `/consultas`).
- Modificaciones de código en el backend `MS-POS`.
