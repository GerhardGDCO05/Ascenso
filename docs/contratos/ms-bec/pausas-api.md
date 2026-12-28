# API de pausas de beca (RF-27)

La solicitud requiere rol `BECARIO` y propiedad sobre la beca. Evaluación y
reactivación requieren rol `COORDINADOR_PROGRAMA`, segundo factor y alcance
sobre el programa de la beca asociada a la pausa.

| Operación | Ruta | Cuerpo | Respuesta |
| :--- | :--- | :--- | :--- |
| Solicitar | `POST /api/v1/becas/{becaId}/pausas` | `multipart/form-data`: `tipoPausa` (`PAUSA` o `APLAZAMIENTO`), `motivo`, `fechaInicio`, `fechaFinEstimada`, `duracionPeriodosSolicitada`, `archivo` PDF y `hashSha256` | `201` con `pausaId` y `numeroSolicitud` |
| Evaluar | `POST /api/v1/pausas/{pausaId}/evaluacion` | JSON: `aprobar`, `justificacionDictamen`, `fechaRevisionObligatoria` al aprobar | `200` con dictamen e identificador de suspensión si se aprobó |
| Reactivar | `POST /api/v1/pausas/{pausaId}/reactivacion` | JSON: `reporteAcademicoId`, `justificacion` | `200` con identificador de suspensión reactivada |

El soporte debe ser un PDF de hasta 5 MB con firma `%PDF-` y hash SHA-256
coincidente. MS-BEC genera el número de solicitud y elimina el archivo subido
si el comando falla. Las respuestas `400`, `403` y `409` identifican datos
inválidos, falta de autorización y conflicto de estado, respectivamente.
Antes de registrar la solicitud, MS-BEC consulta el periodo académico actual
de MS-PLT y comprueba que esté activo y coincida con el periodo vigente de la
beca. Una respuesta ausente, incoherente o una falla de MS-PLT produce `503`
sin persistir la pausa ni publicar sus eventos. La evaluación y la reactivación
continúan sobre la solicitud registrada y sus validaciones propias.
La solicitud y la primera aprobación consultan la [política de MS-PRG](politica-pausas.md). Al aprobar o reactivar, un fallo de MS-PRG devuelve 503 sin confirmar la transición. La intención conserva la clave, el cuerpo y la identidad original para recuperar la operación. Una reactivación requiere un reporte de la misma beca y periodo entregado después de aprobar la pausa y con evaluación favorable confirmada. El plazo usa la fecha de revisión del dictamen dentro del intervalo solicitado. Ver [evidencia de RF-27](evidencia-rf27.md).
