# Bitácora: `rf4-3-int1-mspos` (HU 4.3 — Anulación Excepcional de Dictamen de No Elegibilidad por el Coordinador)

- **Fecha:** 2026-12-15
- **Rama:** `feature/hu-4.3-mspos-anulacion-excepcional-elegibilidad` (base: `origin/develop` `195506f`)
- **Microservicio:** `ms-postulaciones` (`MS-POS`)
- **Requerimientos:** `RF-04`, `DEC-09`, `RN-POS-06`, `RN-POS-08`, `RN-PLT-01`, `RF-29`, `RF-35`, `RF-39`

## Resumen de implementación
1. **Dominio:**
   - Creadas `TransicionPostulacionInvalidaException` (`409 TRANSICION_INVALIDA`), `ConflictoInteresAnulacionElegibilidadException` (`403`), `ProgramaNoAutorizadoAnulacionException` (`403`) y `SegundoFactorRequeridoException` (`401`).
   - Creada entidad inmutable `HistorialEstadoPostulacion` y evento `ElegibilidadAnuladaPorExcepcionEvento`.
   - Agregados `VerificacionElegibilidad.AnularPorCoordinador` y `Postulacion.AnularElegibilidad` (`NO_ELEGIBLE → EN_VERIFICACION` sin re-ejecutar el motor automático, avanzando a `EN_EVALUACION` solo si `!requiereRevisionDocumentalPrevia`).
2. **Aplicación:**
   - Creado caso de uso `AnularElegibilidadCommand` + `AnularElegibilidadCommandValidator` (`400 JUSTIFICACION_REQUERIDA`) + `AnularElegibilidadCommandHandler` con control de conflicto de interés (`403`), alcance `programa_ids` (`403`), concurrencia optimista (`CONCURRENCY_CONFLICT`), `IConvocatoriasClient` fail-closed (`503`), auditoría RF-35 y eventos de integración.
   - Agregado `ElegibilidadAnuladaPorExcepcionPayload` sobre `EventoIntegracion<T>` y `PuedeAnularElegibilidad` en `VerificacionElegibilidadDto`.
3. **Infraestructura:**
   - Configurada tabla `historial_estados_postulacion` (`HistorialEstadoPostulacionConfiguracion`) con migración `20261215211520_HistorialEstadoPostulacionAnulacion`.
   - Implementado `PublicarElegibilidadAnuladaPorExcepcionAsync` en `PublicadorEventosPostulacionMassTransit` y `PublicadorEventosPostulacionSinOperacion`.
   - Verificadas pruebas reales en PostgreSQL (persistencia y concurrencia optimista real) y `MassTransit.TestFramework`.
4. **API y Verificación Integral:**
   - Expuesto `POST /api/v1/postulaciones/{postulacionId}/anular-elegibilidad` (sin OTP) con política `AnulacionElegibilidad` (`COORDINADOR_PROGRAMA` o `DIRECCION`), soporte de `programa_ids` y validación 2FA configurable (`Seguridad:Validar2FaEnAnulacion`).
   - Auditadas las 18 configuraciones de fábrica en `IntegrationTests` y actualizadas aserciones HTTP y OpenAPI en `SwaggerApiTests`.
   - Verificado en `Release`: `dotnet restore --locked-mode` EXIT 0, `dotnet format --verify-no-changes` EXIT 0, compilación con `TreatWarningsAsErrors=true` (0 advertencias, 0 errores), `2,498/2,498` pruebas superadas (`11` Architecture, `855` Domain, `723` Application, `909` Integration) y `openspec validate rf4-3-int1-mspos --strict` válido.
