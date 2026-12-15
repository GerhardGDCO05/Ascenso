# Propuesta: HU 4.3 — Anulación Excepcional de Dictamen de No Elegibilidad por el Coordinador (`MS-POS`)

## Why
En casos límite o errores justificables del filtro automático (`RF-04`), un coordinador de programa sin conflicto de interés (o Dirección, en caso de delegación) debe poder anular excepcionalmente un dictamen `NO_ELEGIBLE` (causa `REGLA_ELEGIBILIDAD`) sin que el motor automático vuelva a descartar el expediente, devolviéndolo a `EN_VERIFICACION` con justificación obligatoria ($\ge 10$ caracteres), historial inmutable de transiciones de estado (`HistorialEstadoPostulacion`), control de concurrencia optimista y notificación/auditoría asíncrona (`ElegibilidadAnuladaPorExcepcion`).

## What Changes
- **Dominio (`Ascenso.Postulaciones.Domain`):**
  - Nueva entidad inmutable `HistorialEstadoPostulacion` (`historial_estados_postulacion`).
  - Nuevas excepciones: `TransicionPostulacionInvalidaException` (`409 TRANSICION_INVALIDA`), `ConflictoInteresAnulacionElegibilidadException` (`403 CONFLICTO_INTERES_ANULACION_ELEGIBILIDAD`), `ProgramaNoAutorizadoAnulacionException` (`403 PROGRAMA_NO_AUTORIZADO`), `SegundoFactorRequeridoException` (`401 SEGUNDO_FACTOR_REQUERIDO`).
  - Método `VerificacionElegibilidad.AnularPorCoordinador(Guid coordinadorId, string justificacion, DateTimeOffset ahora)`.
  - Método `Postulacion.AnularElegibilidad(string justificacion, bool requiereRevisionDocumentalPrevia, Guid actorId, DateTimeOffset ahora)` (con colección `HistorialEstados`, transición `NO_ELEGIBLE → EN_VERIFICACION` sin re-ejecutar `MotorElegibilidadBasica`, y si `!requiereRevisionDocumentalPrevia` avance posterior `EN_VERIFICACION → EN_EVALUACION`).
  - Evento de dominio `ElegibilidadAnuladaPorExcepcionEvento` y método `PublicarElegibilidadAnuladaPorExcepcionAsync` en `IPublicadorEventosPostulacion`.
- **Aplicación (`Ascenso.Postulaciones.Application`):**
  - Caso de uso `AnularElegibilidadCommand` + `AnularElegibilidadCommandValidator` (`400 JUSTIFICACION_REQUERIDA`) + `AnularElegibilidadCommandHandler` (verificación de conflicto de interés `403`, alcance `programa_ids`, concurrencia optimista `409 CONCURRENCY_CONFLICT`, `IConvocatoriasClient` fail-closed `503`, auditoría RF-35 y publicación de evento).
  - Contrato de integración `ElegibilidadAnuladaPorExcepcionPayload` sobre `EventoIntegracion<T>`.
  - Indicador `PuedeAnularElegibilidad` en `VerificacionElegibilidadDto` (Criterio 1) y DTO `HistorialEstadoPostulacionDto` en `PostulacionDto`.
- **Infraestructura (`Ascenso.Postulaciones.Infrastructure`):**
  - Configuración EF Core `HistorialEstadoPostulacionConfiguracion` (`historial_estados_postulacion`), relación en `PostulacionConfiguracion`, `DbSet<HistorialEstadoPostulacion>`, `.Include(p => p.HistorialEstados)` en `PostulacionRepository` y nueva migración EF Core `HistorialEstadoPostulacionAnulacion`.
  - Publicación de `ElegibilidadAnuladaPorExcepcion` en `PublicadorEventosPostulacionMassTransit` y `PublicadorEventosPostulacionSinOperacion`.
- **API (`Ascenso.Postulaciones.Api`):**
  - Política `AnulacionElegibilidad` (`COORDINADOR_PROGRAMA` o `DIRECCION`), soporte de validación de claim `programa_ids` y opción configurable `Seguridad:Validar2FaEnAnulacion` (`RN-PLT-01`).
  - Endpoint `POST /api/v1/postulaciones/{postulacionId:guid}/anular-elegibilidad` (sin OTP) y actualización de `SwaggerApiTests` y `PostulacionesControllerTests`.

## Alcance
- Exclusivo a `Apps/services/ms-postulaciones/`. No modifica `MS-PRG`, `MS-BEC`, `MS-PLT`, `MS-AUD` ni módulos del Integrante 2.
