# Identidad e integraciones HTTP de MS-BEC

> **Estado:** contrato de consumo de MS-BEC alineado y aceptado contra el realm
> compartido. La validación formal de MS-PLT/Identidad, el enrolamiento TOTP,
> los tokens reales y los ocho escenarios HTTP están registrados en [`acta-validacion-identidad-2026-12-28.md`](./acta-validacion-identidad-2026-12-28.md).
> Esta documentación no implica cambios en otros microservicios.

## Token de usuario y claims

La API valida access tokens JWT de Keycloak. Los nombres de claims son
configurables en `Autorizacion`; los valores predeterminados que consume MS-BEC
son:

| Claim | Tipo/uso | Responsable |
| :--- | :--- | :--- |
| `roles` | Uno o más roles de realm. MS-BEC reconoce los nueve roles base: `DIRECCION`, `COORDINADOR_PROGRAMA`, `MIEMBRO_COMITE`, `ADMIN_FINANCIERO`, `AUDITOR_INTERNO`, `AUDITOR_EXTERNO`, `ENLACE_UNIVERSIDAD`, `POSTULANTE` y `BECARIO`. | Keycloak / MS-PLT |
| `postulante_id` | UUID de la persona propietaria; requerido para autorizar como postulante/becario. | MS-PLT |
| `programa_ids` | Lista de UUIDs de programas habilitados para el coordinador. `DIRECCION` tiene alcance global. | MS-PLT |
| `acr` | Nivel de autenticación estándar de Keycloak 26. MS-BEC no exige un valor personalizado; el realm emite normalmente `"1"`. | Keycloak / MS-PLT |
| `amr` | Lista de métodos de autenticación. Para los seis roles internos con 2FA, la evidencia operativa es la presencia conjunta de `password` y `totp`. | Keycloak / MS-PLT |
| `permissions` | Permisos PBAC heredados de los roles de realm, con valores `recurso:accion`; MS-BEC los usa para autorizar operaciones. | Keycloak / MS-PLT |
| `aud` | Audiencias del receptor. Los tokens dirigidos a MS-BEC deben incluir `ascenso-api` y, cuando corresponda al cliente, `ms-bec`. | Keycloak / MS-PLT |
| `client_id` | Identidad del cliente que emitió el token S2S; se valida para llamadas internas. | Keycloak / MS-PLT |
| `scope` | Scopes concedidos al cliente; las llamadas internas requieren el scope acordado por el endpoint. | Keycloak / MS-PLT |

MS-BEC acepta claims multivaluados como valores repetidos, lista separada por
espacios/comas o arreglo JSON. Si falta `postulante_id` o un alcance de
programa, la autorización falla cerrada. La API responde `401
SEGUNDO_FACTOR_REQUERIDO` cuando un rol administrativo no presenta evidencia
de 2FA, y `403 PERMISO_DENEGADO` cuando el usuario no tiene propiedad o
alcance.

Para entregar como `ENLACE_UNIVERSIDAD`, MS-BEC requiere un único `sub` y
un único `universidad_id` válidos, la universidad de origen de la beca y
el [vínculo vigente de MS-PRG](../ms-prg/vinculo-programa-universidad.md).
Si existe un enlace individual, su identificador debe coincidir con `sub`.
El formulario por sí solo nunca acredita el vínculo. El realm versionado incluye
el atributo de valor único editable solo por administración y los mappers
de `ascenso-web` y `ms-bec`. En entornos existentes se debe aplicar la
configuración y verificar el token antes de habilitar la integración. Véase [RF-24](seguimiento-academico.md#entrega-universitaria).

El estándar de permisos define nueve roles base. Solo los seis roles internos
`DIRECCION`, `COORDINADOR_PROGRAMA`, `MIEMBRO_COMITE`, `ADMIN_FINANCIERO`,
`AUDITOR_INTERNO` y `AUDITOR_EXTERNO` exigen segundo factor, evidenciado por
`amr` con `password` y `totp` (el `acr` estándar puede ser `"1"`);
`POSTULANTE`, `BECARIO` y `ENLACE_UNIVERSIDAD` no lo exigen por defecto. La
configuración final del realm, sus mappers y el enrolamiento TOTP pertenecen a
MS-PLT/identidad y requieren validación conjunta.

MS-PLT/Identidad es responsable de emitir los tokens, mantener el catálogo PBAC
y sus asignaciones, administrar los usuarios y credenciales TOTP, y publicar
los clientes/audiencias S2S. MS-BEC solo valida los claims recibidos, el
alcance, la audiencia y la evidencia de segundo factor; no administra el realm
ni asigna roles.

La configuración compartida está en `deploy/keycloak/ascenso-realm.json` y el
fixture local se genera con `scripts/generar-realm-local.py --check`. El
formato vigente usa `acr: "1"` y `amr` como evidencia de TOTP; el formato de
`programa_ids`, los mappers del access token y los tokens emitidos en el entorno
deben quedar registrados en el acta de validación S2S.

## Service Token para llamadas internas

MS-BEC obtiene tokens mediante OAuth 2.0 Client Credentials usando el cliente
confidencial `ms-bec-internal`. Sus tokens pueden incluir los scopes
`becas.internal.read`, `postulaciones.internal.read`,
`postulaciones.internal.write` y las audiencias `ascenso-api` y `ms-bec`, según
el destino. El receptor interno valida `client_id`, `aud` y `scope`; las
llamadas no deben usar un token de usuario ni exponer el secreto del cliente.

### Matriz compartida de clientes y audiencias

La siguiente matriz reproduce la convención del estándar de realm. Es una
referencia de contrato para que cada propietario configure y pruebe su cliente;
no significa que MS-BEC pueda crear clientes o asignar permisos en Keycloak.

| Cliente | Propietario/uso | Audiencias emitidas | Scopes relevantes |
| :--- | :--- | :--- | :--- |
| `ascenso-web` | Cliente de usuario | `ascenso-api`, `ms-bec` | `ascenso-permissions` |
| `ms-bec` | API pública de MS-BEC | `ascenso-api`, `ms-bec` | `ascenso-permissions` |
| `ms-bec-internal` | MS-BEC hacia MS-PRG, MS-POS y MS-PLT | `ascenso-api`, `ms-bec` | `becas.internal.read`, `postulaciones.internal.read`, `postulaciones.internal.write`, `ascenso-permissions` |
| `ms-pos-internal` | MS-POS hacia servicios internos | `ascenso-api`, `ms-bec` | `becas.internal.read`, `ascenso-permissions` |
| `ms-plt-internal` | MS-PLT hacia servicios internos | `ascenso-api`, `ms-bec` | `postulaciones.internal.read`, `becas.internal.read`, `ascenso-permissions` |
| `ms-prg-internal` | MS-PRG hacia servicios de plataforma | `ascenso-api` | `ascenso-permissions` |

Los clientes de servicio son confidenciales, usan `client_credentials`, no
permiten `password grant` y deben emitir `client_id`, `roles`, `permissions` y
`scope` mediante los mappers aprobados. El secreto se entrega fuera del
repositorio. El fixture local puede habilitar el flujo de demostración mediante
su *overlay*, pero eso no sustituye la configuración del realm compartido.

### Evidencia requerida para cerrar la tarea 1.2

MS-BEC debe conservar el registro de la validación, pero la evidencia la deben
aportar conjuntamente MS-PLT/Identidad y los propietarios de los clientes:

| Campo | Evidencia mínima |
| :--- | :--- |
| Realm | `ascenso`, entorno y URL de autoridad usados |
| Versión | commit/tag o export del realm aplicado |
| Mappers/RBAC | roles, `permissions`, `programa_ids`, `postulante_id`, `acr`/`amr`, scopes y audiencias |
| TOTP | enrolamiento por navegador y re-login con token cuyo `amr` contenga `password` y `totp` |
| Tokens reales | ejemplos no sensibles de cada cliente, con `iss`, `aud`, `client_id`, `scope` y resultado HTTP del consumidor |
| Responsabilidad | fecha, nombre del responsable y aprobación de MS-PLT/Identidad y de los consumidores |

La aceptación conjunta quedó registrada en el acta de validación en vivo del
2026-12-28, con tokens reales, enrolamiento TOTP y resultados HTTP positivos y
negativos. Las tareas posteriores que requieran E2E de negocio con otros
microservicios siguen teniendo sus propias compuertas y no se consideran
cerradas por esta acta.

## MS-POS: consultar adjudicabilidad

MS-BEC consume:

```http
GET /internal/v1/postulaciones/{postulacionId}/adjudicable
Authorization: Bearer <service-token>
X-Correlation-Id: <uuid>
```

Respuesta `200` esperada:

```json
{
  "postulacionId": "uuid",
  "adjudicable": true,
  "programaBecaId": "uuid",
  "periodoAcademicoId": "uuid",
  "universidadAliadaId": "uuid",
  "carreraId": "uuid",
  "postulanteEstudianteId": "uuid",
  "nombreEstudiante": "<nombre>",
  "numeroDocumentoEstudiante": "<documento>",
  "convocatoriaOrigenId": "uuid",
  "motivoNoAdjudicable": null
}
```

`nombreEstudiante` y `numeroDocumentoEstudiante` se usan para generar la carta;
no deben incluirse en eventos ni logs.
MS-BEC obtiene el código oficial del periodo desde `MS-PLT`, compara el
`periodoAcademicoId` devuelto por `MS-POS` con el periodo actual y usa el
`codigo` de MS-PLT para generar la carta y la plantilla de compromiso.
`periodoCodigo` no forma parte de la respuesta requerida a MS-POS.

Respuestas y errores relevantes:

| Respuesta de MS-POS | Tratamiento en MS-BEC |
| :--- | :--- |
| `200`, `adjudicable=true` | Continúa la emisión. |
| `200`, `adjudicable=false` | `422 POSTULACION_NO_ADJUDICABLE`. |
| `404` | `422 POSTULACION_NO_ENCONTRADA`. |
| Timeout, error de red u otra respuesta no exitosa | `503 DEPENDENCIA_NO_DISPONIBLE`. |

El timeout configurado por MS-BEC es de 3 segundos. La respuesta no debe
contener información socioeconómica.

## MS-POS: marcar la postulación como otorgada

Antes de confirmar localmente una oferta, MS-BEC consume:

```http
POST /internal/v1/postulaciones/{postulacionId}/otorgar
Authorization: Bearer <service-token>
Idempotency-Key: otorgar-{ofertaId}
X-Correlation-Id: <uuid>
```

El endpoint no requiere cuerpo. Una respuesta `2xx` confirma la transición
`EN_EVALUACION → OTORGADA`; `409` y `422` se conservan como rechazos de
negocio y timeout, error de red u otra respuesta no exitosa se traducen a
`503 DEPENDENCIA_NO_DISPONIBLE`. Antes de la llamada remota, MS-BEC persiste
una intención con el mismo `ofertaId` y los datos necesarios para reconstruir
la oferta. La intención se escribe en una conexión independiente de la
transacción HTTP y sobrevive si el commit local falla. Una vez preparada,
MS-BEC conserva los documentos y el job mientras la intención está pendiente.

El finalizador confirma primero la reserva de MS-PRG con la misma identidad de
oferta; solo entonces repite `otorgar-{ofertaId}`, guarda beca y Outbox y
elimina la intención en una transacción local. Un job crítico reintenta las
intenciones por páginas. Si la reserva venció o MS-PRG no confirma, conserva
la intención y no crea la beca. La respuesta idempotente de MS-POS y la
resolución de reservas vencidas requieren validación con los equipos dueños.

Ejemplos normativos de MS-POS:

```http
HTTP/1.1 204 No Content
```

Un reintento con la misma clave devuelve `204` sin volver a adjudicar. La
consulta posterior de adjudicabilidad devuelve `200` con la misma postulación
ya otorgada:

```json
{
  "postulacionId": "uuid",
  "adjudicable": false,
  "motivoNoAdjudicable": "POSTULACION_YA_OTORGADA"
}
```

MS-BEC debe tratar esa respuesta como confirmación de la operación original,
no como una nueva adjudicación.

## MS-PRG: consultar condiciones vigentes

Para emitir, MS-BEC consume:

```http
GET /internal/v1/programas/{programaBecaId}/condiciones?carreraId={carreraId}&periodoId={periodoId}
Authorization: Bearer <service-token>
X-Correlation-Id: <uuid>
```

Respuesta `200` esperada:

```json
{
  "programaBecaId": "uuid",
  "carreraId": "uuid",
  "periodoAcademicoId": "uuid",
  "universidadAliadaId": "uuid",
  "codigo": "BECA-DEMO",
  "nombre": "Programa de becas de demostración",
  "duracionPeriodos": 8,
  "permiteAcumulacion": false,
  "requiereCompromisoFirmado": true,
  "estado": "ACTIVO",
  "politicaCobertura": {
    "modalidad": "PARCIAL",
    "porcentajeCobertura": 50.00,
    "montoFijoPeriodo": 0.00,
    "moneda": "USD"
  },
  "condicionesPermanencia": {
    "promedioMinimoRenovacion": 14.00,
    "materiasMinimasAprobadas": 4,
    "maximoMateriasReprobadas": 1,
    "horasServicioPorPeriodo": 80,
    "consecuenciaIncumplimiento": "SUSPENSION"
  },
  "costoMatricula": {
    "costoMatriculaReferenciaId": "uuid",
    "carreraId": "uuid",
    "periodoAcademicoId": "uuid",
    "montoReferenciaMatricula": 1500.00,
    "moneda": "USD",
    "numeroVersion": 2,
    "fechaVigenciaDesde": "2026-01-01",
    "fechaVigenciaHasta": null,
    "estado": "VIGENTE"
  },
  "convenio": {
    "universidadAliadaId": "uuid",
    "convenioId": "uuid",
    "estado": "VIGENTE",
    "fechaFin": "2027-12-31"
  }
}
```

MS-BEC obtiene de esta respuesta toda la configuración necesaria para emitir:
identidad y reglas del programa, política, condiciones, arancel y vigencia del
convenio. No utiliza tablas espejo ni eventos de catálogo para decidir la
emisión. Los seis campos de programa añadidos al contrato son obligatorios;
`permiteAcumulacion` y `requiereCompromisoFirmado` deben estar presentes incluso
cuando su valor sea `false`. El contrato publicado por MS-PRG expone esta ruta
interna y su esquema completo; la evidencia de validación está en
[`evidencia-integracion.md`](../ms-prg/evidencia-integracion.md).
Un `404` se
traduce a `422 CONFIGURACION_PROGRAMA_NO_DISPONIBLE`; una configuración presente
pero incompleta o inválida también produce `422`. `422 CONVENIO_VENCIDO`
se conserva como rechazo; timeout, error de red, JSON malformado o identificadores
incompatibles se traducen a `503 DEPENDENCIA_NO_DISPONIBLE`.

## MS-PLT: consultar el periodo académico actual

Antes de emitir, solicitar una renovación o registrar una solicitud de pausa,
MS-BEC consume:

```http
GET /internal/v1/periodos-academicos/actual
Authorization: Bearer <service-token>
X-Correlation-Id: <uuid>
```

Respuesta `200` esperada:

```json
{
  "periodoAcademicoId": "uuid",
  "codigo": "2026-2",
  "nombre": "Segundo periodo 2026",
  "ordenSecuencia": 2,
  "fechaInicio": "2026-07-01",
  "fechaFin": "2026-12-31",
  "estado": "ACTIVO",
  "esActual": true
}
```

La respuesta debe identificar un periodo activo y actual. MS-BEC responde
`503 DEPENDENCIA_NO_DISPONIBLE` si la respuesta falta, es inválida, el
proveedor no está disponible o el identificador no coincide con el periodo de
la postulación adjudicable o del periodo vigente de la beca, según la
operación. En la emisión de ofertas, el código de este endpoint es la fuente
oficial usada en los documentos. Los reportes académicos conservan el periodo
informado y su fecha límite oficial, aunque el periodo actual ya haya cambiado.

La URL base se configura en `Clientes.Plataforma.BaseUrl` y debe apuntar a
MS-PLT; no debe asumirse que coincide con la autoridad de Keycloak. La URL
efectiva del entorno sigue pendiente de confirmación.

## Política OTP para otorgamiento

MS-BEC sigue DEC-07 del DDD: emisión y anulación administrativa de ofertas no
requieren consumir una autorización OTP adicional; las operaciones
administrativas continúan protegidas por 2FA de Keycloak. El consumo OTP queda
reservado para las operaciones obligatorias definidas por el DDD.

Para `CONFIRMAR_DESEMBOLSO` y `MODIFICAR_DATOS_PAGO`, MS-BEC consume
`POST /internal/v1/otp/consumir` en MS-PLT. Envía `usuarioId`, `operacion`,
`recursoTipo`, `recursoId`, `huellaPayload` (SHA-256 del contenido de la
operación) y `codigo`. La confirmación usa `recursoTipo = DESEMBOLSO` e ID de
la cuota; el cambio de cuenta usa `recursoTipo = BECA` e ID de la beca. La
API pública recibe el identificador de la autorización en
`X-Autorizacion-OTP-Id` y el código en el cuerpo; el contexto HTTP entrega el
identificador al caso de uso. Antes de consumir el OTP de una cuota, MS-BEC comprueba la compuerta
financiera y guarda la intención durable. La clave de consumo se deriva de la
autorización. No se persiste el código ni el número de cuenta en claro.

Solo se acepta un `200` con `consumido: true` y recibo completo y coincidente.
Un `204`, un cuerpo inválido o un timeout no prueban consumo. La conciliación
de la cuota consulta la clave original según el [contrato OTP](../ms-plt/otp-consumo.md).
Los errores de identidad S2S se traducen a `503 DEPENDENCIA_NO_DISPONIBLE`.
Un `403 OTP_BLOQUEADO` es un rechazo de negocio.

La revocación definitiva también exige OTP (`REVOCAR_BECA`, `recursoTipo = BECA`,
`recursoId = becaId`). Su caso de uso verifica primero la disponibilidad del
movimiento contable y después consume y valida el código en MS-PLT bajo
bloqueo de la beca, antes de confirmar la transición y cancelar las cuotas.
La consecuencia académica `REVOCACION` usa la misma operación, pero exige que
la evaluación ya esté confirmada por el coordinador. La API recibe el código
en `POST /api/v1/becas/{becaId}/reportes-academicos/{reporteId}/consecuencia`
y la autorización en `X-Autorizacion-OTP-Id`. Antes de consumirlo, MS-BEC
comprueba estado, periodo, justificación y cuotas; guarda una marca durable
sin el código. Si el consumo es ambiguo o el movimiento de MS-PRG falla,
la marca bloquea otro intento y requiere conciliación del recibo con MS-PLT.
Un rechazo inequívoco permite corregir el código. El éxito elimina la marca
en el mismo commit que la revocación. El contrato de esa conciliación aún no
ha sido aceptado por MS-PLT.

## MS-PRG: reservar cupo y presupuesto

MS-BEC consume:

```http
POST /internal/v1/programas/{programaBecaId}/reservas
Authorization: Bearer <service-token>
Idempotency-Key: oferta-{ofertaId}
X-Correlation-Id: <uuid>
Content-Type: application/json
```

Solicitud:

```json
{
  "referenciaTipo": "OFERTA_BECA",
  "referenciaId": "uuid-oferta",
  "periodoAcademicoId": "uuid-periodo",
  "monto": 2000.00,
  "cupos": 1,
  "becaId": "uuid-beca"
}
```

Respuesta `201` esperada:

```json
{
  "reservaId": "uuid-reserva",
  "estado": "PENDIENTE",
  "monto": 2000.00,
  "cupos": 1,
  "expiraEn": "2026-11-22T12:05:00Z"
}
```

El monto corresponde al periodo. Para renovación y cierre rige el [ciclo financiero](ciclo-financiero.md). La misma oferta reutiliza la misma clave de idempotencia. Errores reconocidos:

| Estado | `codigo`/`code` | Tratamiento |
| :--- | :--- | :--- |
| `409` | `SIN_CUPO_O_PRESUPUESTO` | Rechazo de reserva con `409`. |
| `409` | `TRANSICION_ESTADO_RESERVA_INVALIDA` | Rechazo de negocio `409` al confirmar/activar/liberar una reserva expirada o ya cerrada. |
| `422` | `CONVENIO_VENCIDO` | Rechazo de reserva con `422`. |
| Timeout, error de red u otra respuesta no exitosa | — | `503 DEPENDENCIA_NO_DISPONIBLE`. |

MS-BEC acepta los campos de error `codigo`/`mensaje` o `code`/`message`.
La reserva nace `PENDIENTE`. Conforme al contrato 6.2 y DEC-08 del DDD, MS-BEC
debe llamar `POST /internal/v1/programas/{programaBecaId}/reservas/{reservaId}/confirmar`,
`/activar` o `/liberar`, según la transición. Cada llamada usa un *Service Token*,
`X-Correlation-Id` e `Idempotency-Key: {operacion}-{ofertaId}`. El cliente HTTP y
sus pruebas de contrato están implementados. La emisión confirma `/confirmar`
desde una intención duradera antes de llamar a MS-POS. Rechazo, anulación y
expiración exigen confirmar `/liberar` antes del cierre local y conservan la
oferta para reintento si falla MS-PRG. La aceptación guarda una intención
duradera con el plan oficial antes de llamar `/activar`; un job reintenta con
la misma clave y confirma beca, calendario y Outbox localmente. Mientras esa
intención esté pendiente, expiración, rechazo, anulación y revocación de la
oferta otorgada no pueden cerrarla. Falta verificar el ciclo y la idempotencia
con MS-PRG real, incluida una reserva que haya vencido antes del reintento.
Los eventos de oferta documentados en [eventos](./eventos.md) comunican
hechos de negocio y no reemplazan estas operaciones REST.

## MS-PRG: movimientos presupuestarios (contrato cerrado en MS-PRG — Tarea 2.1)

`MS-PRG` ya implementó y verificó en PostgreSQL real el contrato oficial documentado en [movimientos-presupuesto.md](../ms-prg/movimientos-presupuesto.md) y [evidencia-integracion.md](../ms-prg/evidencia-integracion.md):
- `POST /internal/v1/programas/{programaBecaId}/movimientos-presupuesto` (`programas:asignar_cupos`, `Idempotency-Key`) con `{ becaId, periodoAcademicoId, referenciaId, tipoMovimiento, monto }` (`DESEMBOLSO_CONFIRMADO`, `SUSPENSION`, `REANUDACION`, `REVOCACION`) y respuesta durable `200 OK` con `{ movimientoId, referenciaId, claveIdempotencia, estado: "REGISTRADO", huellaPayload }` (`409 IDEMPOTENCY_KEY_CONFLICTO` ante payload divergente).
- `GET /internal/v1/programas/{programaBecaId}/movimientos-presupuesto/por-clave/{clave}` (`programas:leer`) para reconciliar acuses perdidos (`200 OK` con el mismo DTO o `404 MOVIMIENTO_PRESUPUESTO_NO_ENCONTRADO`).

La [evidencia de confirmación](evidencia-rf.md#conciliacion-rf20) registra
el movimiento y la consulta S2S de su acuse. La bandera
`Clientes:Programas:MovimientosPresupuestoContratoConfirmado` permanece en
`false` por defecto. La intención financiera no contiene el código OTP.

## Validación de contratos con equipos (otorgamiento RF-15 / RF-16)

| Equipo | Contrato de otorgamiento | Estado |
| :--- | :--- | :--- |
| MS-PLT | `GET /internal/v1/periodos-academicos/actual` (`PeriodoAcademicoInternoDto` 1:1) y `service-account-ms-bec-internal` con `ascenso-permissions`. | Validado en `develop` (`RF-38` + overlay Keycloak) |
| MS-POS | `GET /internal/v1/postulaciones/{id}/adjudicable`, `POST /internal/v1/postulaciones/{id}/otorgar` (`204`, `Idempotency-Key`) y scopes `postulaciones.internal.read/write`. | Validado en `develop` (PR `#115`) |
| MS-PRG | `GET /internal/v1/programas/{id}/condiciones`, `POST /reservas`, `/confirmar`, `/activar` y `/liberar` (`Idempotency-Key`, `X-Correlation-Id`, audiencia `ascenso-api`, PBAC `programas:leer` y `programas:asignar_cupos`). | Cerrado en `MS-PRG` ([reservas-internas.md](../ms-prg/reservas-internas.md), [eventos.md](../ms-prg/eventos.md), [evidencia-integracion.md](../ms-prg/evidencia-integracion.md)) |
| MS-AUD | `DecisionAuditable` (`Ascenso.Auditoria:DecisionAuditable`), `HechoReportable` (`Ascenso.Auditoria:HechoReportable`) y `HechoHistorialBecario`. | Publicado vía Outbox desde `MS-BEC` |

## Titularidad de beca para consultas de MS-PLT

`GET /internal/v1/becas/{becaId}/titularidad?usuarioId={sub}&postulanteId={postulante_id}`
requiere un token de `ms-plt-internal` con audiencia `ms-bec` y alcance
`becas.internal.read`. Plataforma obtiene ambos identificadores del usuario
autenticado. El `sub` identifica al usuario y `postulante_id` al titular académico.

La respuesta 200 contiene `existe`, `esTitular` y `programaId`. Solo se devuelve
el programa real si coincide el titular. Una beca inexistente, otro postulante
o un token de usuario sin identificador académico nunca acreditan propiedad.
Para esos casos `programaId` es el UUID vacío. Un identificador vacío explícito
o la ausencia de `usuarioId` produce 400. Las credenciales ausentes o inválidas
producen 401 y un cliente o alcance no autorizado produce 403.
