# Bitácora: `rf4-1-int1-mspos` (HU 4.1 — Validación Automática de Reglas Básicas de Elegibilidad)

- **Fecha:** 2026-12-15
- **Rama:** `feature/hu-4.1-mspos-validacion-automatica-elegibilidad` (base: `origin/develop` `7926a3b`)
- **Microservicio:** `ms-postulaciones` (`MS-POS`)
- **Requerimientos:** `RF-04`, `DEC-02`, `DEC-05`, `DEC-09`, `RN-POS-08`, `C8`

## Resumen de implementación
1. **Dominio:**
   - Agregados `CodigoReglaElegibilidad` (7 reglas estructuradas), `ResultadoElegibilidad`, `DetalleReglaEvaluada` (`ValueObject`), `VerificacionElegibilidad` (`EntidadInmutable`), `MotorElegibilidadBasica` y los eventos `PostulacionDictaminadaNoElegibleEvento` / `PostulacionElegibleParaEvaluacionEvento`.
   - Incorporado `DateOnly? FechaNacimiento` opcional y `CalcularEdadEn(...)` en `Postulante`.
   - Agregado `AplicarVerificacionElegibilidad(...)` en `Postulacion` cumpliendo los 7 estados oficiales del PRD (`RECIBIDA` -> `NO_ELEGIBLE` / `EN_VERIFICACION` / `EN_EVALUACION`).
2. **Aplicación:**
   - Integrado `MotorElegibilidadBasica` de forma síncrona y fail-closed (`503` ante indisponibilidad de `MS-PRG` o `MS-BEC`) en `EnviarPostulacionCommandHandler`, conservando la validación previa `422 DOBLE_BENEFICIO` (Opción A).
   - Agregados DTOs (`VerificacionElegibilidadDto`, `DetalleReglaEvaluadaDto`), acción de auditoría `VERIFICACION_ELEGIBILIDAD_DICTAMINADA`, soporte opcional de `FechaNacimiento` en `RegistrarPostulanteCommand` y consulta `ObtenerVerificacionElegibilidadQuery`.
3. **Infraestructura:**
   - Mapeadas columnas `fecha_nacimiento` (`date`), tabla `verificaciones_elegibilidad` y tabla hija `detalles_reglas_evaluadas` con migración `20261215190248_VerificacionElegibilidadAutomatica`.
   - Actualizado `PostulacionRepository` (`.Include(p => p.VerificacionesElegibilidad)`) y `PublicadorEventosPostulacionSinOperacion`.
4. **API y Verificación Integral:**
   - Expuesto `GET /api/v1/postulaciones/{postulacionId}/verificacion-elegibilidad` y `FechaNacimiento` opcional en `POST /api/v1/postulantes`.
   - Auditadas las 18 configuraciones de fábrica en `IntegrationTests` y actualizadas aserciones HTTP y OpenAPI en `SwaggerApiTests`.
   - Verificado en `Release` con `TreatWarningsAsErrors=true`: `2,454/2,454` pruebas superadas (`11` Architecture, `845` Domain, `705` Application, `893` Integration), `dotnet format --verify-no-changes` en EXIT 0 y `openspec validate rf4-1-int1-mspos --strict` válido.
