# Design

## Context

Véase `proposal.md` — `Why` para la motivación de la remediación integral de las Fases 1, 2 y 3 de Integrante 1.

Los tres microservicios (`MS-POS`, `MS-PRG`, `MS-PLT`) siguen Arquitectura Hexagonal (.NET 10) + DDD estricto en español y comparten un único frontend Next.js 15 App Router con proxy BFF (`/api/proxy/{service}/...`) y utilidades compartidas (`problem-details.ts`, `ProblemAlert`). En la Fase 4 se introdujo el patrón `MaquinaEstadosPostulacion` + método privado `TransicionarEstado(...)` + prueba de arquitectura de encapsulamiento en `MS-POS`, demostrando que centralizar transiciones erradica omisiones de historial, auditoría o eventos de dominio.

## Goals / Non-Goals

**Goals:**
- Remediar de forma completa y verificable todos los hallazgos Altos y Medios de la auditoría forense en tres bloques secuenciales (`MS-POS` → `MS-PRG` → `MS-PLT`), compilando, formateando y pasando el 100 % de las pruebas de cada bloque antes de avanzar al siguiente.
- Extender el patrón de máquina de estados declarativa + `TransicionarEstado(...)` + prueba de arquitectura a `Convocatoria` (`MS-PRG`), `PeriodoAcademico` y `Usuario` (`MS-PLT`).
- Garantizar posturas *fail-closed* por defecto para 2FA, `programa_ids` y autenticación de contratos internos, permitiendo sobreescritura explícita vía variables de entorno o fábricas de prueba en entornos locales/testing.
- Estandarizar el tratamiento de fechas (`America/Caracas`), concurrencia optimista (`Version` / `VersionEsperada`) y mensajes humanizados (`humanizarErrorServidor` + `ProblemAlert` con `ocultarMetadatosTecnicos`) en todo el frontend de Integrante 1.

**Non-Goals:**
- No implementar funcionalidades de la Fase 5 (SignalR / `/consultas`).
- No alterar `frontend/package-lock.json`, `ascenso-realm.json` ni agregar nuevas dependencias NuGet/npm.
- No introducir migraciones destructivas ni romper compatibilidad de consumidores existentes cuando `VersionEsperada` se omita en contratos existentes.
- No modificar el `.gitignore` raíz local (`docs/hus/`).

## Decisions

### 1. Bloque 1 — Fase 3 (`MS-POS` y Portal del Postulante)
- **Seguridad *fail-closed* en 2FA y alcance `programa_ids`:**
  - `PoliticasAutorizacionElegibilidad.Validar2FaEnAnulacion` pasa a `true` por defecto y se declara explícitamente en `appsettings.json` (`"Seguridad": { "Validar2FaEnAnulacion": true }`). Los entornos locales y pruebas que necesiten omitir 2FA deben configurarlo explícitamente vía `Seguridad__Validar2FaEnAnulacion=false` o incluir el claim `acr`/`amr` correspondiente en la fábrica de pruebas.
  - En consultas de detalle, archivo y verificación de elegibilidad (`ObtenerMiPostulacion`, `ObtenerArchivoDocumentoPostulacion`, `ObtenerVerificacionElegibilidad`), se evalúa primero la titularidad propia (`postulacion.PostulanteId == postulante.Id`), evitando bloquear a un coordinador dual que postula en otro programa. Para acceso administrativo no global, `ProgramasAutorizados` nulo o vacío deniega acceso (*fail-closed*).
  - *Alternativa descartada:* exigir `programa_ids` también cuando el usuario es el titular de la postulación (rompe el caso de coordinador/evaluador que postula a otro programa).
- **Integridad de negocio y mensajes limpios:**
  - `ObtenerResumenPrevioEnvioQueryHandler` inyecta `TimeProvider` y exige `convocatoria.EstaAbiertaEn(ahora)` para calcular `puedeEnviar`.
  - `PostulacionesDbContext` lanza `new ExcepcionConflictoConcurrencia()` sin propagar `ex.Message` en inglés de EF Core.
  - `IniciarORetomarBorradorCommandHandler` maneja el caso `FueDescartado()` en el `catch` de colisión de unicidad recargando para actualización e invocando `Reactivar(usuarioId, ahora)`.
  - `PostulanteDto` y `BorradorPostulacionDto` exponen `Version` y los comandos de actualización/descarte aceptan `VersionEsperada` opcional para mantener retrocompatibilidad.
  - Los motivos de `Otorgar` y excepciones de dominio/aplicación se sanean eliminando referencias literales a `MS-PRG`, `MS-BEC`, `Keycloak` e `Idempotency-Key` en los textos expuestos al usuario (manteniendo intacta la lógica interna de idempotencia).
- **Frontend Portal Postulante:**
  - `expediente-postulacion-view.tsx` y `mis-postulaciones-view.tsx` derivan la UI de prórroga activa a partir de `doc.puedeSubsanar` (no de `doc.estado === "RECHAZADO"`), mostrando badge **Prórroga activa**, motivo de rechazo, nueva fecha límite con hora (`formatearFechaHoraCorta`) y `justificacionUltimaReapertura`.
  - `borrador-postulacion-view.tsx` calcula `esEditable = borrador.estado === "EN_PROGRESO" && !convocatoriaCerrada` y bloquea toda mutación fuera de ese estado, mostrando un banner superior de solo lectura y refrescando ante `409`.
  - `mi-perfil-view.tsx` restringe `fechaNacimiento` (`min="1900-01-01"`, `max={hoyIsoLocal}`) y teléfono (7–15 dígitos, alineado con `DatosContacto`).
  - `mis-postulaciones-view.tsx` resuelve nombres faltantes de convocatorias cerradas mediante `obtenerConvocatoriaPublica(id)`.
  - `problem-details.ts` y `postulante-formatters.ts` completan las traducciones de códigos de backend y estados pendientes (`SIN_REGISTRO`, `NO_REQUERIDA`, `INACTIVA`, `SUSPENDIDA`).

### 2. Bloque 2 — Fase 2 (`MS-PRG` y `/convocatorias`)
- **Seguridad *fail-closed* y trazabilidad de actor:**
  - `ConfiguracionSeguridad` y `ConvocatoriasController` aplican alcance `programa_ids` en lecturas y mutaciones para roles no globales (excluyendo `DIRECCION` y `AUDITOR_*`) y validación 2FA configurable (*fail-closed* `true` por defecto en mutaciones críticas).
  - Se elimina la lectura de actor desde el cuerpo HTTP en `ResolverActorId`: el actor se obtiene exclusivamente desde el claim JWT `sub`/`NameIdentifier`, respondiendo `401` si falta o es inválido.
- **Máquina de estados declarativa y ciclo de vida completo:**
  - Se crea `MaquinaEstadosConvocatoria` en `Domain/` con tabla explícita de transiciones válidas (`Borrador → Publicada/Cancelada`, `Publicada → Cerrada/Cancelada`, etc.) y se enruta todo cambio de `Estado` por el método privado `TransicionarEstado(...)` de `Convocatoria`, validado mediante prueba de arquitectura en `MS-PRG`.
  - Se incorporan métodos, handlers y endpoints para `Cancelar` y cierre manual `Cerrar` (conectados a los permisos PBAC correspondientes).
- **Concurrencia, tiempo y reglas de negocio:**
  - `ConvocatoriaDtos` expone `Version` y los comandos de edición, publicación, cierre, cancelación y documentos aceptan `VersionEsperada` opcional validada dentro de la transacción (`409 CONFLICTO_CONCURRENCIA`).
  - Se inyecta `IRelojConvocatorias` en todos los handlers y se elimina `DateTimeOffset.UtcNow` directo en `Convocatoria.cs`, emitiendo eventos simétricos (`HechoReportable`).
  - En `CalendarioConvocatoria` y `Convocatoria`, la comparación de borde mismo día (`FechaCierre` vs `FechaInicioEvaluacion`) se evalúa sobre fechas calendario en zona horaria `America/Caracas` de forma consistente con el frontend.
  - `ValidadorDisponibilidadConvocatoria` y `CatalogoConvocatoriaReader` verifican cupos acumulados en convocatorias publicadas del programa, `PresupuestoDisponible <= 0`, `convenio.FechaInicio <= fechaReferencia` y vigencia aplicable.
- **Frontend `/convocatorias`:**
  - Utilidades compartidas de fecha `America/Caracas` reemplazan `iso.slice(0, 10)` para erradicar el desfase `+1 día` UTC en crear/editar/publicar.
  - Campo **Código** editable pre-llenado con sugerencia automática para poder resolver conflictos `409 CODIGO_CONVOCATORIA_DUPLICADO`.
  - Selectores restringidos a periodos `VIGENTE` (preservando el actual solo al editar), programas habilitados y universidades/carreras activas y elegibles.
  - Modal de confirmación al eliminar documentos requeridos, `min`/`max` dinámicos y validación cronológica cliente en las 5 fechas, acceso a **Ver detalle** en `BORRADOR` para lectores, `cuposDisponibles` reales en edición, refresco de estado vivo en publicación/drawer, opción `4 MB`, borrador `localStorage` aislado por identificador de usuario y limpiado en `logout.ts`, y alertas ante fallos de catálogos.

### 3. Bloque 3 — Fase 1 (`MS-PLT` y `/administracion/*`)
- **Integridad RBAC y usuarios internos:**
  - `EliminarRolCommandHandler` verifica asignaciones existentes antes de eliminar y `TraductorExcepcionesPersistencia` traduce violación FK PostgreSQL `23503` a `409 Conflict` (`ROL_EN_USO`).
  - `DesactivarUsuarioInternoCommandHandler` / `Usuario` comparan tanto `usuario.Id == actorId` como `usuario.KeycloakSubjectId` (case-insensitive) para impedir auto-desactivación.
  - Los handlers que invocan a Keycloak dentro de operaciones de persistencia agregan compensación explícita ante fallo de commit/persistencia y acotan la duración de la transacción en PostgreSQL.
  - `RolesController` habilita `roles:gestionar` OR `usuarios:asignar_roles` exclusivamente en la lectura `GET /api/v1/roles`.
  - `Rol` protege permisos críticos de gobernanza (`roles:gestionar`, `usuarios:asignar_roles`) en `DIRECCION` contra auto-bloqueo.
- **Máquinas de estados declarativas y contratos internos:**
  - Se introducen `MaquinaEstadosPeriodoAcademico` y `MaquinaEstadosUsuario` en `Domain/` con método privado `TransicionarEstado(...)` y prueba de arquitectura, además del evento simétrico `UsuarioInternoActivado`.
  - `OpcionesSeguridadPlataforma.ExigirAutenticacionContratosInternos` pasa a `true` por defecto (*fail-closed*).
  - Para `IVerificadorUsoPeriodoAcademico`, se evalúa y cablea verificación HTTP real hacia `MS-PRG` cuando la URL del servicio esté configurada (o comportamiento seguro explícito documentado si el contrato remoto no existe todavía).
  - Se sanean textos de excepciones eliminando referencias a `Keycloak`, `RN-PLT-XX`, `MS-PLT` y UUIDs crudos.
- **Frontend `/administracion/*` y navegación PBAC:**
  - `periodo-modal.tsx`: `fechaInicio` deshabilitada cuando el periodo está `VIGENTE`, `maxLength` alineados (`120`/`32`), límites `min`/`max` de fechas y `noValidate`.
  - `calendario-view.tsx`: respeto literal de `estadoActivacion.siguientePeriodoProgramado` (incluido `null`) y banner de solo lectura en filas no editables.
  - `usuarios-internos-view.tsx` y `asignaciones-usuario-modal.tsx`: modo solo lectura completo para usuarios `INACTIVO`, prevención de auto-desactivación y modal de confirmación + estado de carga en **Reactivar**.
  - `roles-view.tsx`: bloqueo del switch 2FA en los 6 roles sistema protegidos, validación de permisos no vacíos, confirmación al revocar permisos/2FA y refresco completo desde servidor tras actualizar.
  - `AdministracionSubnav`, `Topbar`, `/administracion/page.tsx` y `middleware.ts`: filtrado PBAC real por `calendario:gestionar|activar_periodo`, `roles:gestionar` y `usuarios:asignar_roles`.
  - Las 12 alertas `<ProblemAlert />` de `/administracion/*` usan `humanizarErrorServidor` y `ocultarMetadatosTecnicos`, eliminando enums en mayúsculas y UUIDs en `title`.

## Risks / Trade-offs

- **[Cambio a fail-closed en 2FA / `programa_ids` / contratos internos puede romper pruebas existentes]** → Ajustar únicamente las fábricas de prueba o claims de los tests afectados para reflejar el contrato de seguridad real, sin degradar el valor por defecto de producción.
- **[Diferencias entre zona horaria del servidor (UTC) y `America/Caracas` en `MS-PRG` y frontend]** → Centralizar la conversión en utilidades únicas en ambos lados y cubrir explícitamente casos de borde mismo día y cambio de fecha nocturno con relojes fijos.
- **[Compensación parcial ante fallos de red con Keycloak en `MS-PLT`]** → Encapsular la compensación en `try/catch` con registro estructurado y pruebas unitarias/integración con dobles que simulen fallo de persistencia tras llamada exitosa a Keycloak.
- **[Complejidad acumulada al editar 3 microservicios y frontend en una sola PR]** → Ejecutar estrictamente en 3 bloques cerrados y verificados de principio a fin (`MS-POS` → `MS-PRG` → `MS-PLT`), revisando **todas** las fábricas `WebApplicationFactory<Program>` de `MS-POS` antes de pasar al siguiente bloque.
- **[Contratos de `IVerificadorUsoPeriodoAcademico` en `MS-PLT` hacia `MS-PRG`]** → Si `MS-PRG` no expone aún un endpoint interno de conteo por `periodoAcademicoId`, registrar explícitamente el puerto y fallback fail-safe configurable en vez de inventar un contrato remoto no especificado.
