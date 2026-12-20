# Diseño Técnico: HU 4.3 — Anulación Excepcional de Dictamen de No Elegibilidad (`MS-POS`)

## 1. Precondiciones y Transición de Estados (`DEC-09` / `RN-POS-08`)
- `Postulacion.AnularElegibilidad(string justificacion, bool requiereRevisionDocumentalPrevia, Guid actorId, DateTimeOffset ahora)`:
  1. Valida `Estado == EstadoPostulacion.NoElegible && CausaNoElegibilidad == CausaNoElegibilidad.ReglaElegibilidad`; de lo contrario lanza `TransicionPostulacionInvalidaException` (`409 TRANSICION_INVALIDA`). Esto bloquea explícitamente `DOCUMENTACION_NO_SUBSANADA` y cualquier estado distinto de `NO_ELEGIBLE`.
  2. Obtiene `UltimaVerificacionElegibilidad`; si no existe o ya fue anulada (`AnuladaPorCoordinador`), lanza `TransicionPostulacionInvalidaException` (`409 TRANSICION_INVALIDA`).
  3. Valida `justificacion.Trim().Length >= 10` (respaldado además en FluentValidation con `400 JUSTIFICACION_REQUERIDA`).
  4. Marca en `VerificacionElegibilidad`: `AnuladaPorCoordinador = true`, `CoordinadorAnuladorId = actorId`, `JustificacionAnulacion = justificacionLimpia`, `FechaAnulacion = ahoraUtc`.
  5. Transiciona `Estado`: `NO_ELEGIBLE → EN_VERIFICACION`, `EstadoElegibilidadAutomatica = EstadoElegibilidadAutomatica.AnuladaPorExcepcion`, `CausaNoElegibilidad = null`, registra `HistorialEstadoPostulacion(Id, NO_ELEGIBLE, EN_VERIFICACION, justificacionLimpia, actorId, ahoraUtc)` y actualiza auditoría (`Version++`). **Nunca** re-ejecuta `MotorElegibilidadBasica`.
  6. Registra `ElegibilidadAnuladaPorExcepcionEvento` (sin PII socioeconómica, con `EventId` UUIDv7, `UrlAccion = "/postulaciones/{Id}/verificacion-elegibilidad"`).
  7. Compuerta documental posterior:
     - Si `requiereRevisionDocumentalPrevia == true`: permanece en `EN_VERIFICACION` esperando la revisión documental (HU 3.4); cuando todos los obligatorios estén en `APROBADO`, `AprobarDocumento` la avanzará a `EN_EVALUACION`.
     - Si `requiereRevisionDocumentalPrevia == false`: transiciona `EN_VERIFICACION → EN_EVALUACION`, registra una segunda entrada en `HistorialEstadoPostulacion(Id, EN_VERIFICACION, EN_EVALUACION, "Elegibilidad anulada por excepción en convocatoria sin revisión documental previa.", actorId, ahoraUtc)` y registra `PostulacionElegibleParaEvaluacionEvento`.

## 2. Seguridad, RBAC, `programa_ids`, 2FA y Conflicto de Interés
- **RBAC:** política `PoliticasAutorizacionElegibilidad.AnulacionElegibilidad` exigiendo rol `COORDINADOR_PROGRAMA` o `DIRECCION`.
- **Conflicto de interés (`RN-POS-06` / `RF-39`):** consulta `IVerificadorConflictoInteresDecisor.TieneConflictoEnPostulacionesAsync(postulacion.ConvocatoriaId, actorId, [postulacion.Id])`; si es `true`, lanza `ConflictoInteresAnulacionElegibilidadException` (`403 CONFLICTO_INTERES_ANULACION_ELEGIBILIDAD`).
- **Alcance de programa (`programa_ids`):** si el actor tiene rol `COORDINADOR_PROGRAMA` (y no es `DIRECCION`) y el JWT contiene claims `programa_ids`, verifica que `postulacion.ProgramaBecaId` esté incluido; si no, lanza `ProgramaNoAutorizadoAnulacionException` (`403 PROGRAMA_NO_AUTORIZADO`). `DIRECCION` actúa como rol delegado con alcance institucional.
- **2FA (`RN-PLT-01`):** controlado por `OpcionesSeguridadElegibilidad.Validar2FaEnAnulacion` (`Seguridad:Validar2FaEnAnulacion`, `false` por defecto para compatibilidad con fixtures sin claim `amr`, `true` en entornos con Keycloak 2FA). Cuando está activo, verifica claim `amr` (`otp`/`totp`/`mfa`) o `acr` (`urn:ascenso:loa:2fa`/`aal2`/`2fa`); si falta, lanza `SegundoFactorRequeridoException` (`401 SEGUNDO_FACTOR_REQUERIDO`). No requiere OTP transaccional.

## 3. Concurrencia Optimista (`C1`) y Persistencia
- `AnularElegibilidadCommand` acepta `int? VersionEsperada = null`. Si viene informada y `postulacion.Version != command.VersionEsperada.Value`, lanza `ExcepcionConflictoConcurrencia("...", "CONCURRENCY_CONFLICT")` (`409 CONCURRENCY_CONFLICT`).
- Ante dos peticiones simultáneas sobre el mismo expediente en PostgreSQL, `PostulacionesDbContext.GuardarCambiosAsync` captura `DbUpdateConcurrencyException` sobre la columna `version` de `Postulacion` y el handler traduce la excepción a `409 CONCURRENCY_CONFLICT`.
- Nueva tabla `postulaciones.historial_estados_postulacion` (`id` UUIDv7 PK, `postulacion_id` UUID FK cascade, `estado_anterior` varchar(30), `estado_nuevo` varchar(30), `motivo` varchar(1000), `usuario_actor_id` UUID, `correlacion_id` UUID, `fecha_cambio` timestamptz) con `CHECK` sobre los 7 estados oficiales del PRD.
