# Proposal

## Why

La auditoría forense de extremo a extremo ejecutada sobre las Fases 1, 2 y 3 de Integrante 1 (`MS-PLT`, `MS-PRG`, `MS-POS` y sus pantallas en Next.js) —motivada por el hallazgo transversal de `Postulacion.AprobarDocumento` durante el cierre de la Fase 4— reveló brechas reales de seguridad (fail-open en 2FA, `programa_ids`, contratos internos y actor JWT), integridad de estado (ausencia de máquinas de estados declarativas y eventos asimétricos), concurrencia optimista, consistencia horaria UTC vs `America/Caracas`, usabilidad (modos solo lectura, validaciones cliente, flujos de prórroga activa) y lenguaje ubicuo (fugas de `MS-*`, `Keycloak`, `Idempotency-Key` y enums `SNAKE_CASE`).

Corregir todos los hallazgos Altos y Medios en una única rama/PR (`fix/auditoria-fases-1-3-int1` hacia `develop`), ejecutada en tres bloques secuenciales verificados (`MS-POS` → `MS-PRG` → `MS-PLT`), elimina deuda crítica antes de iniciar la Fase 5 (mensajería en tiempo real).

## What Changes

- **Bloque 1 — Fase 3 (`MS-POS` y Portal del Postulante):**
  - Seguridad fail-closed por defecto para `Validar2FaEnAnulacion` y alcance `programa_ids` (garantizando acceso de titularidad propia sin bloquear a coordinadores duales).
  - Validación de ventana de convocatoria en `resumen-envio`, concurrencia optimista con mensaje de dominio en español (sin `ex.Message` en inglés de EF Core), reactivación segura de borradores `DESCARTADO` ante condición de carrera, exposición de `Version` / `VersionEsperada` retrocompatible en `Postulante` y `BorradorPostulacion`, y limpieza de cadenas técnicas internas en excepciones y motivos de historial.
  - En frontend (`/mi-perfil`, `/convocatorias-abiertas`, `/mis-postulaciones`, `/mis-postulaciones/[id]`): visualización completa de prórroga activa (`puedeSubsanar`), modo solo lectura real en borradores no editables, banners superiores de estado terminal, validaciones de fecha de nacimiento y teléfono, carga de nombres de convocatorias cerradas, contador de motivo de retiro y humanización integral de estados/errores.
- **Bloque 2 — Fase 2 (`MS-PRG` y Gestión de Convocatorias):**
  - Enforcement de alcance `programa_ids` y verificación 2FA configurable (fail-closed por defecto), resolución exclusiva de actor desde el JWT (`sub`), concurrencia optimista `Version` / `VersionEsperada` dentro de transacción, `MaquinaEstadosConvocatoria` declarativa con método privado `TransicionarEstado(...)`, cierre manual y cancelación, prueba de arquitectura de encapsulamiento, alineación del borde mismo día (`FechaCierre` vs `FechaInicioEvaluacion`), reloj inyectable `IRelojConvocatorias` con eventos simétricos, validaciones de cupos acumulados / `PresupuestoDisponible` / `convenio.FechaInicio`, y limpieza de mensajes técnicos en `ProblemDetails`.
  - En frontend (`/convocatorias`): corrección del desfase `+1 día` UTC usando `America/Caracas`, código sugerido editable para evitar trampas `409`, filtrado de selectores a periodos/programas/universidades/carreras elegibles, confirmación al eliminar documentos requeridos, límites `min`/`max` y validación cronológica en fechas, acceso de solo lectura a **Ver detalle** en `BORRADOR`, `cuposDisponibles` reales en edición, estado vivo en publicación/documentos, opción `4 MB`, borrador local por usuario limpiado en logout y manejo de errores de catálogos.
- **Bloque 3 — Fase 1 (`MS-PLT` y Administración de Plataforma):**
  - Protección contra eliminación de roles en uso (`409 ROL_EN_USO` + traducción FK `23503`), guarda anti-auto-desactivación comparando también `KeycloakSubjectId`, compensación transaccional ante fallos entre PostgreSQL y Keycloak, permiso `usuarios:asignar_roles` habilitado en lectura `GET /api/v1/roles`, verificación de uso de periodo académico configurable, máquinas de estados declarativas (`MaquinaEstadosPeriodoAcademico` y `MaquinaEstadosUsuario`) con prueba de arquitectura y evento simétrico `UsuarioInternoActivado`, concurrencia optimista uniforme, protección de permisos críticos de `DIRECCION`, `ExigirAutenticacionContratosInternos` fail-closed por defecto y limpieza de mensajes técnicos.
  - En frontend (`/administracion/*`, `AdministracionSubnav`, `Topbar`, `middleware.ts`): `fechaInicio` bloqueada en periodo `VIGENTE` y `maxLength` alineados, respeto estricto a `siguientePeriodoProgramado === null`, modo solo lectura para usuarios `INACTIVO` y prevención de auto-desactivación, bloqueo de 2FA en los 6 roles sistema protegidos y validación de permisos no vacíos con refresco desde servidor, PBAC real en navegación/subnav/índice, confirmaciones en acciones sensibles, límites `min`/`max` y `noValidate` en formularios, y `humanizarErrorServidor` + `ocultarMetadatosTecnicos` en las 12 alertas `ProblemAlert` sin UUIDs ni enums crudos.

> **Nota sobre compatibilidad:** No se introducen migraciones destructivas ni nuevas dependencias NuGet o npm. Todos los ajustes de concurrencia optimista `VersionEsperada` en DTOs de entrada existentes mantienen compatibilidad hacia atrás cuando el campo se omite.

## Capabilities

### New Capabilities

Ninguna. Este cambio endurece y corrige capacidades existentes.

### Modified Capabilities

- `ms-pos/postulaciones`: 2FA fail-closed en anulación, alcance `programa_ids` fail-closed sin bloquear titularidad, validación de ventana en resumen previo, concurrencia con mensaje en español y textos sin fugas técnicas.
- `ms-pos/borradores-postulacion`: reactivación de borrador `DESCARTADO` ante condición de carrera y soporte de versión para concurrencia optimista.
- `ms-pos/postulantes`: exposición y validación opcional de versión para concurrencia optimista en el perfil del postulante.
- `frontend/portal-postulante`: soporte completo de prórroga activa (`puedeSubsanar`), modo solo lectura real en borradores, banners superiores de estado, validaciones de perfil, nombres de convocatorias cerradas y humanización total de errores y enums.
- `ms-prg/convocatorias`: alcance `programa_ids`, 2FA fail-closed, actor exclusivo JWT `sub`, máquina de estados declarativa con cierre/cancelación manual, concurrencia optimista transaccional, reloj inyectable, borde mismo día, disponibilidad real y limpieza de `ProblemDetails`.
- `frontend/gestion-convocatorias`: fechas consistentes en `America/Caracas`, código editable, selectores elegibles, confirmación al eliminar documentos, `min`/`max` y validación cronológica, vista detalle en borrador, cupos reales en edición, estado vivo, `4 MB`, borrador local por usuario y errores de catálogo.
- `ms-plt/rbac`: protección contra borrado de roles en uso (`409 ROL_EN_USO`), protección de permisos críticos de `DIRECCION`, lectura PBAC para `usuarios:asignar_roles` y concurrencia uniforme.
- `ms-plt/usuarios-internos`: guarda anti-auto-desactivación por `KeycloakSubjectId`, compensación transaccional con Keycloak, máquina de estados declarativa y evento simétrico `UsuarioInternoActivado`.
- `ms-plt/calendario-academico`: máquina de estados declarativa para periodos académicos, contratos internos fail-closed por defecto y revisión/respaldo de verificación de periodos en uso.
- `frontend/gestion-roles-rbac`: bloqueo de 2FA en los 6 roles sistema protegidos, validación de permisos no vacíos, refresco desde servidor, confirmaciones y errores humanizados sin fugas.
- `frontend/gestion-usuarios-internos`: modo solo lectura en usuarios inactivos, ocultación/bloqueo de auto-desactivación, confirmación y estado de carga en reactivación y errores humanizados.
- `frontend/gestion-calendario-academico`: `fechaInicio` inmutable en periodo `VIGENTE`, respeto a `siguientePeriodoProgramado === null`, banner de solo lectura, PBAC real en navegación/subnav/índice de Administración y errores humanizados.

## Impact

- **Backend `MS-POS` (`Apps/services/ms-postulaciones/`):** `Api`, `Application`, `Domain`, `Infrastructure` y suites de pruebas (`ArchitectureTests`, `Domain.Tests`, `Application.Tests`, `IntegrationTests` revisando **todas** las fábricas `WebApplicationFactory<Program>`).
- **Backend `MS-PRG` (`Apps/services/ms-prg/`):** `Api`, `Application`, `Domain`, `Infrastructure` y todas sus suites de pruebas (incluyendo nueva prueba de arquitectura para `MaquinaEstadosConvocatoria`).
- **Backend `MS-PLT` (`Apps/services/ms-plt/`):** `Api`, `Application`, `Domain`, `Infrastructure` y todas sus suites de pruebas (incluyendo nuevas pruebas de arquitectura para `MaquinaEstadosPeriodoAcademico` y `MaquinaEstadosUsuario`).
- **Frontend (`frontend/src/`):** componentes y rutas de Portal Postulante (`/mi-perfil`, `/convocatorias-abiertas`, `/mis-postulaciones`, `/mis-postulaciones/[id]`), Gestión de Convocatorias (`/convocatorias`), Administración (`/administracion/roles`, `/administracion/usuarios`, `/administracion/calendario`, `/administracion/page.tsx`, `AdministracionSubnav`, `Topbar`, `middleware.ts`), `logout.ts` y `frontend/src/lib/api/problem-details.ts`.
- **Contratos / Datos:** sin nuevas dependencias externas ni cambios a `frontend/package-lock.json` ni `ascenso-realm.json`; `.gitignore` raíz local (`docs/hus/`) queda fuera de los commits.
