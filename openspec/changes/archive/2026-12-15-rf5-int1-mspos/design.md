# Diseño Técnico: HU 5 — Retiro Voluntario de Postulación (`MS-POS` — RF-05)

## 1. Reglas de Estado y Conservación Histórica (`RF-05` / Tabla 3.1)
- `Postulacion.RetirarVoluntariamente(Guid usuarioPostulanteId, DateTimeOffset ahora, string? motivoOpcional = null)`:
  1. Valida `usuarioPostulanteId != Guid.Empty`.
  2. Valida `Estado is EstadoPostulacion.Recibida or EstadoPostulacion.EnVerificacion`; en cualquier otro estado (`EnEvaluacion`, `NoElegible`, `Otorgada`, `Rechazada`, `Retirada`) lanza `TransicionPostulacionInvalidaException` (`409 TRANSICION_INVALIDA`).
  3. Registra `estadoAnterior = Estado`, cambia `Estado = EstadoPostulacion.Retirada` (estado terminal e irreversible `RETIRADA → [*]`).
  4. Conserva intactos `_documentos` (permanecen congelados/solo lectura), `_verificacionesElegibilidad` y todos los datos del expediente (jamás elimina físicamente registros ni archivos).
  5. Agrega una entrada inmutable en `_historialEstados` (`estadoAnterior -> RETIRADA`, `motivo = string.IsNullOrWhiteSpace(motivoOpcional) ? "Retiro voluntario confirmado por el postulante." : motivoOpcional.Trim()`, `usuarioPostulanteId`, `ahoraUtc`).
  6. Llama `ActualizarAuditoria(usuarioPostulanteId, ahoraUtc)` incrementando `Version` para control de concurrencia optimista (`C1`).
  7. Emite `PostulacionRetiradaVoluntariamenteEvento` (sin PII socioeconómica, con `EventId` UUIDv7, `EstadoAnterior`, `VersionAgregado = Version`, `FechaRetiroUtc`).

## 2. Titularidad (`403 Forbidden`) y Fricción Mínima
- `RetirarPostulacionCommandHandler`:
  1. Valida `PostulacionId != Guid.Empty` y que `Motivo`, si se envía, no supere 500 caracteres (opcional; sin justificación obligatoria ni OTP).
  2. Obtiene `usuarioId = _usuarioActual.ObtenerUsuarioIdRequerido()`.
  3. Carga `postulacion = await _postulacionRepository.ObtenerParaActualizarPorIdAsync(command.PostulacionId, cancellationToken) ?? throw new PostulacionNoEncontradaException();` (`404`).
  4. Carga `postulante = await _postulanteRepository.ObtenerPorUsuarioIdAsync(usuarioId, cancellationToken)`. Si `postulante is null || postulacion.PostulanteId != postulante.Id`, lanza `AccesoRetiroPostulacionDenegadoException` (`403 ACCESO_RETIRO_POSTULACION_DENEGADO`) — bloqueando a otros postulantes, coordinadores, evaluadores y cualquier rol ajeno al titular.
  5. Si `command.VersionEsperada.HasValue && postulacion.Version != command.VersionEsperada.Value`, lanza `ExcepcionConflictoConcurrencia("...", "CONCURRENCY_CONFLICT")` (`409 CONCURRENCY_CONFLICT`).
  6. Invoca `postulacion.RetirarVoluntariamente(usuarioId, ahora, command.Motivo)` y persiste en `_unitOfWork.GuardarCambiosAsync(cancellationToken)` traduciendo `ExcepcionConflictoConcurrencia` a código `"CONCURRENCY_CONFLICT"` (`409`).
  7. Post-commit (best-effort): publica `EventoAuditoriaRevisionDocumental` (`POSTULACION_RETIRADA_VOLUNTARIAMENTE`) y `PostulacionRetiradaVoluntariamenteEvento` (envuelto en `EventoIntegracion<PostulacionRetiradaVoluntariamentePayload>` en MassTransit con `AccionEsperada = "NOTIFICAR_RETIRO_POSTULACION_Y_CERRAR_PLAZOS"`).

## 3. Indicador de UI (`PuedeRetirar`) y Endpoint REST
- `PostulacionDto` incluye `bool PuedeRetirar` calculado en `PostulacionMapeador`: `postulacion.Estado is EstadoPostulacion.Recibida or EstadoPostulacion.EnVerificacion` (así la UI muestra `"Retirar postulación"` solo cuando aplica y lo oculta en `EN_EVALUACION`, `NO_ELEGIBLE`, `OTORGADA`, `RECHAZADA` y `RETIRADA`).
- Endpoint: `POST /api/v1/postulaciones/{postulacionId:guid}/retirar` (`[Authorize]`), con `[FromBody] RetirarPostulacionRequest? request = null` para permitir tanto cuerpo vacío como `{ versionEsperada, motivo }`.
