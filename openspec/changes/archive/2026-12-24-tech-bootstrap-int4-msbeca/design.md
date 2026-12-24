## Context

`MS-BEC` comenzó con la fundación del servicio y la primera rebanada vertical de otorgamiento. El plan de continuidad de `tasks.md` extiende el mismo cambio a desembolsos, seguimiento académico, renovación y revocación. La sección 16 desarrolla desembolsos sobre esa base, respetando la máquina de estados del DDD, las invariantes monetarias y las integraciones con `MS-PRG` y `MS-PLT` sin introducir transacciones distribuidas. La sección 18 inicia el seguimiento académico y la evaluación de permanencia.

Restricciones que condicionan el diseño:

- Arquitectura hexagonal obligatoria con dependencias unidireccionales.
- PostgreSQL `ascenso_becas` como única base de escritura, sin claves foráneas hacia otros microservicios.
- `UUIDv7` generados en aplicación, `Decimal(18,2)` para dinero, `DateOnly` para fechas de negocio y `DateTimeOffset` UTC.
- Keycloak como IdP único, con 2FA para roles administrativos y *Service Tokens* para `/internal/v1/...`.
- REST síncrono para catálogos y mutaciones entre microservicios según DEC-08. MassTransit + RabbitMQ con Outbox local para eventos informativos hacia `MS-AUD` y `MS-PLT`; el DDD no exige Outbox como patrón obligatorio.
- Hangfire persistente para temporizadores críticos.
- El desarrollo y CI usan almacenamiento local por defecto para binarios. MS-BEC admite Firebase Storage Emulator como modo local optativo y no usa credenciales cloud en ese modo. PostgreSQL guarda la referencia del objeto, hash, tamaño y MIME. El acceso a Firebase real permanece separado y requiere bucket e identidad externos; CI no conecta a proyectos reales.

## Goals / Non-Goals

**Goals:**

- Dejar una solución .NET ejecutable, testeable y desplegable en local, con las cuatro capas y sus reglas de dependencia verificadas automáticamente.
- Implementar el agregado `Beca` y su primer ciclo de otorgamiento con transiciones, snapshots, auditoría local, idempotencia y bloqueo por estudiante.
- Definir contratos explícitos para las integraciones síncronas y eventos, de forma que los equipos de `MS-POS`, `MS-PRG` y `MS-PLT` puedan integrarse sin leer el código de `MS-BEC`.
- Demostrar la publicación fiable por Outbox, la expiración con Hangfire y la seguridad Keycloak con pruebas automatizadas.

**Non-Goals:**

- `SuspensionDesembolso` y las operaciones completas de suspensión/revocación se desarrollan en la sección 17; la sección 16 implementa las transiciones de cuotas que esas operaciones necesitan.
- `ReporteAcademico` y `EvaluacionPermanencia` se incorporan en la sección 18; `SolicitudRenovacion` en la 19 y `PausaAplazamiento` en la 20. Los contratos reales con MS-PRG siguen pendientes donde el plan lo indica.
- La revocación definitiva con OTP pertenece a la sección 17; la sección 16 reutiliza `IOtpClient` para pagos.
- Los reportes CQRS, exportaciones y el panel de dirección no pertenecen a la sección 16.
- No se define la interfaz visual; el API expone DTOs y OpenAPI.

## Decisions

### Continuidad de desembolsos (sección 16)

La Tabla 3.3 del DDD define los siete códigos y las transiciones de `EstadoDesembolso`. Los demás tipos de enumeración no tienen una lista literal de valores en el DDD o el PRD; `MS-BEC` documenta sus códigos locales en el delta `desembolsos-pagos` y comprueba cualquier código expuesto antes de dar por cerrado el contrato. «Pago directo a la institución» se representa como destinatario, separado de la frecuencia mensual o semestral.

`desembolsoOrigenReintentoId` exige preservar la fila fallida o devuelta. Un reintento crea una nueva fila `PROGRAMADO` de la misma cuota, enlazada con la anterior; la fila previa conserva su estado y queda fuera de los cálculos de saldo vigente. La unicidad se aplica al número de intento de la cuota y a que solo exista una fila vigente. `IncidenciaDesembolso` debe estar resuelta antes de crearla. Las secciones 17 y 19 aportan respectivamente suspensión/revocación y renovación; las pruebas cruzadas de 16.10, 16.13 y 16.14 se cierran cuando esos flujos estén disponibles.

### Catálogos de seguimiento académico (sección 18)

El DDD V7 nombra `EstadoMatricula`, `FuenteReporte`, `EstadoReporteAcademico`, `TipoCondicionPermanencia` y `EstadoConsecuencia` en el modelo de `ReporteAcademico`/`EvaluacionPermanencia`, pero no fija sus miembros. `MS-BEC` define estos códigos locales para la primera implementación: `EstadoMatricula` = `MATRICULADO`, `NO_MATRICULADO`, `RETIRADO`; `FuenteReporte` = `BECARIO`, `UNIVERSIDAD`; `EstadoReporteAcademico` = `ENTREGADO`, `EN_REVISION`, `APROBADO`, `RECHAZADO`; `TipoCondicionPermanencia` = `PROMEDIO_MINIMO`, `MATERIAS_MINIMAS_APROBADAS`, `MAXIMO_MATERIAS_REPROBADAS`, `HORAS_SERVICIO_POR_PERIODO`; `EstadoConsecuencia` = `PENDIENTE_CONFIRMACION`, `CONFIRMADA`, `RECHAZADA`. `ConsecuenciaPermanencia` ya existe y conserva `LLAMADO_ATENCION`, `SUSPENSION`, `REVOCACION`, conforme a RN-BEC-05. Los códigos locales expuestos por API/eventos requieren revisión de compatibilidad con consumidores antes de considerarse contratos compartidos.

### Clasificación de pausa y aplazamiento (sección 20)

`EstadoPausa` usa exactamente los cinco estados y las transiciones de la Tabla 3.3 del DDD. El DDD declara `TipoPausa` sin enumerar sus miembros; `MS-BEC` emplea los códigos locales `PAUSA` y `APLAZAMIENTO` para las dos modalidades de RF-27. Licencia médica y retiro temporal autorizado son motivos de la solicitud, no estados ni tipos cerrados. Estos códigos locales se verificarán con los consumidores antes de compartirlos en contratos externos.

`ReporteAcademico` mantiene la URI inmutable `gs://` del comprobante PDF y los metadatos SHA-256, tamaño y MIME exigidos por la política de archivos del DDD; no almacena el binario. El promedio usa escala 0–20 con dos decimales. Las materias y créditos no pueden ser negativos; los créditos aprobados requieren alguna materia aprobada y una matrícula no vigente no puede declarar materias en curso. La entrega tardía compara la fecha UTC de recepción con la fecha límite del periodo. El estado comienza en `ENTREGADO` y la revisión explícita pasa por `EN_REVISION` antes de `APROBADO` o `RECHAZADO`.

Para resolver la condición `HORAS_SERVICIO_POR_PERIODO`, el reporte añade las horas cumplidas y, si son positivas, una referencia `gs://` y hash SHA-256 del comprobante. La evaluación falla cerrada si se exigen horas y no se declara el valor. `EvaluacionPermanencia` es hija del reporte; compara las cuatro condiciones del snapshot de `OfertaBeca`, recomienda la consecuencia configurada si hay incumplimiento y registra por separado la decisión del coordinador y la aplicación efectiva. El contrato local se detalla en `docs/contratos/ms-bec/seguimiento-academico.md`.

### 1. Solución, capas y reglas de dependencia

Se crea `Ascenso.Becas.sln` con esta estructura:

```text
Apps/services/ms-becas/
  Ascenso.Becas.sln
  Ascenso.Becas.Domain/
  Ascenso.Becas.Application/
  Ascenso.Becas.Infrastructure/
  Ascenso.Becas.Api/
  tests/
    Ascenso.Becas.Domain.Tests/
    Ascenso.Becas.Application.Tests/
    Ascenso.Becas.ArchitectureTests/
    Ascenso.Becas.IntegrationTests/
```

`Domain` contiene agregados, entidades, objetos de valor, enumeraciones, eventos de dominio, excepciones y puertos de repositorio. No referencia ningún framework. `Application` contiene comandos, consultas, handlers, DTOs, validadores, puertos de servicios de aplicación y la traducción de eventos de dominio a eventos de integración. `Infrastructure` implementa persistencia, mensajería, clientes HTTP, almacenamiento, seguridad y jobs. `API` compone el contenedor, configura autenticación, middleware y controladores.

Se usa un despachador propio (`ICommandDispatcher`/`IQueryDispatcher`) en lugar de MediatR: evita dependencias con licenciamiento comercial y mantiene el flujo explícito. Las pruebas de arquitectura usan NetArchTest y se ejecutan en CI.

**Alternativa descartada:** un único proyecto con carpetas por capa. Se descarta porque no permite verificar la inversión de dependencias ni aislar el dominio.

### 2. Plataforma y gestión de dependencias

- .NET 10 LTS (`net10.0`), C# 14, `Nullable=enable`, `ImplicitUsings=enable`, advertencias como errores y análisis de código en build.
- `global.json` fija la banda del SDK y `Directory.Packages.props` centraliza versiones. Se usa `packages.lock.json` y `RestoreLockedMode` en CI para builds reproducibles.
- EF Core 10 con `Npgsql.EntityFrameworkCore.PostgreSQL`; MassTransit con transporte RabbitMQ y Outbox EF Core para publicación informativa; Hangfire con `Hangfire.PostgreSql`; FluentValidation; OpenTelemetry + Serilog; `PdfSharpCore` (MIT) para la carta; `Google.Cloud.Storage.V1` para el futuro acceso al bucket Firebase. El entorno local usa almacenamiento de archivos y no se conecta a cloud.
- Antes de fijar versiones se verifica la licencia de MassTransit (la línea 8.x es Apache 2.0) y de PdfSharpCore (MIT); no se adopta una línea con licenciamiento comercial sin aprobación del equipo.
- Pruebas: xUnit, FluentAssertions, NSubstitute, Testcontainers para PostgreSQL/RabbitMQ, WireMock.Net para clientes HTTP y `MassTransit.TestFramework` (namespace `MassTransit.Testing`) para publicación.

**Alternativa descartada:** .NET 8 LTS. Se descarta porque su soporte termina en noviembre de 2026 y el proyecto inicia en esa fecha; .NET 10 LTS ofrece `Guid.CreateVersion7()` nativo y soporte extendido.

### 3. Modelo de dominio y máquina de estados

El agregado `Beca` es la raíz de consistencia transaccional e incluye `OfertaBeca`, `CompromisoBecario` e `HistorialEstadoBeca`. `OfertaBeca` es una entidad con ciclo propio, pero sus transiciones se ejecutan siempre a través de métodos de `Beca`, porque afectan el estado de la beca y la reserva de presupuesto. `CompromisoBecario` también se modifica a través de la raíz.
`HistorialEstadoBeca` es append-only y queda acotado a las transiciones de esos tres tipos. La línea de tiempo transversal de desembolsos, seguimiento, renovación y pausas corresponde al read model `EventoHistorialBecario` de MS-AUD, alimentado por eventos de MS-BEC. No se amplía `TipoEntidadHistorial` con agregados que el DDD no incluye en esa tabla.
MS-BEC publica `HechoHistorialBecario` al agregar cada fila de `HistorialEstadoBeca`; el mensaje lleva la cadena, programa, periodo, entidad, estados, actor, motivo controlado y autorización OTP opcional, pero no identidad civil ni datos financieros sensibles. La justificación detallada es texto libre y permanece local; el evento solo indica si existe. MS-AUD proyecta ese hecho junto con los eventos específicos de desembolso, reporte, renovación y pausa; `EventoHistorialBecario` no es un evento de salida de MS-BEC.

Reglas de implementación:

- Ninguna propiedad `Estado*` tiene `set` público. Los estados se cambian con métodos de dominio que validan la tabla de transiciones y lanzan `TransicionEstadoInvalidaException` si la dupla no está permitida.
- Toda transición con justificación obligatoria exige `Trim().Length >= 10`. La justificación se persiste en `HistorialEstadoBeca` y en el campo de motivo correspondiente.
- Los estados terminales (`RENOVADA`, `CONCLUIDA`, `REVOCADA` para `Beca`; `ACEPTADA`, `RECHAZADA_POR_POSTULANTE`, `EXPIRADA`, `ANULADA_POR_COORDINACION` para `OfertaBeca`) no admiten transiciones posteriores.
- `Beca` nace en `OTORGADA` con `cadenaBecaId = id`, `becaAnteriorId = null`, `periodosCursados = 0`, `montoDesembolsadoPeriodoActual = 0`, `tieneRenovacionEnCurso = false` y `tipoCierre = null`.
- `habilitadaParaDesembolso` se calcula al activar: `true` si el programa no exige compromiso; `false` si lo exige. El compromiso aprobado la habilita.
- `PoliticaCobertura` y `CondicionesPermanencia` se modelan como *owned types* inmutables. `CostoMatriculaReferenciaSnapshotId` referencia la versión de arancel usada, sin clave foránea física.
- `NombreProgramaSnapshot` se conserva en `Beca` al emitir para que la consulta histórica no dependa del catálogo remoto ni de la antigua tabla espejo. Para filas legadas, la migración solo copia el nombre de `programa_beca_ref` si `occurred_at` y `fecha_ultima_actualizacion` son anteriores o iguales a `Beca.fecha_creacion`. Si faltan esos datos, son posteriores o no hay proyección, deja `null`; la historia exacta no se reconstruye sin una fuente confiable.
- `CodigoBeca` se genera con el formato `BEC-{yyyy}-{secuencia}` usando una secuencia de PostgreSQL por año; es único.

**Alternativa descartada:** `OfertaBeca` como agregado independiente. Se descarta porque la aceptación debe cambiar `Beca` y `OfertaBeca` en la misma transacción y con el mismo bloqueo.

### 4. Persistencia, esquema y concurrencia

El esquema `becas` contiene:

| Tabla | Propósito |
| :--- | :--- |
| `beca` | Agregado raíz, cadena de becas, estados, montos y snapshot de cobertura. |
| `oferta_beca` | Oferta del periodo, snapshot de condiciones, carta, vencimiento y job de expiración. |
| `compromiso_becario` | Intentos de carga, revisión y habilitación de desembolso. |
| `historial_estado_beca` | Bitácora inmutable de transiciones. |
| `idempotency_request` | Respuestas idempotentes por endpoint y clave. |
| `outbox_state`, `outbox_message`, `inbox_state` | Tablas de MassTransit EF Core. |

Convenciones:

- Nombres de tablas y columnas en `snake_case`; claves primarias `uuid`; `timestamptz` para `DateTimeOffset`; `date` para `DateOnly`; `numeric(18,2)` para dinero; `numeric(5,2)` para ponderaciones.
- Enumeraciones persistidas como `varchar` con `CHECK` que lista los valores permitidos. Esto facilita índices filtrados y lectura operativa.
- Toda entidad mutable hereda de `EntidadAuditable` (`fecha_creacion`, `usuario_creacion_id`, `fecha_ultima_modificacion`, `usuario_modificacion_id`, `version`). `version` es `IsConcurrencyToken` y se incrementa en cada `SaveChanges`.
- `historial_estado_beca` hereda de `EntidadInmutable`; un trigger de PostgreSQL bloquea `UPDATE` y `DELETE`, y el repositorio solo expone `Add`.
- Índices únicos parciales de respaldo:
  - `ux_beca_estudiante_cobertura_total_activa` sobre `(postulante_estudiante_id)` con `WHERE estado = 'ACTIVA' AND cobertura_modalidad = 'TOTAL'`.
  - `ux_beca_estudiante_periodo_no_acumulable_activa` sobre `(postulante_estudiante_id, periodo_vigente_actual_id)` con `WHERE estado = 'ACTIVA' AND permite_acumulacion = false`.
  - `ux_beca_cadena_periodo` sobre `(cadena_beca_id, periodo_vigente_actual_id)` para evitar dos filas de la misma cadena en un periodo.
  - `ux_oferta_beca_beca` sobre `(beca_id)`.
  - `ux_beca_codigo` sobre `(codigo_beca)`.
- La verificación de no doble beneficio se hace en aplicación con bloqueo; los índices son la última defensa y se prueban explícitamente.

**Concurrencia:**

- **Aceptar oferta:** transacción `Serializable` + `pg_advisory_xact_lock(hashtextextended(postulanteId::text, 0))` + `SELECT ... FOR UPDATE` sobre la fila de `Beca`. Así se serializan dos aceptaciones del mismo estudiante y se cumple `C3`.
- **Rechazar, anular y expirar:** `SELECT ... FOR UPDATE` sobre `Beca` para serializar contra una aceptación concurrente; el job también usa este bloqueo.
- **Emisión:** no requiere bloqueo pesimista; las restricciones únicas y la idempotencia de la reserva protegen duplicados.
- **Optimistic locking:** todas las actualizaciones usan `version`; un conflicto se traduce a `409 CONCURRENCY_CONFLICT`.

El bloqueo pesimista se implementa con SQL parametrizado sobre `becas.beca` y se encapsula en el repositorio; el dominio no conoce Npgsql.

### 5. Flujo de emisión y reserva de presupuesto

La emisión prepara la configuración local y coordina las validaciones síncronas antes de confirmar el agregado:

1. Consultar `GET /internal/v1/postulaciones/{id}/adjudicable` en `MS-POS` con *Service Token* y timeout máximo de 3 s. Si no es adjudicable, responder `422 POSTULACION_NO_ADJUDICABLE`; si el servicio no responde, `503 DEPENDENCIA_NO_DISPONIBLE`.
2. Consultar `GET /internal/v1/periodos-academicos/actual` en `MS-PLT`. La emisión falla cerrada con `503` si el periodo o código devuelto no coincide con los de la postulación.
3. Consultar `GET /internal/v1/programas/{id}/condiciones?carreraId=&periodoId=` en `MS-PRG` para obtener toda la configuración oficial: `codigo`, `nombre`, `duracionPeriodos`, `permiteAcumulacion`, `requiereCompromisoFirmado`, `estado`, política de cobertura, condiciones de permanencia, arancel vigente y convenio. Validar coherencia de identificadores y vigencia antes de construir la fotografía de la oferta. No consultar tablas espejo. Un `404` o configuración incompleta produce `422 CONFIGURACION_PROGRAMA_NO_DISPONIBLE`; un convenio vencido conserva `422 CONVENIO_VENCIDO`; una dependencia no disponible produce `503`.
4. Calcular el monto de la oferta según `PoliticaCobertura` y el arancel vigente: `TOTAL` = matrícula; `PARCIAL` = porcentaje de la matrícula; `MONTO_FIJO` = monto fijo por periodo.
5. Pre-generar `ofertaId` y `becaId` (UUIDv7) y solicitar la reserva a `MS-PRG` con `Idempotency-Key: oferta-{ofertaId}`. La reserva se crea en estado `PENDIENTE` con TTL de 5 minutos. Si MS-PRG rechaza por cupo o presupuesto, se propaga el código y no se escribe localmente.
6. Generar y subir los documentos, programar la expiración y construir el agregado. Antes de guardar la transacción local, invocar `POST /internal/v1/postulaciones/{postulacionId}/otorgar` en `MS-POS` con `Idempotency-Key: otorgar-{ofertaId}`. Si MS-POS devuelve `409`/`422` o no está disponible, se eliminan los documentos y el job, no se guarda el agregado ni el Outbox y la reserva `PENDIENTE` expira por TTL.
7. Abrir la transacción local y persistir `Beca` + `OfertaBeca`. Completar la transición de la reserva mediante los endpoints REST idempotentes de `MS-PRG`: `PENDIENTE → CONFIRMADA` al emitir, `CONFIRMADA → ACTIVADA` al aceptar y liberación al rechazar, anular o expirar. La coordinación entre el commit local y esas llamadas requiere recuperación duradera ante fallos y sigue pendiente en 15.4. `OfertaBecaEmitida` y los demás eventos informan hechos de negocio a los consumidores desacoplados.

La llamada a MS-POS y la transacción local no son atómicas. El contrato de `MS-POS` debe honrar `Idempotency-Key`; si el otorgamiento remoto se confirma y luego falla la persistencia local, esta sección no define una operación compensatoria en MS-POS. Ese caso requiere reconciliación entre los servicios y no se resuelve modificando el microservicio proveedor.

La guarda de la Tabla 3.2 (“`ReservaPresupuestoCupo` confirmada en `MS-PRG`”) exige la confirmación efectiva por REST; una reserva `PENDIENTE` por sí sola no la satisface. MS-BEC ya conserva una intención duradera y confirma la reserva antes de crear la beca; la verificación con MS-PRG real y la recuperación de reservas vencidas permanecen abiertas en 15.4.

**Pendiente de 15.4:** DEC-08 y el contrato 6.2 del DDD establecen operaciones REST `confirmar`, `activar` y `liberar` en `MS-PRG`; los eventos de oferta sirven para auditoría y comunicaciones, no sustituyen esas mutaciones. `ProgramasClient` y los finalizadores locales ya coordinan esas rutas con claves de idempotencia e intenciones duraderas. Falta verificar el ciclo completo con MS-PRG real, su idempotencia y el tratamiento de reservas vencidas antes de afirmar que no hay reservas huérfanas.

### 6. Contratos de integración

**Claims de Keycloak** (contrato con `MS-PLT`):

- `roles`: roles de realm/cliente.
- `postulante_id`: UUID de `Postulante`, obligatorio para `POSTULANTE` y `BECARIO`.
- `programa_ids`: UUIDs de programas donde el coordinador tiene alcance; `DIRECCION` puede operar globalmente.
- `acr`/`amr`: evidencia de segundo factor. La política `Requiere2FA` acepta un valor configurable de `acr` o la presencia de `otp`/`totp` en `amr`.

**Política OTP de otorgamiento:** según DEC-07, emitir y anular una oferta no requieren consumo OTP adicional; la anulación administrativa sigue protegida por 2FA de Keycloak. `AutorizacionOtpEmisionId` permanece opcional y no se agrega una autorización OTP de anulación en este cambio.
- Si un endpoint administrativo recibe un token sin 2FA, responde `401 SEGUNDO_FACTOR_REQUERIDO`; si un coordinador no tiene alcance sobre el programa, `403 PERMISO_DENEGADO`.

**`MS-POS` — `GET /internal/v1/postulaciones/{id}/adjudicable`:**

```json
{
  "postulacionId": "uuid",
  "adjudicable": true,
  "programaBecaId": "uuid",
  "periodoAcademicoId": "uuid",
  "periodoCodigo": "2026-1",
  "universidadAliadaId": "uuid",
  "carreraId": "uuid"
}
```

`200` con `adjudicable=false` se trata como `422`. `404` se trata como `422 POSTULACION_NO_ENCONTRADA`. La respuesta no incluye datos socioeconómicos.

**`MS-PRG` — `POST /internal/v1/programas/{id}/reservas`:**

```json
{
  "referenciaTipo": "OFERTA_BECA",
  "referenciaId": "uuid-oferta",
  "periodoAcademicoId": "uuid",
  "monto": 1234.56,
  "cupos": 1
}
```

Respuesta `201`: `{ "reservaId": "uuid", "estado": "PENDIENTE", "monto": 1234.56, "cupos": 1, "expiraEn": "..." }`. La confirmación, activación y liberación requieren `POST` a `/internal/v1/programas/{id}/reservas/{reservaId}/{confirmar|activar|liberar}` con `Idempotency-Key: {operacion}-{ofertaId}`. Errores de la creación: `409 SIN_CUPO_O_PRESUPUESTO`, `422 CONVENIO_VENCIDO`.

**`MS-PLT` — `POST /internal/v1/otp/consumir`:** el puerto y el cliente existentes se conectan a confirmación de desembolso y modificación de datos de pago en la sección 16. La revocación se incorpora en la sección 17.

**Catálogos de `MS-PRG`:** `MS-BEC` no consume eventos de catálogo. El endpoint REST de condiciones debe proporcionar también los metadatos de programa que antes llegaban por mensajería (`codigo`, `nombre`, `duracionPeriodos`, `permiteAcumulacion`, `requiereCompromisoFirmado`, `estado`). La ausencia de un campo obligatorio bloquea la emisión; los booleanos requieren presencia explícita aunque sean `false`. El esquema y la ruta interna siguen pendientes de aceptación por MS-PRG.

**Eventos publicados:** `OfertaBecaEmitida`, `BecaActivada`, `OfertaBecaRechazada`, `OfertaBecaAnulada`, `OfertaBecaExpirada`, `CompromisoBecarioCargado`, `CompromisoBecarioAprobado`, `CompromisoBecarioRechazado`. Todos llevan el sobre `EventoIntegracion<T>` con `eventId`, `occurredAt`, `correlationId`, `producer`, `aggregateId`, `aggregateVersion` y un payload con identificadores y estados; nunca incluyen nombre, documento, correo, cuenta bancaria ni montos socioeconómicos.

### 7. Superficie HTTP

| Método | Ruta | Autorización | Propósito |
| :--- | :--- | :--- | :--- |
| `POST` | `/api/v1/becas/ofertas` | `COORDINADOR_PROGRAMA` + 2FA + alcance | Emitir oferta. |
| `GET` | `/api/v1/becas/ofertas/{ofertaId}` | Dueño o coordinador | Consultar oferta. |
| `POST` | `/api/v1/becas/ofertas/{ofertaId}/aceptar` | `POSTULANTE` dueño | Aceptar oferta. |
| `POST` | `/api/v1/becas/ofertas/{ofertaId}/rechazar` | `POSTULANTE` dueño | Rechazar oferta. |
| `POST` | `/api/v1/becas/ofertas/{ofertaId}/anular` | `COORDINADOR_PROGRAMA` + 2FA + alcance | Anular con justificación. |
| `POST` | `/api/v1/becas/{becaId}/compromisos` | `BECARIO` dueño | Cargar compromiso firmado (multipart). |
| `POST` | `/api/v1/becas/compromisos/{compromisoId}/revision` | `COORDINADOR_PROGRAMA` + 2FA + alcance | Aprobar o rechazar. |
| `GET` | `/api/v1/becas/{becaId}` | Dueño o coordinador | Consultar beca. |
| `GET` | `/internal/v1/becas/activas` | *Service Account* + scope `becas.internal.read` | Consulta de `MS-POS`. |
| `GET` | `/health/live`, `/health/ready` | Anónimo | Salud. |

Todos los `POST` exigen `Idempotency-Key` (8-128 caracteres). Las respuestas de error usan `ProblemDetails` con `code`, `message`, `correlationId` y `errors`. El mapeo principal es: `TransicionEstadoInvalidaException` → `409 TRANSICION_INVALIDA`; `OfertaVencidaException` → `409 OFERTA_VENCIDA`; `DobleBeneficioException` → `409 DOBLE_BENEFICIO`; `JustificacionRequeridaException` → `400 JUSTIFICACION_REQUERIDA`; `PostulacionNoAdjudicableException` → `422 POSTULACION_NO_ADJUDICABLE`; `DependenciaNoDisponibleException` → `503 DEPENDENCIA_NO_DISPONIBLE`; `IdempotencyConflictException` → `409 IDEMPOTENCY_KEY_REUTILIZADA`; `CompromisoNoFirmadoException` → `412 COMPROMISO_NO_FIRMADO`.

**Alternativa descartada:** versionado por header. Se usa prefijo de ruta `/api/v1` y `/internal/v1` porque es el contrato ya definido para las rutas internas y simplifica el gateway.

### 8. Idempotencia

La tabla `idempotency_request` guarda `endpoint`, `clave`, `hash_payload`, `estado`, `status_code`, `response_body`, `recurso_id`, `creado_en` y `expira_en`. El flujo es:

1. El middleware exige la clave en `POST` y calcula el hash canónico del payload.
2. Dentro de la misma transacción del caso de uso, inserta la fila con `ON CONFLICT DO NOTHING`.
3. Si la fila ya existe y el hash coincide, devuelve la respuesta almacenada sin ejecutar el handler. Si el hash difiere, `409 IDEMPOTENCY_KEY_REUTILIZADA`. Si la fila existe pero aún no tiene respuesta, `409 IDEMPOTENCIA_EN_PROCESO` con `Retry-After: 1`.
4. Al confirmar, guarda el status y el cuerpo. Los errores `5xx` hacen rollback de la fila para permitir reintentos; los `4xx` deterministas se almacenan.
5. Un job diario elimina registros con `expira_en < now()`. TTL: 7 días.

**Alternativa descartada:** idempotencia solo en memoria o en Redis. Se descarta porque no sobrevive reinicios y no garantiza atomicidad con el cambio de estado.

### 9. Publicación de eventos con Outbox

MassTransit se configura con `AddEntityFrameworkOutbox<BecasDbContext>` usando PostgreSQL, `UseBusOutbox()` y las entidades de Outbox/Inbox en el esquema `becas`. Los handlers publican eventos de integración antes de `SaveChanges`; MassTransit los escribe en `outbox_message` dentro de la misma transacción. El dispatcher de Outbox los entrega a RabbitMQ después del commit.

La publicación por Outbox es una decisión local de fiabilidad para los eventos que reciben `MS-AUD` y `MS-PLT`; DEC-08 no obliga a usar ese patrón. Los eventos se declaran como contratos inmutables en `Application/IntegrationEvents` (records), no como clases de dominio. Los exchanges de salida se nombran `Ascenso.Becas:<Evento>`. MS-BEC no mantiene colas ni Inbox para catálogos de MS-PRG.

**Alternativa descartada:** publicar directo a RabbitMQ dentro del handler. Se descarta porque un fallo del broker dejaría estados persistidos sin evento.

### 10. Hangfire y expiración

Hangfire usa PostgreSQL con esquema `hangfire`, cola `critical` para expiraciones y `default` para limpieza. `ExpirarOfertaBecaJob` se programa al emitir con `BackgroundJob.Schedule(..., TimeSpan.FromDays(15))` y su id se guarda en `OfertaBeca.referenciaJobExpiracionHangfireId`.

Para cubrir la ventana entre el commit y la programación del job, un job recurrente `ReconciliarOfertasPendientesJob` (cada 5 minutos) busca ofertas `PENDIENTE_RESPUESTA` con `fecha_vencimiento_aceptacion <= now()` y ejecuta la misma lógica. Ambos caminos son idempotentes y usan `SELECT ... FOR UPDATE`; si la oferta ya no está pendiente, no hacen nada.

Al aceptar, rechazar o anular una oferta, MS-BEC intenta borrar su job de expiración después del commit local. Si Hangfire no confirma la cancelación o falla, se registra una advertencia y el job/reconciliador vuelve a leer el estado; una oferta que ya no esté pendiente no se expira.

El dashboard de Hangfire solo se habilita en desarrollo o con política administrativa; en producción se protege con el mismo esquema de Keycloak y no se expone por el gateway.

**Alternativa descartada:** un `Timer` en memoria. Se descarta porque no sobrevive reinicios ni despliegues.

### 11. Archivos y carta de otorgamiento

El puerto `IAlmacenamientoArchivos` recibe un `Stream`, content type y ruta lógica, calcula SHA-256 y devuelve una referencia estable. En desarrollo y CI, `Storage:Provider=Local` sigue siendo el valor predeterminado y no solicita credenciales. El modo optativo `Storage:Provider=Firebase` con `Storage:Firebase:EmulatorHost` y bucket configurados construye un cliente `Google.Cloud.Storage.V1` con base URI del emulador y sin credenciales. No se debe configurar un host de emulador en producción. Cloud Storage for Firebase real requiere Blaze y una identidad externa con IAM; no se provisionan bucket ni credenciales reales en este cambio.

PostgreSQL conserva la referencia estable `gs://`, hash, tamaño y MIME; no almacena URLs firmadas. En cloud, el adaptador genera una URL firmada limitada al objeto y a 15 minutos después de autorizar la consulta. En emulador, donde no hay identidad firmante cloud, devuelve una URL local de descarga del emulador; el host de descarga puede ser distinto del host al que accede la API en Compose. El acceso a ese enlace se gobierna con las reglas locales del emulador, que no se publican al bucket cloud. Las Firebase Security Rules productivas previstas niegan acceso directo a clientes y no sustituyen IAM del backend. Las pruebas automáticas no usan proyectos reales; la prueba de ida y vuelta contra el emulador es optativa. Las rutas son inmutables:

- `becas/{becaId}/ofertas/{ofertaId}/carta-otorgamiento.pdf`
- `becas/{becaId}/compromisos/{compromisoId}/intento-{n}.pdf`

La carta se genera con `PdfSharpCore` a partir de una plantilla simple (datos de la fundación, estudiante, programa, periodo, cobertura, monto y vigencia). El PDF se sube antes de confirmar la transacción local; si la subida falla, la emisión falla y no se persiste la oferta. El hash se calcula sobre los bytes del PDF y se guarda en `hash_carta_sha256`.

Para el compromiso se valida que el archivo sea PDF, que no supere 5 MB y que el hash no coincida con un intento anterior del mismo compromiso; un intento repetido se registra como nuevo `numeroIntentoCarga` solo si el anterior fue rechazado.

**Alternativa descartada:** almacenar binarios en PostgreSQL. Se descarta porque los archivos se mantienen en el proveedor de almacenamiento.

### 12. Observabilidad, errores y protección de datos

- Serilog con salida JSON a consola y enriquecimiento con `CorrelationId`, `TraceId`, `SpanId` y `Service=ms-bec`.
- OpenTelemetry para trazas y métricas; exportador OTLP configurable y consola en desarrollo. Se instrumentan ASP.NET Core, HttpClient, Npgsql, MassTransit y Hangfire.
- Middleware de correlación: acepta `X-Correlation-Id` o genera uno; lo devuelve en la respuesta y lo propaga a clientes HTTP y eventos.
- Los logs enmascaran OTP, números de cuenta, documentos y correos. Los DTOs de eventos solo llevan identificadores.
- Health checks: `live` sin dependencias; `ready` con PostgreSQL, RabbitMQ y migraciones aplicadas. Si una dependencia falla, `ready` responde `503`.
- ProblemDetails estándar; no se filtran stack traces en producción.

### 13. Pruebas

- **Dominio:** tabla de transiciones completa, estados terminales, justificación mínima, no doble beneficio, snapshots, compuerta de compromiso y cálculo de montos por modalidad.
- **Aplicación:** handlers con repositorios y puertos falsos; verificación de eventos, idempotencia y mapeo de errores.
- **Arquitectura:** NetArchTest para las reglas de dependencia.
- **Integración:** Testcontainers con PostgreSQL y RabbitMQ; migraciones desde cero, índices únicos, trigger de historial, bloqueo por estudiante, publicación Outbox, expiración de oferta, API con autenticación de prueba y WireMock para `MS-POS`/`MS-PRG`.
- **Contratos:** pruebas de serialización de eventos y DTOs internos; validación de OpenAPI.
- **Seguridad:** tokens sin 2FA, sin `postulante_id`, sin alcance de programa y llamadas internas sin service token.
- **Cobertura:** mínimo 80% en `Domain` + `Application`; el pipeline falla si baja.

Se usa un `WebApplicationFactory` con un esquema de autenticación de prueba para no depender de Keycloak en cada test; la configuración real de Keycloak se valida en un test de configuración y en el entorno local.

### 14. Entorno local y CI

- `compose.yaml` con PostgreSQL 17, RabbitMQ 4 (management), Keycloak 26, un perfil opcional para la API y un servicio `dev-stubs` (WireMock o API mínima) que simula `MS-POS`/`MS-PRG` con datos semilla. Healthchecks y volúmenes persistentes.
- `deploy/keycloak/ascenso-realm.json` con realm `ascenso`, clientes `ms-bec` y `ms-bec-internal`, roles base y usuarios de prueba. El client interno usa *client credentials* y scopes `becas.internal.read`.
- Compose y GitHub Actions usan almacenamiento local por defecto o adaptadores falsos para pruebas, sin credenciales ni llamadas a proyectos reales. Compose permite apuntar explícitamente MS-BEC a un emulador accesible en la red; CI no activa ese modo automáticamente. El adaptador cloud real requiere bucket e identidad externa. Este cambio no modifica otros microservicios.
- `Makefile` con `up`, `down`, `migrate`, `run`, `test`, `format`; `README.md` con requisitos y pasos.
- `Dockerfile` multi-stage, usuario no root y `HEALTHCHECK`.
- CI en GitHub Actions: restore bloqueado, build `-warnaserror`, `dotnet format --verify-no-changes`, pruebas unitarias/arquitectura, pruebas de integración con Docker, cobertura y build de imagen. Se publica el artefacto de cobertura.

**Alternativa descartada:** aplicar migraciones automáticamente al arrancar en todos los entornos. Se descarta porque varios pods podrían competir; en producción se ejecuta un paso de migración previo y `Database:AutoMigrate` queda en `false`.

## Risks / Trade-offs

### Política de pausas (20.4)

`CondicionesPermanencia` en el DDD y MS-PRG define
`duracionMaximaPausaPeriodos`; no define requisitos libres de reactivación.
MS-BEC consulta el máximo vigente por programa y periodo, y conserva la regla
académica del DDD: un reporte nuevo aprobado con evaluación favorable. El
cliente HTTP de MS-BEC espera una ruta interna de política de pausas, descrita
en `docs/contratos/ms-bec/politica-pausas.md`. MS-PRG todavía no la publica,
por lo que la operación falla cerrada y 20.4 sigue pendiente de integración.

| Riesgo | Mitigación |
| :--- | :--- |
| Los contratos HTTP de condiciones de `MS-PRG`, periodo actual de `MS-PLT` y transición a otorgada de `MS-POS` no incluyen esquemas JSON completos en la especificación maestra. | MS-BEC documenta y prueba los payloads esperados con WireMock; se mantienen pendientes de validación por los equipos propietarios antes de considerarlos contratos confirmados. |
| Los claims `postulante_id` y `programa_ids` requieren cambios en `MS-PLT`/Keycloak. | Se definen como contrato de identidad y se valida en pruebas; si faltan, el servicio falla cerrado (`401`/`403`), nunca autoriza de más. |
| La emisión hace llamadas síncronas a `MS-PRG` antes del commit local; una caída puede dejar estados divergentes. | Las intenciones duraderas y claves de idempotencia permiten reintento local. Falta verificar con MS-PRG real la recuperación, la idempotencia y la resolución de reservas vencidas en 15.4; los eventos no sustituyen las operaciones REST. |
| El índice único parcial no cubre todos los casos de acumulación (una beca acumulable y otra no). | La regla se valida en el dominio con aislamiento `Serializable` y bloqueo por estudiante; el índice es una defensa adicional, no la única. |
| El emulador implementa solo una parte de la API de Cloud Storage y sus reglas locales no representan IAM productivo; la integración cloud real tampoco se ejercita contra un bucket real. | Se comprueba el ciclo de objetos contra el emulador local y se mantiene `Local` como predeterminado. Las URLs del emulador se habilitan solo con configuración explícita; antes de activar cloud se verifican Blaze, IAM, cuotas y contratos en un entorno controlado. |
| Hangfire y MassTransit comparten PostgreSQL y pueden competir por conexiones. | Se usan pools separados, límites de workers y healthchecks; el esquema `hangfire` se mantiene aislado. |
| El bloqueo `FOR UPDATE` puede aumentar la contención en becas muy activas. | Las operaciones son por beca/estudiante y de corta duración; se monitorea la latencia y se mantiene el timeout de 3 s para dependencias. |
| El endpoint de condiciones de MS-PRG puede no estar disponible o devolver un esquema incompleto. | MS-BEC falla cerrado antes de reservar o crear la oferta; el contrato incluye todos los metadatos necesarios y se verifica con pruebas HTTP locales. La integración real requiere validación del equipo propietario. |

## Migration Plan

1. Crear la base `ascenso_becas`, el usuario de aplicación y los esquemas `becas` y `hangfire` en el entorno destino.
2. Registrar el cliente `ms-bec` y el cliente de servicio `ms-bec-internal` en Keycloak; cargar roles, scopes y mappers de claims.
3. Mantener `Storage:Provider=Local` por defecto en desarrollo y CI. Para probar archivos con el emulador, configurar explícitamente Firebase, bucket y host del emulador y las reglas locales; antes de activar Cloud Storage real, confirmar Blaze, región, bucket, cuotas e IAM mínimo. Este cambio no aprovisiona recursos ni usa credenciales reales.
4. Declarar los exchanges de salida de `MS-BEC` para auditoría y comunicaciones. Configurar los clientes REST internos de `MS-PRG` sin suscribir consumidores de catálogo.
5. Ejecutar `dotnet ef database update` como paso previo al despliegue de la API. La migración correctiva primero rellena `nombre_programa_snapshot` para becas legadas solo si `occurred_at` y `fecha_ultima_actualizacion` de `programa_beca_ref` no son posteriores a `Beca.fecha_creacion`, y luego elimina las tres tablas espejo. Verificar en una copia con datos previos tanto la copia admisible como el `null` de registros sin una proyección temporalmente confiable.
6. Desplegar la API y verificar `/health/ready`, el dashboard de Hangfire y la publicación de un evento de prueba en Outbox.
7. Rollback: desplegar la imagen anterior; las migraciones son forward-only en producción. Si se requiere revertir el esquema en un entorno no productivo, se restaura el snapshot previo. No se elimina el esquema en producción durante un rollback.

## Open Questions

- Confirmar con `MS-PRG` la ruta interna y el payload de condiciones, incluidos código, nombre, duración, acumulación, exigencia de firma, estado, cobertura, permanencia, arancel y convenio. Su API actual todavía no ofrece el contrato del DDD.
- Confirmar con `MS-POS` que `adjudicable` devuelve `carreraId` y `universidadAliadaId`, necesarios para seleccionar el arancel y validar el convenio.
- Confirmar con `MS-POS`, `MS-PRG` y `MS-PLT` los ejemplos HTTP añadidos a `docs/contratos/ms-bec/identidad-integraciones.md`, incluyendo la URL base de MS-PLT para el entorno de ejecución.
- Confirmar con `MS-PLT` el nombre final de los claims `postulante_id` y `programa_ids` y el valor de `acr` para 2FA. Se mantienen configurables para no bloquear el desarrollo.
