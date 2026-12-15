# Propuesta: HU 5 — Retiro Voluntario de Postulación (`MS-POS` — RF-05)

## Why
Un postulante debe poder cancelar oficialmente su participación en una convocatoria antes del inicio de la etapa de evaluación (`RECIBIDA` o `EN_VERIFICACION`) mediante una confirmación explícita sin fricción (sin OTP ni justificación obligatoria), dejando el expediente en estado terminal e irreversible `RETIRADA` (Interpretación A alineada con `RN-POS-02`), conservando íntegros sus documentos, dictamen de elegibilidad e historial de estados para trazabilidad y reportería histórica (`RF-05`, `RF-29`, `RF-30`, `RF-35`, `C1`).

## What Changes
- **Dominio (`Ascenso.Postulaciones.Domain`):**
  - Nueva excepción `AccesoRetiroPostulacionDenegadoException` (`403 ACCESO_RETIRO_POSTULACION_DENEGADO`) para bloquear intentos de retiro por terceros no titulares.
  - Nuevo evento de dominio `PostulacionRetiradaVoluntariamenteEvento` (hereda de `EventoDominio`, con `EventId` UUIDv7 y sin PII socioeconómica) y método `PublicarPostulacionRetiradaVoluntariamenteAsync` en `IPublicadorEventosPostulacion`.
  - Método `Postulacion.RetirarVoluntariamente(Guid usuarioPostulanteId, DateTimeOffset ahora, string? motivoOpcional = null)`:
    - Solo permitido en `RECIBIDA` o `EN_VERIFICACION` (`409 TRANSICION_INVALIDA` en `EN_EVALUACION`, `NO_ELEGIBLE`, `OTORGADA`, `RECHAZADA` o `RETIRADA`).
    - Transiciona al estado terminal `RETIRADA`, registra la entrada inmutable en `HistorialEstadoPostulacion`, conserva intactos documentos y verificación en modo solo lectura, incrementa `Version` y emite `PostulacionRetiradaVoluntariamenteEvento`.
- **Aplicación (`Ascenso.Postulaciones.Application`):**
  - Agrega indicador `bool PuedeRetirar` en `PostulacionDto` (`Estado is Recibida or EnVerificacion`) para el Criterio 1.
  - Agrega constante `AccionPostulacionRetirada` en `EventoAuditoriaRevisionDocumental` y contrato `PostulacionRetiradaVoluntariamentePayload` sobre `EventoIntegracion<T>`.
  - Crea caso de uso `RetirarPostulacionCommand` + Validator + Handler (titularidad estricta `403`, sin OTP ni justificación obligatoria, concurrencia optimista `409 CONCURRENCY_CONFLICT`, auditoría RF-35 y publicación del evento asíncrono).
- **Infraestructura (`Ascenso.Postulaciones.Infrastructure`):**
  - Implementa `PublicarPostulacionRetiradaVoluntariamenteAsync` en `PublicadorEventosPostulacionMassTransit` y `PublicadorEventosPostulacionSinOperacion`.
  - No requiere migración EF Core (`RETIRADA` y `historial_estados_postulacion` ya existen en PostgreSQL).
- **API (`Ascenso.Postulaciones.Api`):**
  - Expone `POST /api/v1/postulaciones/{postulacionId:guid}/retirar` (`[Authorize]`, body opcional `RetirarPostulacionRequest`) y actualiza `PostulacionesControllerTests` y `SwaggerApiTests`.

## Decisión de Negocio (Interpretación A — `RN-POS-02`)
- El retiro voluntario es definitivo para esa convocatoria: la restricción única `(postulante_id, convocatoria_id)` se mantiene intacta (`409 POSTULACION_DUPLICADA` si intenta volver a postular en el mismo ciclo), pudiendo postular únicamente en convocatorias futuras.

## Alcance
- Exclusivo a `Apps/services/ms-postulaciones/`. No modifica `MS-PRG`, `MS-BEC`, `MS-PLT`, `MS-AUD` ni módulos del Integrante 2.
