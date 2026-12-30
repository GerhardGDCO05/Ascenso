# Contrato del modelo de seguimiento académico de MS-BEC

`ReporteAcademico` registra el rendimiento de una beca por periodo. Además de
los campos del DDD, acepta `horasServicioCumplidas` opcional. Cuando el valor
es positivo, exige `urlComprobanteServicio` como referencia estable del proveedor de archivos y
`hashComprobanteServicioSha256` de 64 caracteres hexadecimales. El binario no
se guarda en PostgreSQL. Si la política exige horas y el reporte no las
declara, la evaluación falla cerrada; cero horas declaradas se evalúan como
incumplimiento cuando el mínimo es positivo.

Las referencias admiten `gs://` para Google Cloud Storage y `file://` o una
URL HTTP(S) estable del almacenamiento local. Se rechazan parámetros de
consulta y fragmentos para no persistir enlaces firmados temporales.

`EvaluacionPermanencia` es una entidad hija de `ReporteAcademico`. Compara las
cuatro condiciones del snapshot de la oferta: promedio mínimo, materias
aprobadas mínimas, máximo de materias reprobadas y horas de servicio por
periodo. Cada resultado conserva condición, valor requerido, valor obtenido y
si se cumple. Con todas las condiciones satisfechas no recomienda ninguna
consecuencia; en caso contrario recomienda la consecuencia configurada en el
snapshot. La recomendación no cambia por sí sola el estado de la beca.

La decisión del coordinador registra el motivo y el siguiente paso visible
para el becario. Una consecuencia confirmada queda pendiente de aplicación
hasta que el caso de uso ejecute el cambio correspondiente; el modelo distingue
`consecuenciaRecomendada` de `consecuenciaAplicada`. El reporte no se puede
aprobar sin evaluación confirmada. Los valores de consecuencia compartidos en RF-25 son
`LLAMADO_ATENCION`, `SUSPENSION` y `REVOCACION`, según el
[acuerdo de consumo](evidencia-rf25.md#aceptación-funcional-de-rf-25).
Cualquier valor nuevo requiere revisión con ambos consumidores.

La API expone `POST /api/v1/becas/{becaId}/reportes-academicos` con formulario
multipart y `POST /api/v1/becas/{becaId}/reportes-academicos/{reporteId}/evaluaciones`
para coordinación con 2FA. La decisión explícita del coordinador usa
`POST /api/v1/becas/{becaId}/reportes-academicos/{reporteId}/evaluaciones/confirmacion`
con `confirmar`, `motivoDecision` y `siguientePasoBecario`; exige el mismo rol,
2FA y alcance sobre la beca. La carga exige PDF de hasta 5 MB, firma `%PDF-` y
SHA-256 coincidente; el becario debe ser dueño de la beca. La evaluación exige
alcance sobre el programa. Las consultas de reporte y evaluación verifican la
misma propiedad o alcance antes de devolver datos.

La fecha límite se obtiene de `CalendarioAcademicoPrograma` del programa y
periodo. La solicitud de registro no puede proporcionarla. Si MS-PRG no la
publica, MS-BEC responde `422 CONFIGURACION_PROGRAMA_NO_DISPONIBLE` y no guarda
el reporte. Las condiciones se evalúan contra el snapshot inmutable de la
oferta, aunque MS-PRG cambie después su configuración.

`ReporteAcademicoEntregado` anuncia cada entrega sin datos personales ni
calificaciones; `AlertaReporteAcademicoTardio` se emite solo cuando la fecha
de recepción supera la fecha límite y solicita a MS-PLT alertar a la
coordinación del programa. La [prueba RF-24](evidencia-rf24.md) verificó la alerta,
el acuse al usuario resuelto por Keycloak y el cierre del plazo en MS-PLT.

`EvaluacionPermanenciaRegistrada` anuncia el resultado y la consecuencia
recomendada sin publicar calificaciones ni datos socioeconómicos.
`ConsecuenciaPermanenciaAplicada` se emite solo al aplicar la consecuencia
confirmada. El llamado de atención conserva su trazabilidad en
`EvaluacionPermanencia`, la auditoría de `ReporteAcademico` y el evento. Según
el DDD, `HistorialEstadoBeca` registra únicamente transiciones de estado de
beca, oferta o compromiso; una suspensión o revocación académica se registra
allí al ejecutar su transición real. La entrega repetida con igual
`Idempotency-Key` y contenido devuelve la respuesta anterior sin ejecutar de
nuevo el comando ni encolar otro evento.

## Entrega universitaria

El otorgamiento conserva la universidad de la adjudicación verificada con
MS-POS y MS-PRG. La sucesora conserva ese origen. La migración
`20261228071732_UniversidadOrigenBeca` deja el dato nulo para expedientes
anteriores. Hasta verificar su origen, solo el becario titular puede reportar
sobre esos expedientes. Con origen conocido, ambas fuentes deben respetarlo.

En `/becas/reportes`, el enlace universitario utiliza
`GET /api/v1/becas/reportes-academicos/destino?codigoBeca={codigo}` con el
código exacto (1 a 20 caracteres). Devuelve únicamente `becaId`,
`programaBecaId`, `periodoAcademicoId` y `universidadAliadaId`. Un código
inexistente o sin autorización recibe el mismo `403`. El rol por sí solo no da
acceso a listados, notas o documentos del estudiante.

La consulta y el POST requieren identidad universitaria verificable y
[validación S2S](../ms-prg/vinculo-programa-universidad.md). Con
`Clientes:Programas:UsaServiceToken` y `VinculoUniversidadContratoConfirmado`
habilitados, se comprueban ambos identificadores, programa activo, universidad
activa, convenio vigente, vínculo y enlace individual si se asignó. Sin vínculo
o sin habilitación se devuelve `403`. Ante fallo técnico o respuesta ilegible
se devuelve `503`. El POST comprueba de nuevo la autorización antes de subir
el archivo. Un `usuarioEnlaceId` nulo explícito admite enlace institucional.
Omitir esa propiedad no autoriza la entrega.

El calendario requiere token de servicio y la compuerta
`Clientes:Programas:CalendarioAcademicoContratoConfirmado`. Un calendario
oficial identificado sin fecha o un `404` impide el registro con `422`.
Una respuesta incoherente o un fallo técnico produce `503`. En la transacción
se bloquea la beca, se valida su periodo y estado (`ACTIVA` o `SUSPENDIDA`)
y se impide un segundo reporte del mismo periodo (`409` con otra clave).
El titular y la coordinación con alcance consultan el reporte mediante
`GET /api/v1/becas/{becaId}/reportes-academicos/{reporteId}`.

## Permanencia y consecuencias de RF-25

En el formulario, el PDF de notas se envía como `archivo` y `hashSha256`.
Si hay un mínimo de servicio, se declara `horasServicioCumplidas`, incluso
cuando sea cero. Con horas positivas el portal adjunta otro PDF mediante
`archivoServicio` y `hashComprobanteServicioSha256`. Cada PDF tiene límite
de 5 MB y hash propio. El contrato conserva la opción de referencia estable
`urlComprobanteServicio` con su hash en lugar del segundo archivo. Se
rechaza mezclar las dos representaciones. Si falla la operación, se retiran
los archivos subidos en ese intento.

Bajo `/api/v1/becas/{becaId}/reportes-academicos/{reporteId}`, los POST
requieren `Idempotency-Key`, coordinación con alcance de programa y 2FA.

| Operación | Resultado |
| --- | --- |
| POST `/evaluaciones` | Compara las cuatro condiciones congeladas al otorgar. El resultado queda pendiente de decisión. |
| POST `/evaluaciones/confirmacion` | Registra decisión, motivo y siguiente paso. Para confirmar suspensión o revocación, el motivo debe tener al menos diez caracteres tras recortarlo. |
| POST `/consecuencia` | Aplica una sola vez la consecuencia recomendada y confirmada. Rechaza una evaluación sin consecuencia, rechazada o ya aplicada. |
| GET `/evaluacion` | Devuelve al titular o equipo autorizado las condiciones con sus valores y el siguiente paso, incluso después de suspender o revocar. |

La revocación solicita a MS-PLT la operación `REVOCAR_BECA` sobre `BECA`,
vinculada al ID de beca y al SHA-256 de su ID sin guiones, una barra vertical
y la justificación recortada. El primer intento lleva `codigoOtp` y
`X-Autorizacion-OTP-Id`. Si se pierde la respuesta, se consulta el consumo
por clave. El portal permite recuperar sin reenviar código y el trabajo de
conciliación conserva el autor original. Una operación financiera pendiente
impide ejecutar operaciones incompatibles sobre la misma beca.

La suspensión deja las cuotas programadas suspendidas y la revocación cancela
las cuotas que corresponden. En recuperación se consulta el acuse de MS-PRG
por clave y se valida contra el movimiento antes de confirmar localmente.
El llamado no requiere movimiento. Véanse los [recorridos de RF-25](evidencia-rf25.md).

## Informe de retorno tras una pausa

La entrega ordinaria se mantiene limitada a una por beca y periodo. Una suspensión vigente de tipo `PAUSA_APLAZAMIENTO` admite una entrega de retorno posterior a la aprobación, con una constancia diferente de las anteriores de ese periodo. Se conserva el historial y se evalúa la nueva evidencia para la reactivación. La consulta de permanencia para renovar toma el reporte más reciente.

El detalle autorizado de la beca incorpora `suspensionVigente.tipoSuspension`. El portal del becario usa ese dato para permitir la entrega durante una pausa aprobada. Se mantienen los controles de titularidad, universidad, calendario y evidencia en el servicio.
