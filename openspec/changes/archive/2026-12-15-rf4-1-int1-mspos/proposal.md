# Proposal: Validación Automática de Reglas Básicas de Elegibilidad (HU 4.1 / RF-04, DEC-02, DEC-05, DEC-09, RN-POS-08, C8)

## Why

Actualmente, cuando un postulante envía formalmente su borrador (HU 3.3), la postulación nace en `RECIBIDA` pero todavía no transiciona automáticamente a `EN_VERIFICACION` ni ejecuta el motor de reglas básicas de elegibilidad (`RF-04`) sobre los datos estructurados del perfil contra los criterios de la convocatoria (`MS-PRG`) y la regla de no doble beneficio (`MS-BEC`). Esto impide descartar automáticamente los expedientes no viables antes de la revisión documental (HU 3.4) y del comité evaluador.

## What Changes

- **Dominio (`Ascenso.Postulaciones.Domain`):**
  - Nuevos enums `CodigoReglaElegibilidad` (`UniversidadConvenioVigente`, `CarreraElegible`, `CondicionAcademica`, `PromedioMinimo`, `EdadRango`, `TopeIngresoFamiliar`, `NoDobleBeneficio`) y `ResultadoElegibilidad` (`Elegible`, `NoElegible`).
  - Nuevo Value Object `DetalleReglaEvaluada` (`Codigo`, `Cumple`, `EsExcluyente`, `ValorEsperado`, `ValorObtenido`, `Mensaje`).
  - Nueva entidad inmutable `VerificacionElegibilidad` (hereda de `EntidadInmutable`, con campos preparados para anulación en HU 4.3: `AnuladaPorCoordinador`, `CoordinadorAnuladorId`, `JustificacionAnulacion`, `FechaAnulacion`).
  - Propiedad opcional `DateOnly? FechaNacimiento` y método `CalcularEdadEn(DateTimeOffset fechaReferenciaUtc)` en `Postulante` (retrocompatible).
  - Servicio de dominio puro `MotorElegibilidadBasica` que evalúa las 7 reglas estructuradas y construye `VerificacionElegibilidad`.
  - Método `Postulacion.AplicarVerificacionElegibilidad(...)` que ejecuta `RECIBIDA → EN_VERIFICACION` y dictamina: `→ NO_ELEGIBLE` (`REGLA_ELEGIBILIDAD`) si falla alguna regla excluyente; permanece en `EN_VERIFICACION` (`Aprobada`) si `requiereRevisionDocumentalPrevia = true`; o transiciona `→ EN_EVALUACION` si `requiereRevisionDocumentalPrevia = false`.
  - Nuevos eventos de dominio `PostulacionDictaminadaNoElegibleEvento` y `PostulacionElegibleParaEvaluacionEvento`, más extensión de `IPublicadorEventosPostulacion`.
- **Aplicación (`Ascenso.Postulaciones.Application`):**
  - Integración síncrona y *fail-closed* (`503`) de `MotorElegibilidadBasica` + `ICatalogoAcademicoClient` dentro de `EnviarPostulacionCommandHandler` en la misma transacción `IUnitOfWork` (manteniendo el bloqueo previo `422 DOBLE_BENEFICIO` de HU 3.3 — Opción A — y registrando también `NO_DOBLE_BENEFICIO` en `VerificacionElegibilidad`).
  - Nueva consulta `ObtenerVerificacionElegibilidadQuery` y enriquecimiento de `PostulacionDto` con `VerificacionElegibilidadDto` y `DetalleReglaEvaluadaDto`.
  - Soporte opcional de `FechaNacimiento` en `RegistrarPostulanteCommand` y `PostulanteDto`.
- **Infraestructura (`Ascenso.Postulaciones.Infrastructure`):**
  - Persistencia PostgreSQL para `postulaciones.verificaciones_elegibilidad`, `postulaciones.detalles_reglas_evaluadas` y columna anulable `fecha_nacimiento` (`date`) en `postulantes`.
  - Migración EF Core `VerificacionElegibilidadAutomatica`, actualización de `PostulacionRepository` y publicadores.
- **API (`Ascenso.Postulaciones.Api`):**
  - Nuevo endpoint `GET /api/v1/postulaciones/{postulacionId:guid}/verificacion-elegibilidad` (postulante propietario o `COORDINADOR_PROGRAMA`).
  - Campo opcional `FechaNacimiento` en `RegistrarPostulanteRequest`.

## Capabilities

### New Capabilities

- Ninguna capacidad raíz nueva; extiende `ms-pos/postulaciones`.

### Modified Capabilities

- `ms-pos/postulaciones`: agrega el motor síncrono de reglas básicas de elegibilidad (`RF-04`), la persistencia inmutable de `VerificacionElegibilidad`, las transiciones automáticas `RECIBIDA → EN_VERIFICACION → {NO_ELEGIBLE | EN_VERIFICACION | EN_EVALUACION}`, la política *fail-closed* `503` y la publicación de eventos de dictamen.

## Impact

- Alcance exclusivo en `Apps/services/ms-postulaciones/` (`Domain`, `Application`, `Infrastructure`, `Api` y proyectos de prueba).
- No modifica `MS-PRG`, `MS-BEC` ni módulos de otros integrantes.
- Actualiza pruebas existentes de HU 3.3 que esperan estado `RECIBIDA` tras el envío para reflejar la transición síncrona `RECIBIDA → EN_VERIFICACION` / `EN_EVALUACION` / `NO_ELEGIBLE` exigida por HU 4.1.
