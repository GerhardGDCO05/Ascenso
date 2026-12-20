# Bitácora: `rf4-2-int1-mspos` (HU 4.2 — Visualización y Notificación del Resultado de Elegibilidad al Postulante)

- **Fecha:** 2026-12-15
- **Rama:** `feature/hu-4.2-mspos-visualizacion-notificacion-elegibilidad` (base: `origin/develop` `f309267`)
- **Microservicio:** `ms-postulaciones` (`MS-POS`)
- **Requerimientos:** `RF-04`, `RF-29` (lado emisor `MS-POS`), `RF-32` (enlace de consultas), `DEC-09`, `DDD §6.1`

## Resumen de implementación
1. **Dominio:**
   - Creada `AccesoVerificacionElegibilidadDenegadoException` (`403 Forbidden`, código `ACCESO_VERIFICACION_ELEGIBILIDAD_DENEGADO`).
   - Sanitizado `PostulacionDictaminadaNoElegibleEvento` eliminando montos socioeconómicos y composición familiar (`EventId` UUIDv7, `CodigosReglasIncumplidas`, `ResumenSinPii`, `UrlAccion`, `PermiteConsultaMensajeria`, `VersionAgregado`).
   - Pulidos los textos legibles en español de `valorObtenido` para universidad y carrera en `MotorElegibilidadBasica`.
2. **Aplicación:**
   - Enriquecido `VerificacionElegibilidadDto` y `PostulacionMapeador` con `EstadoPostulacion`, `CausaNoElegibilidad`, `ReglasIncumplidas` (solo excluyentes incumplidas), `MensajeEstadoPostulante`, `PuedeConsultarFundacion` y `UrlCanalConsultas`.
   - Creados `EventoIntegracion<T>` y `PostulacionDictaminadaNoElegiblePayload` (alineado con `ms-becas` y DDD §6.1).
   - Actualizado `ObtenerVerificacionElegibilidadQueryHandler` para rechazar con `403 Forbidden` a usuarios no titulares sin rol administrativo autorizado.
   - Sanitizado el detalle de auditoría RF-35 en `EnviarPostulacionCommandHandler`.
3. **Infraestructura:**
   - Agregados `MassTransit` y `MassTransit.RabbitMQ` a `Ascenso.Postulaciones.Infrastructure.csproj` con actualización de `packages.lock.json`.
   - Creados `OpcionesMensajeria` y `PublicadorEventosPostulacionMassTransit` con registro condicional según `Mensajeria:Habilitada` (`false` por defecto en CI/tests) y prueba en memoria `PublicadorEventosPostulacionMassTransitTests` con `MassTransit.TestFramework`.
4. **API y Verificación Integral:**
   - Actualizado `PostulacionesController` para autorizar al titular y a roles internos administrativos (`COORDINADOR_PROGRAMA`, `DIRECCION`, `AUDITOR_INTERNO`, `AUDITOR_EXTERNO`), bloqueando con `403` a otros postulantes y `MIEMBRO_COMITE`.
   - Actualizados `PostulacionesControllerTests` y `SwaggerApiTests`.
   - Verificado en `Release`: `dotnet restore --locked-mode` EXIT 0, `dotnet format --verify-no-changes` EXIT 0, compilación con `TreatWarningsAsErrors=true` (0 advertencias, 0 errores), `2,464/2,464` pruebas superadas (`11` Architecture, `847` Domain, `709` Application, `897` Integration) y `openspec validate rf4-2-int1-mspos --strict` válido.
