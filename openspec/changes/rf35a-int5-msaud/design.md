# Design

## Context

`MS-AUD` cuenta con su fundación hexagonal (`tech-setup-int5-msaud`), pero aún no tiene persistencia ni mensajería. `HU-35A` exige registrar automáticamente cada decisión con usuario resolutor, fecha/hora, tipo de decisión y justificación obligatorios, en una bitácora que no pueda editarse ni borrarse (`RN-AUD-01`). Los eventos actuales de `MS-BEC` (`docs/contratos/ms-bec/eventos.md`) no incluyen usuario resolutor ni justificación, por lo que se define un contrato propio de decisión auditable.

## Goals / Non-Goals

**Goals:**

- Modelar `RegistroAuditoria` como `EntidadInmutable` con cadena SHA-256 verificable.
- Persistir la bitácora en PostgreSQL (esquema `audit`) con bloqueo de `UPDATE`/`DELETE` a nivel de motor.
- Recibir decisiones por RabbitMQ de forma idempotente, sin bloquear al productor.

**Non-Goals:**

- Consulta, permisos por rol y verificación de integridad de la bitácora (`HU-35B`, `rf35b-int5-msaud`).
- Modificar el código de otros microservicios.

## Decisions

### 1. Modelo de dominio

- `RegistroAuditoria : EntidadInmutable` en `Domain/Auditoria/Agregados/`. Reutiliza `Id` (UUIDv7), `FechaCreacion`, `UsuarioAutorId` (obligatorio) y `CorrelacionId` de la base, y agrega `Secuencia`, `FechaHoraExacta`, `MicroservicioOrigen`, `RolAutor`, `NombreAutor`, `TipoAccion`, `EntidadAfectada`, `IdEntidadAfectada`, `PostulanteEstudianteId?`, `BecaId?`, `ProgramaBecaId?`, `EstadoAnterior?`, `EstadoNuevo`, `MotivoJustificado`, `OperacionCriticaConOtp`, `EventoOrigenId`, `HashAnterior` y `HashRegistro`.
- `NombreAutor` extiende el DDD para mostrar el nombre del responsable (`HU-35B`) sin consultar `MS-PLT` en cada lectura.
- Objeto de valor `DatosDecisionAuditada` (`Domain/Auditoria/ObjetosValor/`): valida los datos obligatorios al construirse y lanza `DecisionAuditadaInvalidaException` (`400 DECISION_AUDITADA_INVALIDA`) si falta alguno, por lo que no puede existir una decisión sin justificación ni usuario resolutor. Trunca la fecha de la decisión a microsegundos, la precisión de PostgreSQL, para que el hash recalculado al leer coincida con el calculado al registrar.
- Fábrica `RegistroAuditoria.Registrar(datos, ultimoEslabon, fechaRegistro)`: calcula `Secuencia` y `HashAnterior` a partir del último eslabón (o del génesis) y el `HashRegistro` del nuevo eslabón. El agregado solo expone `ADatosDecision()` y `TieneHashIntegro()`, sin operaciones de modificación.
- `TipoAccionAuditoria`: `APROBACION`, `RECHAZO`, `OTORGAMIENTO`, `ACTIVACION`, `SUSPENSION`, `REANUDACION`, `REVOCACION`, `RENOVACION`, `CIERRE_OFERTA` (derivados de `HU-35A` y `DEC-03`).
- `CalculadoraHashAuditoria`: SHA-256 hexadecimal sobre una representación canónica (campos separados por `|`, fechas ISO 8601 UTC, nulos como cadena vacía) que incluye `HashAnterior`. Génesis: 64 ceros.

### 2. Aplicación

- `RegistrarDecisionAuditadaCommand` + handler: valida la decisión antes de abrir la transacción; dentro de ella bloquea la cadena, descarta el evento si su `EventoOrigenId` ya existe, obtiene el último eslabón, crea el registro y lo guarda. Devuelve `RegistrarDecisionAuditadaResponse` (`EsDuplicado`, `Secuencia`, `HashRegistro`).
- Puertos: `IRegistroAuditoriaRepository` e `IUnitOfWork`, definidos en `Domain/Interfaces/` como en `MS-PRG`; el reloj se inyecta con `TimeProvider` de .NET para poder fijarlo en las pruebas.

### 3. Persistencia

- `AuditoriaDbContext` (Npgsql) con esquema `audit` y tabla `registro_auditoria` en `snake_case`; enums como `varchar` en mayúsculas.
- Índices únicos en `secuencia` y `evento_origen_id`; índices de consulta en `beca_id`, `postulante_estudiante_id`, `programa_beca_id`, `usuario_autor_id` y `fecha_hora_exacta`.
- Migración con la función `audit.bloquear_modificacion_registro()` y triggers `BEFORE UPDATE OR DELETE` y `BEFORE TRUNCATE` que lanzan excepción.
- Serialización de la cadena con `pg_advisory_xact_lock` dentro de la transacción (`C1`).

### 4. Mensajería

- Contrato `DecisionAuditable` envuelto en `EventoIntegracion<T>` (mismo sobre que `MS-BEC`), en el espacio de nombres `Ascenso.Contratos.Auditoria` para que el tipo de MassTransit coincida entre productores y consumidor.
- Intercambio `Ascenso.Auditoria:DecisionAuditable`; cola `ms-aud.registro-auditoria`, con reintentos exponenciales y cola de error.
- `DecisionAuditableConsumidor` traduce el mensaje al comando. La idempotencia se garantiza por `eventId`: el handler descarta un `EventoOrigenId` ya registrado y el índice único de `evento_origen_id` actúa como segunda barrera, sin necesitar las tablas de _Inbox_ de MassTransit.
- Las decisiones inválidas (`DecisionAuditadaInvalidaException`) no se reintentan y pasan a la cola de error; el resto de fallos se reintenta con espera exponencial.
- La API puede levantarse sin RabbitMQ con `Mensajeria:Habilitada = false`.
- Contrato documentado en `docs/contratos/ms-aud/eventos.md`.

### 5. Pruebas

- **Dominio:** hash determinista, génesis, encadenamiento, detección de manipulación, truncamiento a microsegundos y rechazo de datos obligatorios.
- **Aplicación:** handler con `NSubstitute` (registro, encadenamiento, idempotencia y rechazo sin abrir transacción).
- **Integración:** PostgreSQL real con Testcontainers (migración, trigger, idempotencia y concurrencia) y consumidor con el arnés de pruebas de MassTransit (registro, duplicados y rechazo de mensajes inválidos).

## Risks / Trade-offs

- **[Riesgo] Los productores aún no publican `DecisionAuditable`** → contrato documentado y probado con mensajes de prueba; publicación coordinada con cada integrante.
- **[Trade-off] Bloqueo global de la cadena** → serializa las escrituras de auditoría; aceptable por el bajo volumen y porque los productores publican de forma asíncrona.
- **[Riesgo] Cambio de la representación canónica del hash** → invalidaría registros previos; queda fijada por pruebas de dominio.
