# Bitácora: `rf5-int1-mspos` (HU 5 — Retiro Voluntario de Postulación)

- **Fecha:** 2026-12-15
- **Rama:** `feature/hu-5-mspos-retiro-voluntario-postulacion` (base: `origin/develop` `48dba3d`)
- **Microservicio:** `ms-postulaciones` (`MS-POS`)
- **Requerimientos:** `RF-05`, `RN-POS-02`, `Tabla 3.1`, `RF-29`, `RF-30`, `RF-35`, `C1`

## Resumen de implementación
1. **Dominio:**
   - Creada `AccesoRetiroPostulacionDenegadoException` (`403 ACCESO_RETIRO_POSTULACION_DENEGADO`) para bloquear terceros no titulares.
   - Creado `PostulacionRetiradaVoluntariamenteEvento` (hereda de `EventoDominio`, `EventId` UUIDv7, sin PII socioeconómica) y agregado `PublicarPostulacionRetiradaVoluntariamenteAsync` a `IPublicadorEventosPostulacion`.
   - Implementado `Postulacion.RetirarVoluntariamente(...)` (`RECIBIDA` o `EN_VERIFICACION` → `RETIRADA`, `409 TRANSICION_INVALIDA` en cualquier otro estado), conservando íntegros documentos y dictámenes e insertando una entrada inmutable en `HistorialEstadoPostulacion`. Decisión confirmada (Interpretación A / `RN-POS-02`): retiro definitivo para la convocatoria sin alterar índices únicos.
2. **Aplicación:**
   - Agregado indicador `PuedeRetirar` en `PostulacionDto` (`true` únicamente en `RECIBIDA` y `EN_VERIFICACION`) y constante `AccionPostulacionRetirada` en `EventoAuditoriaRevisionDocumental`.
   - Creado `PostulacionRetiradaVoluntariamentePayload` sobre `EventoIntegracion<T>` (`AccionEsperada = "NOTIFICAR_RETIRO_POSTULACION_Y_CERRAR_PLAZOS"`, `cerrarPlazosVigilados = true`, cero PII).
   - Creado `RetirarPostulacionCommand` + Validator + Handler con titularidad estricta (`403`), sin OTP ni justificación obligatoria, control de concurrencia optimista (`409 CONCURRENCY_CONFLICT`) y publicación best-effort de auditoría e integración.
3. **Infraestructura:**
   - Implementado `PublicarPostulacionRetiradaVoluntariamenteAsync` en `PublicadorEventosPostulacionMassTransit` y `PublicadorEventosPostulacionSinOperacion` (`EventId 5001`).
   - Verificadas pruebas reales en PostgreSQL (`RetiroPostulacionPostgreSqlTests`: persistencia íntegra + concurrencia real frente a `AprobarDocumento`) y en `MassTransit.Testing` (`PublicadorEventosPostulacionMassTransitTests`).
4. **API y Verificación Integral:**
   - Expuesto `POST /api/v1/postulaciones/{postulacionId:guid}/retirar` en `PostulacionesController` con `RetirarPostulacionRequest` opcional y cobertura HTTP en `PostulacionesControllerTests` + OpenAPI en `SwaggerApiTests`.
   - Auditadas las 18 configuraciones de fábrica en `IntegrationTests`.
   - Verificado en `Release`: `dotnet restore --locked-mode` EXIT 0, `dotnet format --verify-no-changes` EXIT 0, compilación con `TreatWarningsAsErrors=true` (0 advertencias, 0 errores), `2,531/2,531` pruebas superadas (`11` Architecture, `864` Domain, `738` Application, `918` Integration) y `openspec validate rf5-int1-mspos --strict` válido.
