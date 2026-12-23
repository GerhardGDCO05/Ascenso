# Bitácora de Cierre — `frontend-integracion-msbeca`

- **Fecha de cierre:** 2026-12-22
- **Rama:** `develop`
- **Alcance cerrado:** Integración de `/becas` y sus nueve secciones con la capa de API del frontend y el proxy BFF de `MS-BECA`, incluyendo contratos reales, consultas planificadas con estado pendiente explícito, operaciones de escritura con idempotencia/OTP, validaciones de dominio y PDF/SHA-256, permisos por rol, normalización de enumeraciones y sanitización de lenguaje técnico en textos visibles.
- **Archivos incorporados:**
  - `frontend/src/lib/api/ms-becas/{types,catalogo,http,formatters}.ts` (nuevos)
  - `frontend/src/lib/api/ms-becas/{becas,ofertas,desembolsos,renovaciones,pausas,reportes-academicos,panel,historial,reportes,configuracion}.service.ts` (nuevos)
  - `frontend/src/components/becas/{beca-section-shell.tsx,beca-session.ts,campos-beca.tsx}` (nuevos)
  - `frontend/src/components/becas/{panel-becas-view,ofertas-view,otorgamiento-view,otorgadas-view,desembolsos-view,renovaciones-view,pausas-view,historial-view,reportes-view,configuracion-view}.tsx` (conectados/actualizados)
  - `frontend/src/components/becas/{beca-section-configs.ts,beca-section-view.tsx}` (actualizados)
  - `frontend/src/app/(dashboard)/becas/*/page.tsx` (actualizadas para montar las vistas conectadas)
  - `frontend/src/app/api/proxy/[service]/[...path]/route.ts` (allowlist de `x-autorizacion-otp-id`)
  - `frontend/src/lib/api/problem-details.ts` (acepta `code` o `codigo`)
  - `openspec/specs/frontend/becas/spec.md` (actualizada)
- **Continuidad:** se creó el cambio `frontend-integracion-msbeca` el 2026-12-22 y se completaron `proposal.md`, `design.md`, `tasks.md`, la especificación delta de `frontend/becas` y esta bitácora antes de moverlo al archivo histórico.
- **Contratos y degradación explícita:** las consultas cuyo contrato aún no publica `MS-BECA` (panel consolidado, listados transversales de ofertas/otorgamiento/becas/desembolsos/renovaciones/pausas, historial unificado, catálogo/generación de reportes y configuración) invocan rutas reales del proxy BFF y muestran aviso de contrato pendiente en `404`/`405`/`501` o de servicio no disponible en `502`/`503`/fallo de red, sin filas ni cifras simuladas.
- **Verificación:** `npm run typecheck` (0 errores), `npm run lint` (0 errores y 0 advertencias), `openspec validate frontend/becas --type spec --strict` (válida), `git diff --check` sin problemas y comprobación de `/becas` y las nueve rutas seccionales con respuesta `200` en el servidor local.
- **Observaciones:** los backends `MS-BECA` (`8081`) y `MS-PRG` (`5121`) no estaban levantados y las variables de `MS-POSTULACIONES`/`MS-PLT`/`MS-AUD` estaban vacías, por lo que no se ejecutó verificación E2E autenticada; los RF de `MS-BECA` permanecen sin marcar en los roadmaps. La carpeta de archivo sigue la convención histórica de los cambios frontend recientes (`YYYY-MM-DD-frontend-...`) y se conserva el `.openspec.yaml` del cambio.
