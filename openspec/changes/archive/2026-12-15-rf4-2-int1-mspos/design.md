# Diseño Técnico: HU 4.2 — Visualización y Notificación del Resultado de Elegibilidad (`MS-POS`)

## 1. Separación de Datos: Portal Autenticado vs. Evento Asíncrono
- **Dentro del portal (`GET /api/v1/postulaciones/{postulacionId}/verificacion-elegibilidad`):**
  - El postulante titular autenticado (y los roles administrativos autorizados de la Fundación) reciben `VerificacionElegibilidadDto` con el desglose completo:
    - `EstadoPostulacion` y `CausaNoElegibilidad` vigentes del agregado `Postulacion` (refleja de inmediato `NO_ELEGIBLE`, `EN_VERIFICACION`, `EN_EVALUACION` o una futura anulación en HU 4.3).
    - `ReglasEvaluadas` (las 7 reglas estructuradas) y `ReglasIncumplidas` (subconjunto `EsExcluyente == true && !Cumple`, vacío cuando el dictamen es favorable).
    - Cada `DetalleReglaEvaluadaDto` conserva `Codigo`, `Cumple`, `EsExcluyente`, `ValorEsperado`, `ValorObtenido` y `Mensaje` en español claro y legible.
    - `MensajeEstadoPostulante`: mensaje positivo y sin rechazo cuando `EstadoPostulacion` es `EN_VERIFICACION` o `EN_EVALUACION`; mensaje explicativo con orientación al canal de consultas (`RF-32`) cuando es `NO_ELEGIBLE` por `REGLA_ELEGIBILIDAD`.
    - `PuedeConsultarFundacion` (`true` cuando `NO_ELEGIBLE` por `REGLA_ELEGIBILIDAD`) y `UrlCanalConsultas` (`"/postulaciones/{postulacionId}/consultas"` cuando aplica).
- **Fuera del portal (RabbitMQ -> `MS-PLT` -> correo/notificación):**
  - `PostulacionDictaminadaNoElegibleEvento` (Dominio) y `EventoIntegracion<PostulacionDictaminadaNoElegiblePayload>` (Aplicación/Infraestructura) **excluyen por diseño** `ValorObtenido`, `ValorEsperado`, montos de ingreso y datos familiares.
  - Solo incluyen: `eventId` (UUIDv7), `occurredAt`, `correlationId`, `producer = "ms-postulaciones"`, `aggregateId`, `aggregateVersion`, `accionEsperada = "NOTIFICAR_POSTULACION_NO_ELEGIBLE"`, y en `payload`: `postulacionId`, `codigoPostulacion`, `postulanteId`, `convocatoriaId`, `causaNoElegibilidad`, `codigosReglasIncumplidas`, `resumenSinPii`, `urlAccion = "/postulaciones/{postulacionId}/verificacion-elegibilidad"`, `permiteConsultaMensajeria = true`, `urlCanalConsultas = "/postulaciones/{postulacionId}/consultas"`, `fechaDictamenUtc`.
  - Además, el evento de auditoría `EventoAuditoriaRevisionDocumental` (`VERIFICACION_ELEGIBILIDAD_DICTAMINADA`) registra únicamente el resultado/códigos de regla incumplidos sin montos socioeconómicos.

## 2. Control de Acceso (`403 Forbidden` vs `404 Not Found`)
- `ObtenerVerificacionElegibilidadQuery(Guid PostulacionId, bool PermitirAccesoAdministrativo = false)`:
  1. Busca la postulación por `PostulacionId`. Si no existe -> `PostulacionNoEncontradaException` (`404 POSTULACION_NO_ENCONTRADA`).
  2. Si `!PermitirAccesoAdministrativo`, busca el `Postulante` del usuario autenticado. Si no existe o `postulacion.PostulanteId != postulante.Id` -> lanza `AccesoVerificacionElegibilidadDenegadoException` (`403 ACCESO_VERIFICACION_ELEGIBILIDAD_DENEGADO`).
  3. Si la postulación existe y el usuario está autorizado pero aún no tiene dictamen -> `PostulacionNoEncontradaException` (`404`).
- En `PostulacionesController`:
  - `PermitirAccesoAdministrativo` es `true` únicamente si el usuario posee alguno de los roles administrativos internos autorizados de la Fundación: `COORDINADOR_PROGRAMA`, `DIRECCION`, `AUDITOR_INTERNO`, `AUDITOR_EXTERNO`.
  - Un usuario con rol `MIEMBRO_COMITE` (evaluador), `ADMIN_FINANCIERO` o cualquier otro postulante no titular recibe **`403 Forbidden`**.

## 3. Publicación MassTransit / RabbitMQ Condicional (Opción A)
- Se agrega `OpcionesMensajeria` (`Seccion = "Mensajeria"`, `Habilitada = false` por defecto) y `PublicadorEventosPostulacionMassTransit : IPublicadorEventosPostulacion` en `Infrastructure/Adapters/Mensajeria/`.
- En `Infrastructure/DependencyInjection.cs`:
  - Si `Mensajeria:Habilitada == true`: registra `AddMassTransit` con `UsingRabbitMq` y vincula `IPublicadorEventosPostulacion` a `PublicadorEventosPostulacionMassTransit`.
  - Si `Mensajeria:Habilitada == false` (o ausente): mantiene `PublicadorEventosPostulacionSinOperacion` sin abrir conexiones RabbitMQ, garantizando pruebas rápidas y deterministas en CI.
- Las pruebas en `IntegrationTests/Mensajeria/PublicadorEventosPostulacionMassTransitTests.cs` usan `MassTransit.TestFramework` (`AddMassTransitTestHarness`) para verificar el contrato publicado real en memoria sin requerir broker externo.
