# Proposal

## Why

Actualmente los enlaces **Mis Becas** (`/becas/otorgadas`) y **Mis Ofertas** (`/becas/ofertas`) del *Portal del Postulante* apuntan a rutas administrativas bajo `/becas/*` —que además fueron selladas como `RUTAS_SOLO_EQUIPO_INTERNO` en el PR #149 (`b6426063`) asumiendo la separación del portal externo (`/mis-ofertas` y `/mis-becas`)—. Adicionalmente, la auditoría integral de visibilidad y RBAC en las pantallas del Integrante 3 detectó un bug en `PERMISOS_SOLO_EXTERNOS` que impide clasificar correctamente a `BECARIO`, ausencia de redirecciones específicas hacia `/mis-becas` y `/mis-ofertas`, y botones de escritura visibles para roles de solo lectura en `/becas/*`, `/donantes`, `/universidades` y `/presupuesto`.

## What Changes

- **Separación total de prefijos (Opción B — *fail-closed*):** Mantener **todo `/becas` y `/becas/*` 100% sellado para equipo interno** en `middleware.ts` (cero excepciones para `POSTULANTE` o `BECARIO`), en total alineación con el PR #149 de `origin/develop`.
- **Nueva ruta dedicada `/mis-becas` (Portal del Postulante):** Crear la vista `/mis-becas` exclusiva para `POSTULANTE` y `BECARIO` alineada visualmente con `/mis-postulaciones` (cabecera limpia **Mis Becas**, tarjetas propias sin KPIs globales, sin columna `BENEFICIARIO`, sin etiqueta `Gestión de becas` y sin `← Volver al panel de becas`), integrando únicamente endpoints reales existentes (`GET /api/v1/historial/mi-historial`, `GET /api/v1/becas/{becaId}`, `GET /api/v1/programas`) y las acciones propias del becario directamente dentro de `/mis-becas` (**Cargar compromiso firmado**, línea de tiempo de **Mi historial**, y modales propios para **Solicitar renovación**, **Solicitar pausa** y **Registrar reporte académico**) para que nunca necesite acceder a `/becas/*`.
- **Nueva ruta dedicada `/mis-ofertas` (Portal del Postulante):** Crear la vista `/mis-ofertas` exclusiva para `POSTULANTE` y `BECARIO` alineada visualmente con `/mis-postulaciones`, permitiendo consultar su oferta propia (`GET /api/v1/becas/ofertas/{ofertaId}`, por `?ofertaId=` o buscador puntual) y ejecutar **Aceptar** / **Rechazar** oferta (`POST /api/v1/becas/ofertas/{ofertaId}/aceptar|rechazar`), sin cromo administrativo ni botones de emisión/anulación.
- **Unificación de detección externa y redirecciones limpias (`middleware.ts`, `page.tsx`, `topbar.tsx`):**
  - Centralizar `ROLES_EXTERNOS_PORTAL` y corregir `PERMISOS_SOLO_EXTERNOS` (`consentimiento:gestionar_propio` en singular + `mensajeria:atender_becas`) en un helper compartido usado por `middleware.ts`, `src/app/page.tsx` y `topbar.tsx`, preservando intactas todas las guardas PBAC del PR #149.
  - Actualizar `Topbar` para que **Mis Ofertas** apunte a `/mis-ofertas`, **Mis Becas** apunte a `/mis-becas`, `BECARIO` siempre vea el *Portal del Postulante*, y `MIEMBRO_COMITE` (`EVALUADOR`) no vea **Panel de Becas**, **Donantes y Aportes**, **Universidades y Convenios** ni **Control Presupuestario**.
  - En `middleware.ts`, redirigir a externos que entren manualmente a `/becas/ofertas` hacia `/mis-ofertas` (conservando `?ofertaId=`) y a cualquier otra ruta bajo `/becas` hacia `/mis-becas` (conservando `?becaId=`).
  - En `src/app/page.tsx`, redirigir `/` a `/mis-becas` para `BECARIO` y a `/convocatorias-abiertas` para `POSTULANTE`.
- **Remediación de fugas RBAC en pantallas internas del Integrante 3 (`/becas/*`, `/donantes`, `/universidades`, `/presupuesto`):**
  - Restringir `/becas` y sus subrutas internas ante roles sin alcance (como `MIEMBRO_COMITE`) y ocultar botones de escritura no autorizados en `/becas/reportes` (**Generar reporte** actualmente activo para todos los roles), `/becas/desembolsos`, `/becas/renovaciones` y `/becas/pausas`.
  - Ocultar controles de mutación para roles de solo lectura en `/donantes` (**Registrar donante**, **+ Aporte**, **Editar contacto**, **Desactivar/Reactivar**), `/universidades` (**Registrar universidad**, **Nuevo convenio**, **Marcar como VENCIDO**, **Agregar carrera**, publicar arancel) y `/presupuesto` (**Ejecutar cierre de período**).

## Capabilities

### New Capabilities
<!-- Ninguna capacidad independiente nueva; el comportamiento extiende las capacidades existentes del portal frontend. -->

### Modified Capabilities
- `frontend/portal-postulante`: Agrega las rutas dedicadas `/mis-becas` y `/mis-ofertas` con acciones propias aisladas, actualiza el encabezado del portal externo (`Mis Becas` → `/mis-becas`, `Mis Ofertas` → `/mis-ofertas`), corrige `PERMISOS_SOLO_EXTERNOS` para `BECARIO` y afina las redirecciones desde `/becas/*` y `/`.
- `frontend/becas`: Mantiene `/becas` y todas sus subrutas 100% selladas para equipo interno, agrega guardas defensivas en vistas administrativas, restringe la visibilidad de **Panel de Becas** a roles con alcance y oculta botones de escritura no autorizados por rol (especialmente en `reportes`, `desembolsos`, `renovaciones` y `pausas`).
- `frontend/gestion-donantes`: Restringe la visibilidad de controles de mutación en `/donantes` únicamente a roles financieros/administrativos autorizados y mantiene bloqueado el acceso de roles externos.
- `frontend/gestion-universidades`: Restringe la visibilidad de controles de mutación en `/universidades` únicamente a roles administrativos autorizados y mantiene bloqueado el acceso de roles externos.
- `frontend/control-presupuestario`: Restringe la visibilidad del botón **Ejecutar cierre de período** en `/presupuesto` únicamente a roles financieros/administrativos autorizados y mantiene bloqueado el acceso de roles externos.

## Impact

- **Alcance exclusivo:** `frontend/` (Next.js 15, React 19, Tailwind v4), construido sobre `origin/develop` (`b6426063`, PR #149). **No se modifican microservicios de backend (`Apps/services/*`) ni `compose.yaml`.**
- **Archivos principales afectados:**
  - `frontend/src/app/(dashboard)/mis-becas/page.tsx` y `frontend/src/components/postulante/mis-becas-view.tsx` (nuevos).
  - `frontend/src/app/(dashboard)/mis-ofertas/page.tsx` y `frontend/src/components/postulante/mis-ofertas-view.tsx` (nuevos).
  - `frontend/src/lib/auth/roles-portal.ts` (nuevo), `frontend/src/middleware.ts`, `frontend/src/app/page.tsx`, `frontend/src/components/layout/topbar.tsx`.
  - `frontend/src/components/becas/beca-session.ts`, `panel-becas-view.tsx`, `otorgadas-view.tsx`, `otorgamiento-view.tsx`, `desembolsos-view.tsx`, `renovaciones-view.tsx`, `pausas-view.tsx`, `reportes-view.tsx`, `configuracion-view.tsx`.
  - `frontend/src/components/donantes/donantes-view.tsx`, `frontend/src/components/universidades/universidades-view.tsx`, `frontend/src/components/presupuesto/presupuesto-view.tsx`.
- **Contratos consumidos:** Ningún contrato nuevo de backend; se consumen los endpoints reales de `ms-aud` (`GET /api/v1/historial/mi-historial`), `ms-becas` (`GET /api/v1/becas/{becaId}`, `POST /api/v1/becas/{becaId}/compromisos`, `GET /api/v1/becas/ofertas/{ofertaId}`, `POST /api/v1/becas/ofertas/{ofertaId}/aceptar|rechazar`, `POST /api/v1/becas/{becaId}/renovaciones`, `POST /api/v1/becas/{becaId}/pausas`, `POST /api/v1/becas/{becaId}/reportes-academicos`) y `ms-prg` (`GET /api/v1/programas`).
