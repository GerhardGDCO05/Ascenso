## Context

`MS-PLT` (`Ascenso.Plataforma`) cubre BC-01 (identidad/RBAC, ya implementado en `rf37-1`/`rf37-2`) y la parte de comunicaciones de BC-08. Estado real observado antes de diseñar:

- Esquema `plataforma`, `PlataformaDbContext` con `Permiso`, `Rol`, `RolPermiso`, `Persona`, `Usuario`, `AsignacionRol`; 2 migraciones (`InicialRbacPlataforma`, `AgregarUsuariosInternosYAsignaciones`). `ApplyConfigurationsFromAssembly`.
- Mensajería: solo **publicación** (`IPublicadorEventosPlataforma`, `Mensajeria:Habilitada=false` por defecto). No hay consumidores, ni Inbox, ni Outbox.
- Sin Hangfire, sin SMTP, sin entidad `Notificacion` ni `PlazoVigilado`.
- PBAC: `PoliticasPermisosPlataforma` + `[TypeFilter(typeof(FiltroSegundoFactorRequerido))]`; `IUsuarioActual.UsuarioId` toma el `sub` del JWT.
- `mensajeria:atender_postulaciones` ya existe y lo poseen `DIRECCION` y `COORDINADOR_PROGRAMA`. `MIEMBRO_COMITE` **no** lo posee (solo `evaluaciones:calificar` y `evaluaciones:registrar_propia`), por lo que la bandeja propia no puede depender de ese permiso.
- `Usuario.Id` (UUIDv7 local) y `Usuario.KeycloakSubjectId` (`sub` del JWT) son identificadores distintos; los eventos de `MS-POS` identifican al evaluador por su `sub`.
- `ms-prg` aporta el patrón de Hangfire (`ConfiguracionHangfire` en `Api`, jobs en `Infrastructure/Trabajos`, `Hangfire:Habilitado`).
- `MS-POS` (RF-06/RF-08/RF-39 ya implementados) **no publica hoy** eventos de asignación, evaluación completada ni desasignación hacia `MS-PLT`; el catálogo del DDD V7 §6.1 solo nombra `EvaluadoresAsignadosAPostulacion`.

Restricciones: Domain puro, sin setters públicos, nombres de negocio en español, `CancellationToken` en toda operación asíncrona, relojes inyectados (`TimeProvider`), PostgreSQL real en pruebas de integración.

## Goals / Non-Goals

**Goals:**
- Notificar al evaluador (correo + bandeja interna) de forma automática, agrupada y sin PII (HU 31.1).
- Recordar de forma idempotente y agrupada los cierres próximos solo a quien conserva pendientes (HU 31.2).
- Dejar `Notificacion`, `ConfiguracionRecordatorio`, `PlazoVigilado` y `RegistroRecordatorio` reutilizables por RF-29/RF-30 sin implementarlos.

**Non-Goals:**
- `LoteEnvioMasivoNotificacion`, `PlantillaNotificacion`, recordatorios de documentos/renovación/reportes, reintentos programados de correos fallidos, WebSockets/tiempo real, cambios en `CatalogoRbacSistema`, cualquier cambio en otros microservicios.

## Decisions

### D1. Modelo de dominio (carpeta `Domain/Comunicaciones/`)

Enumeraciones (PascalCase en C#, `VARCHAR` en MAYÚSCULAS en BD; el DDD V7 no lista sus valores, se define el mínimo necesario y se extiende después):

| Enum | Valores iniciales |
|---|---|
| `TipoPlazoVencimiento` | `EvaluacionComite` (`EVALUACION_COMITE`) |
| `TipoHitoNotificacion` | `AsignacionComite`, `RecordatorioEvaluacionComite` |
| `CanalNotificacion` | `CorreoEInterna` |
| `PrioridadNotificacion` | `Normal`, `Alta` (asignación = `Normal`, recordatorio con ≤ 2 días = `Alta`) |
| `EstadoEnvioNotificacion` | `Pendiente`, `Enviada`, `Fallida` |

| Pieza | Tipo DDD | Responsabilidad |
|---|---|---|
| `Notificacion` | Agregado (`AggregateRoot<Guid>`) | Copia de bandeja interna + estado del correo. Métodos: `CrearParaComite(...)`, `MarcarEnviada(ahora)`, `MarcarFallida(detalle, ahora)`, `MarcarLeida(usuarioId, ahora)` (lanza si el usuario no es el destinatario). |
| `ConfiguracionRecordatorio` | Agregado | Días de anticipación por `(programaBecaId, tipoPlazo)`. `Crear(...)`, `ActualizarDias(dias, activo)`. Valida lista no vacía, enteros 1–30 y sin duplicados; `excluirSiCumplido` siempre `true`. |
| `PlazoVigilado` | Entidad (`EntidadAuditable`, read model operativo) | Un plazo por asignación. `Registrar(...)`, `MarcarCumplido(ahora)` idempotente. |
| `RegistroRecordatorio` | Entidad inmutable (`EntidadInmutable`) | Huella de idempotencia de un recordatorio enviado. |

Puertos de dominio (`Domain/Interfaces/`): `INotificacionRepository`, `IConfiguracionRecordatorioRepository`, `IPlazoVigiladoRepository`, `IRegistroRecordatorioRepository`. Puerto de aplicación: `IServicioCorreoElectronico` (`EnviarAsync(destinatario, asunto, cuerpo, ct)`) y `IResolvedorDestinatarioCorreo` (o método equivalente en `IUsuarioRepository`) para obtener correo y estado a partir del `sub`.

### D2. Esquema de datos (EF Core, esquema `plataforma`, columnas `snake_case`)

**`notificaciones`**: `id` (PK, UUIDv7), `usuario_destinatario_id` (sub JWT, NOT NULL), `tipo_hito`, `canal`, `prioridad`, `estado_envio`, `intentos_envio` (int), `detalle_error_envio` (varchar 500, NULL), `titulo` (varchar 200), `mensaje` (varchar 2000), `accion_esperada` (varchar 200, NULL), `url_accion` (varchar 500, NULL), `entidad_tipo` (varchar 40), `entidad_id` (uuid), `leida` (bool), `fecha_envio` (NULL), `fecha_lectura` (NULL) + columnas de auditoría/`version` de `EntidadAuditable`.
Índices: `(usuario_destinatario_id, leida, fecha_creacion DESC)` para la bandeja. Las columnas `lote_envio_masivo_id`, `envio_masivo` y `plantilla_codigo` del DDD **no** se crean ahora; RF-29 las añadirá con su propia migración.

**`configuraciones_recordatorio`**: `id`, `programa_beca_id`, `tipo_plazo`, `dias_anticipacion` (`integer[]` Npgsql), `canal`, `excluir_si_cumplido`, `activo` + auditoría/`version`. **Único** `(programa_beca_id, tipo_plazo)`.

**`plazos_vigilados`**: `id`, `tipo_plazo`, `referencia_id` (= `asignacionEvaluacionId`), `usuario_destinatario_id`, `programa_beca_id`, `convocatoria_id`, `codigo_expediente` (varchar 40), `nombre_programa` (varchar 200), `fecha_limite` (`date`), `cumplido`, `fecha_cumplimiento` (NULL) + auditoría/`version`. **Único** `(tipo_plazo, referencia_id, usuario_destinatario_id)`. Índice de barrido `(tipo_plazo, cumplido, fecha_limite)`.
`convocatoria_id`, `codigo_expediente` y `nombre_programa` son extensiones mínimas al `PlazoVigilado` del DDD V7 (necesarias para agrupar y redactar el mensaje sin llamadas síncronas); ninguno es PII.

**`registros_recordatorio`**: `id`, `tipo_plazo`, `referencia_id` (= `convocatoriaId` para `EVALUACION_COMITE`), `usuario_destinatario_id`, `dias_anticipacion` (int), `notificacion_id` (uuid, sin FK dura para no acoplar el ciclo de vida), `fecha_creacion`. **Único** `(tipo_plazo, referencia_id, usuario_destinatario_id, dias_anticipacion)` (RN-PLT-06).

**Idempotent Inbox**: tablas `inbox_state`, `outbox_message` y `outbox_state` de `MassTransit.EntityFrameworkCore` (requeridas por el middleware aunque solo se use el Inbox) en el esquema `plataforma`, registradas con `AddInboxStateEntity()`, `AddOutboxMessageEntity()` y `AddOutboxStateEntity()`. La clave de deduplicación es el `MessageId`; el contrato exige `MessageId = eventId`.

### D3. Contratos de eventos de integración consumidos (de `MS-POS`)

Todos viajan en el sobre `EventoIntegracion<TPayload>` (`eventId`, `occurredAt`, `correlationId`, `producer = "ms-postulaciones"`, `aggregateId`, `payload`) y **no contienen PII del postulante**.

1. `EvaluadoresAsignadosAPostulacion` (nombre del catálogo DDD §6.1). Una operación de asignación o reasignación = un evento. Payload: `convocatoriaId`, `programaBecaId`, `nombrePrograma`, `fechaLimiteEvaluacion` (`yyyy-MM-dd`), `motivo` (`ASIGNACION_INICIAL` | `REASIGNACION_CONFLICTO`), `asignaciones[]` con `{ asignacionEvaluacionId, evaluadorId (sub), codigoExpediente }`. El consumidor agrupa `asignaciones` por `evaluadorId` y genera **una `Notificacion` por evaluador**.
2. `EvaluacionCompletada`. Payload: `asignacionEvaluacionId`, `evaluadorId`. Marca `cumplido = true` el `PlazoVigilado` correspondiente.
3. `AsignacionEvaluacionDesasignadaPorConflicto`. Payload: `asignacionEvaluacionId`, `evaluadorId`. Marca `cumplido = true` (el plazo deja de contar como pendiente). El nuevo evaluador llega por un evento `EvaluadoresAsignadosAPostulacion` con `motivo = REASIGNACION_CONFLICTO`.

Los eventos 2 y 3 no están en el catálogo §6.1 y **deben acordarse con el integrante responsable de MS-POS**; este cambio los define como contrato mínimo propuesto. Los consumidores toleran eventos sobre asignaciones desconocidas (no-op) y orden invertido entre evento 2/3 y evento 1 (un cumplido llegado antes que el alta se ignora y se registra en log; riesgo aceptado, ver Riesgos).

### D4. Capa de Aplicación (`Application/Comunicaciones/`)

- Comandos: `NotificarAsignacionEvaluadoresCommand` (+Handler), `MarcarPlazoComiteCumplidoCommand` (+Handler; sirve a los eventos 2 y 3), `EnviarRecordatoriosPreventivosCommand` (+Handler), `ConfigurarRecordatoriosComiteCommand` (+Handler/Validator), `MarcarNotificacionLeidaCommand` (+Handler).
- Consultas: `ObtenerConfiguracionRecordatoriosComiteQuery`, `ListarMisNotificacionesQuery` (paginada, `soloNoLeidas`, `tamanoPagina` máx. 50).
- `NotificarAsignacionEvaluadoresCommandHandler`: por evaluador → registra `PlazoVigilado` (idempotente por clave única) + crea `Notificacion` agrupada → persiste en una transacción → **después del commit** resuelve el correo y envía; actualiza `estado_envio`. Un fallo SMTP deja `Fallida` y **no** lanza (no se reentrega el mensaje); se registra en log.
- `EnviarRecordatoriosPreventivosCommandHandler`: con `hoy = DateOnly.FromDateTime(ahoraUtc.ToOffset(TimeSpan.FromHours(-4)).DateTime)` (zona horaria `America/Caracas`, UTC−4 — guardrail DDD V7), por cada `PlazoVigilado` pendiente (`cumplido == false`, `fechaLimite >= hoy`, evaluador activo) calcula `dias = fechaLimite - hoy`; si `dias ∈ diasAnticipacion` del programa (configuración activa o **valor por defecto `[5, 2]` si no existe configuración**), agrupa por `(usuarioDestinatarioId, programaBecaId, convocatoriaId, fechaLimite)`, omite grupos con `RegistroRecordatorio` ya existente `(EVALUACION_COMITE, convocatoriaId, usuarioDestinatarioId, dias)`, crea `Notificacion` + `RegistroRecordatorio` en una transacción y envía el correo tras el commit. La carrera entre dos ejecuciones concurrentes se resuelve con el índice único (la perdedora traduce `ExcepcionConflictoConcurrencia`/violación única a no-op). Devuelve un resumen (`enviados`, `omitidosPorIdempotencia`).
- Mensajes: solo `codigoExpediente`, `nombrePrograma`, `fechaLimite`, conteo y URLs. Un `ConstructorMensajeComite` puro (Application) arma título/mensaje y es el **único** punto de composición, cubierto por una prueba que verifica ausencia de PII.
- URLs: `Comunicaciones:UrlBaseFrontend` + rutas configurables `RutaRubrica` (`/evaluaciones/convocatorias/{convocatoriaId}/rubrica`) y `RutaFormularioCalificacion` (`/evaluaciones/convocatorias/{convocatoriaId}`), con marcadores `{convocatoriaId}`/`{programaBecaId}`.
- Correo del evaluador: se resuelve por `Usuario.KeycloakSubjectId == sub` (respaldo: `Usuario.Id == sub`) con `Persona.Email`, solo si `Estado == Activo`. Si no se encuentra, la `Notificacion` interna se conserva y el envío queda `Fallida` con detalle `DESTINATARIO_SIN_CORREO`.

### D5. Mensajería (Infraestructura)

- Consumidores MassTransit en `Infrastructure/Adapters/Mensajeria/Consumidores/`: `EvaluadoresAsignadosAPostulacionConsumidor`, `EvaluacionCompletadaConsumidor`, `AsignacionEvaluacionDesasignadaPorConflictoConsumidor`. Delgados: validan el sobre y delegan en el handler de Application.
- Activos solo con `Mensajeria:Habilitada=true`. Se extiende `RegistrarMensajeria` con `AddConsumer<...>()`, `AddEntityFrameworkOutbox<PlataformaDbContext>(o => o.UsePostgres())` (sin `UseBusOutbox`, es decir, solo Inbox) y un `ReceiveEndpoint` por consumidor con `UseEntityFrameworkOutbox<PlataformaDbContext>(contexto)`. Los eventos publicados por `MS-PLT` mantienen el publicador actual. Con `Habilitada=false` (por defecto, tests) no se registra nada y los handlers siguen siendo invocables directamente.
- Pruebas con `MassTransit.TestFramework` (`AddMassTransitTestHarness`) sobre PostgreSQL real (Testcontainers) para verificar deduplicación por `eventId`.

### D6. Hangfire (patrón `ms-prg`, `DEC-08` / DDD §6.3)

- Paquetes `Hangfire`, `Hangfire.AspNetCore`, `Hangfire.PostgreSql` en `Directory.Packages.props` (versiones de `ms-prg`).
- `Api/Configuracion/ConfiguracionHangfire.cs` (`AgregarHangfirePlataforma`, `UsarHangfirePlataforma`), `Hangfire:Habilitado` (`false` por defecto en `appsettings.json`, consistente con `Mensajeria:Habilitada`, `Smtp:Habilitado` y `KeycloakAdmin:Habilitado`, activable por configuración), `AddHangfireServer` con `Queues = ["background-low"]`, `WorkerCount = 1`.
- `Infrastructure/Trabajos/EnviarRecordatoriosPreventivosJob.cs`: crea un *scope*, invoca `EnviarRecordatoriosPreventivosCommandHandler` y no contiene lógica de negocio. Job recurrente `enviar-recordatorios-preventivos` con `[Queue("background-low")]`, cron `Hangfire:CronRecordatoriosPreventivos` (por defecto `0 12 * * *`, UTC = 08:00 en UTC−4) y `RecurringJobOptions { TimeZone = TimeZoneInfo.Utc }`.
- Hangfire comparte la cadena `ConnectionStrings:Plataforma`; el esquema de Hangfire se crea por la librería (`hangfire`), fuera de las migraciones EF.

### D7. Correo electrónico (SMTP)

`Infrastructure/Adapters/Correo/`: `OpcionesSmtp` (`Habilitado=false`, `Host`, `Puerto`, `UsarSsl`, `Usuario`, `Contrasena`, `RemitenteDireccion`, `RemitenteNombre`, `TimeoutSegundos`), `ServicioCorreoSmtp` (`System.Net.Mail.SmtpClient`, sin paquetes adicionales) y `ServicioCorreoSinOperacion` (log y retorno exitoso). Registro condicionado a `Smtp:Habilitado`, calcado de `KeycloakAdmin`/`Mensajeria`. La contraseña nunca se registra en logs. Pruebas del adaptador contra un servidor SMTP falso en proceso (listener TCP mínimo) o doble del puerto; la cobertura del adaptador SMTP real se limita a construcción de `MailMessage`.

### D8. API y seguridad

Controladores en `Api/Controllers/v1/`:

| Método y ruta | Autorización | Resultado |
|---|---|---|
| `GET /api/v1/programas/{programaBecaId}/configuracion-recordatorios/evaluacion-comite` | Política `mensajeria:atender_postulaciones` + 2FA | `200` con días (configuración efectiva: persistida o por defecto `[5,2]`) |
| `PUT /api/v1/programas/{programaBecaId}/configuracion-recordatorios/evaluacion-comite` | Ídem | `200` upsert; `400 DIAS_ANTICIPACION_INVALIDOS`; `404 PROGRAMA_NO_ENCONTRADO` (vía `IValidadorProgramasClient`, sin filtrar aún por `programa_ids`) |
| `GET /api/v1/notificaciones/mias?soloNoLeidas=&pagina=&tamanoPagina=` | Autenticado + 2FA (`FiltroSegundoFactorRequerido`); **sin permiso** y filtrado estricto por `IUsuarioActual.UsuarioId` | `200` paginado |
| `POST /api/v1/notificaciones/{notificacionId}/lectura` | Ídem | `204`; `404 NOTIFICACION_NO_ENCONTRADA` si no existe o es de otro usuario (sin filtrar existencia) |

Se agrega la política `PoliticasPermisosPlataforma.AtencionPostulaciones` (constante del permiso ya existente) sin tocar `CatalogoRbacSistema`. Los DTO de respuesta de notificaciones solo exponen campos del modelo (sin datos de postulantes). Errores de dominio se mapean en `ManejadorExcepcionesDominio` siguiendo el patrón existente.

### D9. Pruebas (estándar `ascenso-testing-ddd` v2)

Carpeta `RF31_ComunicacionComite/` en `Domain.Tests`, `Application.Tests` e `IntegrationTests`, AAA explícito, Object Mother + `CrearSut` local, `FluentAssertions`, `FakeTimeProvider` con fechas literales, `NSubstitute` 6.2.0, PostgreSQL real con `Testcontainers.PostgreSql`, `MassTransit.TestFramework`, cobertura ≥ 90 %. Formato: `dotnet format --include <archivos tocados>` (evita reescritura masiva de CRLF en Windows). Se revisan **todas** las `WebApplicationFactory`/`ConfigureTestServices`/`WithWebHostBuilder` de `IntegrationTests` y se registra `Hangfire:Habilitado=false`, `Smtp:Habilitado=false` y los dobles requeridos.

## Risks / Trade-offs

- [`MS-POS` aún no publica los eventos] → Contrato propuesto en D3; los consumidores y pruebas del cambio no dependen de `MS-POS`. Hasta que se publiquen, HU 31.1/31.2 no se activan de extremo a extremo. Coordinar con el responsable de MS-POS (no se modifica su código).
- [`Usuario.Id` ≠ `sub` de Keycloak] → Resolución por `KeycloakSubjectId` con respaldo por `Id`. Si un usuario no tiene `KeycloakSubjectId` vinculado (p. ej. Keycloak deshabilitado en desarrollo), no hay correo y la notificación queda `Fallida`.
- [Orden de eventos invertido: `EvaluacionCompletada` antes que la asignación] → No-op con log; riesgo bajo por causalidad en origen.
- [Coincidencia exacta de días (`dias ∈ diasAnticipacion`)] → Si el servicio estuvo caído el día exacto, ese recordatorio no se envía a posteriori. Aceptado; Hangfire reintenta fallos del job el mismo día y el cron diario es idempotente.
- [Husos horarios] → "Hoy" se calcula en zona `America/Caracas` (UTC−4, guardrail DDD V7: `DateOnly.FromDateTime(ahoraUtc.ToOffset(TimeSpan.FromHours(-4)).DateTime)`); el cron por defecto (`0 12 * * *` UTC) equivale a 08:00 en UTC−4. `fechaLimite` es `date` sin hora.
- [Reintentos de correos `Fallida`] → Fuera de alcance; quedan visibles en la bandeja interna y con `estado_envio` consultable.
- [Hangfire y MassTransit añaden tablas fuera del modelo de dominio] → Se aíslan por esquema (`hangfire`) o se registran en la migración propia del cambio (`inbox_state`).
- [Concurrencia de recordatorios] → Índice único en `registros_recordatorio` como mecanismo de exclusión; el handler trata la violación como no-op.

## Migration Plan

1. Migración EF Core `AgregarComunicacionComite` (4 tablas + `inbox_state`), aditiva y sin datos previos.
2. Despliegue con `Mensajeria:Habilitada=false`, `Smtp:Habilitado=false`, `Hangfire:Habilitado=false` en entornos sin dependencias; habilitar progresivamente.
3. Rollback: desactivar los tres flags; la migración es aditiva y puede revertirse con `Down`.

## Open Questions

Decisiones confirmadas por el solicitante:
- Anticipación por defecto: `[5, 2]` cuando el programa no tiene configuración guardada.
- Rutas frontend configurables en `Comunicaciones`: `RutaRubrica = /evaluaciones/convocatorias/{convocatoriaId}/rubrica` y `RutaFormularioCalificacion = /evaluaciones/convocatorias/{convocatoriaId}`.
- Alcance del Coordinador en `PUT`: basta validar existencia del programa mediante `IValidadorProgramasClient` (sin filtrar por `programa_ids` todavía).
- Coincidencia exacta de días con cron diario (`0 12 * * *` UTC) y cálculo de `"hoy"` en `America/Caracas` (UTC−4).
- `Hangfire:Habilitado = false` por defecto en `appsettings.json` (activable por configuración).

Pendiente de coordinación externa (fuera del alcance de `ms-plt`): publicación de los eventos 2 y 3 desde `MS-POS`.
