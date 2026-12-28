# Contrato de Consumo de Hitos del Postulante y Becario en `MS-PLT` (`RF-29`, `RF-30`, `RN-PLT-06`)

> **Responsable:** Integrante 5. **Productores:** `MS-POS` y `MS-BEC`. **Consumidor:** `MS-PLT` (BC-08 Comunicaciones).

## 1. Topología RabbitMQ / MassTransit

`MS-PLT` declara dos colas propias, con `ConfigureConsumeTopology = false`, y las enlaza a los exchanges de los productores. Reintento exponencial (8 intentos, 2 s a 2 min); los datos inválidos (`ArgumentException`, `NotificacionComiteInvalidaException`) no se reintentan.

| Cola `MS-PLT`              | Exchange enlazado                                         | Productor | Formato                                                      |
| :------------------------- | :-------------------------------------------------------- | :-------- | :----------------------------------------------------------- |
| `ms-plt.hitos-postulacion` | `Ascenso.Postulaciones:PostulacionRecibida`               | `MS-POS`  | Evento de dominio plano                                      |
| `ms-plt.hitos-postulacion` | `Ascenso.Postulaciones:DocumentoPostulacionRechazado`     | `MS-POS`  | Evento de dominio plano                                      |
| `ms-plt.hitos-postulacion` | `Ascenso.Postulaciones:DocumentoPostulacionSubsanado`     | `MS-POS`  | Evento de dominio plano                                      |
| `ms-plt.hitos-postulacion` | `Ascenso.Postulaciones:SubsanacionDocumentalReabierta`    | `MS-POS`  | Evento de dominio plano                                      |
| `ms-plt.hitos-postulacion` | `Ascenso.Postulaciones:PostulacionElegibleParaEvaluacion` | `MS-POS`  | Evento de dominio plano                                      |
| `ms-plt.hitos-postulacion` | `Ascenso.Postulaciones:PostulacionDictaminadaNoElegible`  | `MS-POS`  | `EventoIntegracion<PostulacionDictaminadaNoElegiblePayload>` |
| `ms-plt.hitos-becario`     | `Ascenso.Becas:HechoHistorialBecario`                     | `MS-BEC`  | `EventoIntegracion<T>`                                       |
| `ms-plt.hitos-becario`     | `Ascenso.Becas:OfertaBecaEmitida`                         | `MS-BEC`  | `EventoIntegracion<T>`                                       |
| `ms-plt.hitos-becario`     | `Ascenso.Becas:DesembolsoConfirmadoConOTP`                | `MS-BEC`  | `EventoIntegracion<T>`                                       |
| `ms-plt.hitos-becario`     | `Ascenso.Becas:DesembolsoFallido`                         | `MS-BEC`  | `EventoIntegracion<T>`                                       |
| `ms-plt.hitos-becario`     | `Ascenso.Becas:RenovacionBecaSolicitada`                  | `MS-BEC`  | `EventoIntegracion<T>`                                       |
| `ms-plt.hitos-becario`     | `Ascenso.Becas:DesembolsosBecaReanudados`                  | `MS-BEC`  | `EventoIntegracion<T>`                                       |
| `ms-plt.hitos-becario`     | `Ascenso.Becas:DesembolsosBecaSuspendidos`                  | `MS-BEC`  | `EventoIntegracion<T>`                                       |

`MS-POS` fija los nombres de exchange con `SetEntityName` en su configuración de bus; el contenido de los mensajes no cambia.

## 2. Destinatario

- El `PostulanteId` se traduce al usuario de Keycloak buscando el atributo `postulante_id` (Keycloak Admin de `MS-PLT`). La bandeja `GET /api/v1/notificaciones/mias` filtra por el `sub` de ese usuario.
- Si ningún usuario tiene aún ese atributo, `MS-PLT` consulta a `MS-POS` `GET /internal/v1/postulantes/{postulanteId}/usuario` (scope `postulaciones.internal.read`), que responde `{ postulanteId, usuarioId }` o `404`. Con ese `usuarioId` (`sub`) entrega el aviso y registra `postulante_id` en Keycloak, sin sobrescribir un valor distinto ni borrar otros atributos. Desde el siguiente inicio de sesión el token incluye el claim, que usan `MS-BEC` (propiedad del becario) y la asignación del rol `BECARIO`.
- Si `MS-POS` no responde, el hito se reintenta (no se registra el evento). Si `MS-POS` conoce al dueño pero Keycloak no, el aviso llega a la bandeja con advertencia `USUARIO_SIN_CORREO`.
- Si no se resuelve, la notificación se guarda con el `PostulanteId`, el correo queda `FALLIDA` y se registra la advertencia `USUARIO_NO_RESUELTO`.
- La tabla `plataforma.expedientes_destinatario` guarda el titular de cada postulación y beca para los eventos que solo traen `PostulacionId` o `BecaId`. Si aún no existe, se lanza `ExpedienteDestinatarioNoProyectadoException` y el bus reintenta.

## 3. Matriz de efectos

| Evento                                                       | Notificación (`TipoHitoNotificacion`, prioridad)              | Plazo vigilado                                                                                                   |
| :----------------------------------------------------------- | :------------------------------------------------------------ | :--------------------------------------------------------------------------------------------------------------- |
| `PostulacionRecibida`                                        | `POSTULACION_RECIBIDA` (`NORMAL`)                             | —                                                                                                                |
| `DocumentoPostulacionRechazado`                              | `DOCUMENTO_POSTULACION_RECHAZADO` (`ALTA`)                    | Abre `SUBSANACION_DOCUMENTAL` (referencia: documento)                                                            |
| `DocumentoPostulacionSubsanado`                              | —                                                             | Cierra `SUBSANACION_DOCUMENTAL` del documento                                                                    |
| `SubsanacionDocumentalReabierta`                             | `SUBSANACION_DOCUMENTAL_REABIERTA` (`ALTA`)                   | Reprograma o abre `SUBSANACION_DOCUMENTAL` por documento reabierto                                               |
| `PostulacionElegibleParaEvaluacion`                          | `POSTULACION_ELEGIBLE` (`NORMAL`)                             | —                                                                                                                |
| `PostulacionDictaminadaNoElegible`                           | `POSTULACION_NO_ELEGIBLE` (`ALTA`)                            | —                                                                                                                |
| `OfertaBecaEmitida`                                          | `OFERTA_BECA_EMITIDA` (`ALTA`)                                | Abre `ACEPTACION_OFERTA` (referencia: oferta)                                                                    |
| `HechoHistorialBecario` `BECA` → `ACTIVA`                    | `BECA_ACTIVADA`, o `BECA_REACTIVADA` si venía de `SUSPENDIDA` | Abre `ENTREGA_REPORTE_ACADEMICO` y `SOLICITUD_RENOVACION` con las fechas del calendario del programa en `MS-PRG` |
| `HechoHistorialBecario` `BECA` → `SUSPENDIDA`                | `BECA_SUSPENDIDA` (`ALTA`)                                    | —                                                                                                                |
| `HechoHistorialBecario` `BECA` → `RENOVADA`                  | `BECA_RENOVADA` (`NORMAL`)                                    | Cierra `SOLICITUD_RENOVACION`                                                                                    |
| `HechoHistorialBecario` `BECA` → `REVOCADA` / `CONCLUIDA`    | `BECA_FINALIZADA` (`ALTA` si revocada)                        | Cierra todos los plazos pendientes de la beca                                                                    |
| `HechoHistorialBecario` `OFERTA_BECA` (respondida o anulada) | —                                                             | Cierra `ACEPTACION_OFERTA`                                                                                       |
| `HechoHistorialBecario` `COMPROMISO_BECARIO` → `RECHAZADO`   | `COMPROMISO_BECARIO_RECHAZADO` (`ALTA`)                       | —                                                                                                                |
| `DesembolsoConfirmadoConOTP`                                 | `DESEMBOLSO_CONFIRMADO` (`NORMAL`)                            | —                                                                                                                |
| `DesembolsoFallido`                                          | `DESEMBOLSO_FALLIDO` (`ALTA`)                                 | —                                                                                                                |
| `RenovacionBecaSolicitada`                                   | —                                                             | Cierra `SOLICITUD_RENOVACION`                                                                                    |
| `DesembolsosBecaReanudados` | — | Cierra la revisión por `suspensionId` |
| `DesembolsosBecaSuspendidos` | — | Abre la revisión por `suspensionId` solo con fecha |

Toda notificación lleva `accionEsperada` y `urlAccion` (`/mis-postulaciones/{id}`, `/mis-ofertas`, `/mis-becas` o `/mi-perfil`) y nunca incluye montos ni datos personales. Cada evento se deduplica por `eventId` en `plataforma.eventos_integracion_procesados`.

## 4. Fechas de `MS-PRG`

| Dato                               | Endpoint interno (`programas:leer`)                                                                                |
| :--------------------------------- | :----------------------------------------------------------------------------------------------------------------- |
| Fecha límite del reporte académico | `GET internal/v1/programas/{programaId}/periodos/{periodoId}/calendario-academico` → `fechaLimiteReporteAcademico` |
| Fin de la ventana de renovación    | `GET internal/v1/programas/{programaId}/periodos/{periodoId}/siguiente` → `ventana.ventanaRenovacionFin`           |

Si `MS-PRG` está apagado o no responde, la notificación se entrega igual y el plazo no se registra.

## 5. Recordatorios (`RF-30`)

El job `EnviarRecordatoriosPreventivosJob` barre los plazos pendientes de `SUBSANACION_DOCUMENTAL`, `ACEPTACION_OFERTA`, `ENTREGA_REPORTE_ACADEMICO`, `SOLICITUD_RENOVACION` y `REVISION_SUSPENSION` y envía `RECORDATORIO_PLAZO_BECARIO` (`ALTA` a 2 días o menos) en los días configurados por programa (7 y 2 por defecto). Es idempotente por `(tipoPlazo, referenciaId, destinatario, días)` en `plataforma.registros_recordatorio`.

Configuración (2FA + `mensajeria:atender_postulaciones`):

- `GET api/v1/programas/{programaBecaId}/configuracion-recordatorios`: todos los tipos.
- `GET/PUT api/v1/programas/{programaBecaId}/configuracion-recordatorios/{tipoPlazo}` con `evaluacion-comite`, `subsanacion-documental`, `aceptacion-oferta`, `entrega-reporte-academico`, `solicitud-renovacion` o `revision-suspension`. Un valor desconocido responde `404 TIPO_PLAZO_NO_ENCONTRADO`.


## 6. Revisión de suspensión de desembolsos (RF-21, tarea 3.8)

Acuerdo funcional confirmado por el solicitante el 2026-12-28 en nombre del equipo de MS-PLT.
Los dos eventos usan el sobre v1 y las claves `becaId`, `suspensionId`, `programaBecaId` y
`periodoAcademicoId`. El aviso inmediato sigue correspondiendo a `HechoHistorialBecario`.

- `DesembolsosBecaSuspendidos` abre un único plazo por suspensión si `fechaRevisionProgramada` es una fecha vigente en Caracas. Si falta o es nula, no abre plazo, incluida la suspensión asociada a una pausa.
- MS-PLT resuelve el titular desde la proyección de la beca y el atributo `postulante_id` en Keycloak. Si falta la proyección o la identidad, el consumidor pide reintento sin confirmar el evento. Un programa o período contradictorio se rechaza.
- `DesembolsosBecaReanudados` cierra el plazo asociado sin consultar identidad. El cierre permanece registrado incluso si llega primero. La deduplicación usa `eventId` y una clave lógica por beca, suspensión y operación.
- El barrido comprueba de nuevo el plazo dentro del bloqueo de la suspensión. La unicidad por referencia, destinatario y anticipación impide otro recordatorio en el mismo intervalo. La acción conduce a `/mis-becas`, sin datos bancarios ni motivos libres.

Aplicar `20261228061213_AgregarRevisionSuspension` antes de desplegar el consumidor. El entorno requiere RabbitMQ, Keycloak Admin, SMTP y el trabajo de Hangfire habilitados para el envío automático. Un retroceso de esquema requiere tratar antes las filas del nuevo tipo, sin borrar el historial.

## Revisión de pausa de beca · RF-27

La cola `ms-plt.hitos-becario` recibe `Ascenso.Becas:PausaBecaAprobada` y `Ascenso.Becas:BecaReactivadaTrasPausa` v1. Ambos sobres de MS-BEC identifican la pausa en `aggregateId` y el payload en `pausaId`. También incluyen `becaId` y un `suspensionId` distinto. El expediente de beca aporta programa, periodo y postulante. El resolvedor de identidad obtiene el usuario. La reactivación no consulta Keycloak.

La aprobación abre un plazo del tipo existente `REVISION_SUSPENSION`, referenciado por **pausaId** y con fecha obligatoria `fechaRevisionObligatoria`. Se aplican los días configurados para revisión de suspensión. La suspensión técnica no aporta fecha. Su reanudación no cierra el plazo de la pausa. Solo la reactivación de la pausa lo cierra. Las claves de Inbox `REVISION_PAUSA:{ALTA|CIERRE}:{becaId:N}:{pausaId:N}` distinguen los dos hechos y conservan el cierre si llega primero. La revisión no envía otro aviso de cambio de estado.

Se requiere la migración `20261228061213_AgregarRevisionSuspension`. Ver [prueba RabbitMQ, Mailpit y aceptación](../ms-bec/evidencia-rf27.md).
