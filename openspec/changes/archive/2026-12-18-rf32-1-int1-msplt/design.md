# Diseño Técnico: Mensajería Contextual en Tiempo Real — Lado Postulante/Becario (`rf32-1-int1-msplt`)

## Contexto y decisiones arquitectónicas

1. **Nomenclatura literal DDD V7 + `ProgramaId`:**
   - Se utiliza la nomenclatura literal del DDD V7 (§2.1): agregado raíz `Consulta` (en `Ascenso.Plataforma.Domain.Mensajeria.Agregados`), entidad inmutable `MensajeConsulta` (en `Ascenso.Plataforma.Domain.Mensajeria.Entidades`), enums `TipoReferenciaConsulta` (`Postulacion = 1` → `POSTULACION`, `Beca = 2` → `BECA`) y `EstadoConsulta` (`Abierta = 1` → `ABIERTA`, `Respondida = 2` → `RESPONDIDA`, `Cerrada = 3` → `CERRADA`).
   - `Consulta` hereda de `AggregateRoot` (UUIDv7 con `Guid.CreateVersion7()`, auditoría local y `Version` con concurrencia optimista `C1`).
   - `Consulta` almacena `ReferenciaId` y mantiene coherentes las columnas `PostulacionId` (`Guid?`) y `BecaId` (`Guid?`) según `TipoReferencia`, además de `ProgramaId` (`Guid` obligatorio, requerido por HU 32.1 para habilitar el filtrado por alcance en HU 32.2).
   - `MensajeConsulta` no expone setters públicos ni métodos de edición o borrado; se crea exclusivamente a través de `Consulta.Crear(...)` y `Consulta.AgregarMensajeSolicitante(...)`.

2. **Ciclo de estados y reglas de dominio:**
   - Toda nueva `Consulta` nace en `EstadoConsulta.Abierta` con exactamente un `MensajeConsulta` inicial y `FechaUltimoMensaje = fechaEnvioUtc`.
   - `Consulta.ValidarTitularidad(Guid usuarioId)`: si `usuarioId == Guid.Empty` o `usuarioId != UsuarioSolicitanteId`, lanza `AccesoConsultaDenegadoException` (`403 ACCESO_CONSULTA_DENEGADO`).
   - `Consulta.AgregarMensajeSolicitante(Guid usuarioSolicitanteId, string rolRemitente, string contenido, int longitudMaximaMensaje, DateTimeOffset ahoraUtc)`:
     - Valida titularidad (`403 ACCESO_CONSULTA_DENEGADO`).
     - Si `Estado == EstadoConsulta.Cerrada`, lanza `ConsultaCerradaException` (`409 CONSULTA_CERRADA`). Según Tabla 3.3 del DDD V7, `CERRADA` es terminal/solo lectura.
     - Valida que `contenido.Trim()` no esté vacío y tenga longitud `<= longitudMaximaMensaje` (`400 MENSAJE_CONSULTA_INVALIDO`).
     - Si `Estado == EstadoConsulta.Respondida`, transiciona automáticamente a `EstadoConsulta.Abierta`.
     - Crea el `MensajeConsulta` con `Id = Guid.CreateVersion7()`, `FechaEnvio = ahoraUtc.ToUniversalTime()`, `Leido = false`, `FechaLectura = null`.
     - Actualiza `FechaUltimoMensaje = mensaje.FechaEnvio`, invoca `ActualizarAuditoria(usuarioSolicitanteId, ahoraUtc)` (incrementa `Version`) y registra `MensajeConsultaEnviadoEvento` con el estado anterior y el estado resultante.
   - `Consulta.RegistrarRespuestaEquipo(...)` NO se expone en endpoints de HU 32.1 (pertenece a HU 32.2), pero el dominio incluye el método `RegistrarRespuestaEquipo(...)` o la transición interna únicamente si resulta necesario para pruebas de transición `RESPONDIDA → ABIERTA` (alternativamente, `Consulta` expone `RegistrarRespuestaEquipo(Guid usuarioEquipoId, string rolEquipo, string contenido, int longitudMaximaMensaje, DateTimeOffset ahoraUtc)` para pruebas deterministas y preparación directa de HU 32.2 sin inventar endpoints REST para el equipo). **Regla estricta:** ningún endpoint REST ni método del Hub en HU 32.1 invoca `RegistrarRespuestaEquipo`.

3. **Integración con `MS-POS` y `MS-BEC` para titularidad de referencia (Fail-Closed + Toggle):**
   - Como `MS-POS` y `MS-BEC` aún no exponen endpoints internos de titularidad, `MS-PLT` define el puerto `IVerificadorTitularidadReferenciaClient` en `Ascenso.Plataforma.Domain.Interfaces`:
     ```csharp
     public sealed record ResultadoVerificacionTitularidad(
         bool Existe,
         bool EsTitular,
         Guid ProgramaId);

     public interface IVerificadorTitularidadReferenciaClient
     {
         Task<ResultadoVerificacionTitularidad> VerificarTitularidadAsync(
             TipoReferenciaConsulta tipoReferencia,
             Guid referenciaId,
             Guid usuarioId,
             Guid? postulanteId,
             CancellationToken ct = default);
     }
     ```
   - **Contrato HTTP interno esperado (cuando el servicio externo está habilitado):**
     - `TipoReferenciaConsulta.Postulacion` → `GET internal/v1/postulaciones/{referenciaId}/titularidad?usuarioId={usuarioId}[&postulanteId={postulanteId}]` sobre `ServiciosExternos:Postulaciones:UrlBase`.
     - `TipoReferenciaConsulta.Beca` → `GET internal/v1/becas/{referenciaId}/titularidad?usuarioId={usuarioId}[&postulanteId={postulanteId}]` sobre `ServiciosExternos:Becas:UrlBase`.
     - Respuesta `200 OK`: `{ "existe": true, "esTitular": true, "programaId": "<guid>" }`.
     - Respuesta `404 Not Found`: retorna `ResultadoVerificacionTitularidad(false, false, Guid.Empty)` → handler lanza `ReferenciaConsultaNoEncontradaException` (`404 REFERENCIA_CONSULTA_NO_ENCONTRADA`).
     - Respuesta `403 Forbidden` o `esTitular == false`: handler lanza `AccesoConsultaDenegadoException` (`403 ACCESO_CONSULTA_DENEGADO`).
     - Timeout (`3 s`), error de red, HTTP `5xx` o JSON inválido: fail-closed con `ServicioReferenciasNoDisponibleException` (`503 SERVICIO_REFERENCIAS_NO_DISPONIBLE`).
     - Si la respuesta externa devuelve `ProgramaId != Guid.Empty`, el handler valida coherencia o utiliza el `ProgramaId` autorizado por el servicio dueño (si el cliente envió un `ProgramaId` distinto al devuelto por el servicio dueño cuando `Habilitado = true`, se toma el `ProgramaId` real del expediente o se rechaza; para evitar incoherencias, cuando `ResultadoVerificacionTitularidad.ProgramaId != Guid.Empty` se exige `programaId == resultado.ProgramaId` o si `resultado.ProgramaId == Guid.Empty` en modo `SinOperacion` se usa el `programaId` validado de la solicitud). **Regla exacta:** si `resultado.ProgramaId != Guid.Empty && resultado.ProgramaId != comando.ProgramaId`, lanzar `AccesoConsultaDenegadoException` (`403`) o `MensajeConsultaInvalidoException` (`400`, código `PROGRAMA_REFERENCIA_INCOHERENTE`). Mejor: en `VerificadorTitularidadReferenciaSinOperacion`, retornar `new ResultadoVerificacionTitularidad(Existe: true, EsTitular: true, ProgramaId: Guid.Empty)` y en el handler resolver `var programaIdEfectivo = verificacion.ProgramaId != Guid.Empty ? verificacion.ProgramaId : comando.ProgramaId;`. Así, cuando `MS-POS`/`MS-BEC` estén activos, siempre prevalece el `ProgramaId` fidedigno del servicio dueño; cuando estén en modo `SinOperacion`, se usa el `comando.ProgramaId` ya validado (`!= Guid.Empty`).
   - Para toda operación sobre una `Consulta` ya persistida (`ObtenerConsulta`, `SincronizarMensajesConsulta`, `EnviarMensajeConsulta`, `ConsultasHub.UnirseAConsulta`, `ConsultasHub.EnviarMensaje`), la titularidad se valida **siempre** en PostgreSQL (`consulta.UsuarioSolicitanteId == usuarioActual.UsuarioId`), sin depender de `MS-POS` ni `MS-BEC`.

4. **Persistencia antes de tiempo real y segundo plano (Orden transaccional estricto):**
   - `CrearConsultaCommandHandler`:
     1. Valida comando (`FluentValidation`: `TipoReferencia`, `ReferenciaId != Empty`, `ProgramaId != Empty`, `Asunto` 1..200, `MensajeInicial` 1..`OpcionesMensajeriaConsultas.LongitudMaximaMensaje`).
     2. Verifica autenticación (`IUsuarioActual`) y titularidad vía `IVerificadorTitularidadReferenciaClient` (`404` si `!Existe`, `403` si `!EsTitular`, `503` si falla el servicio externo).
     3. Ejecuta `_unitOfWork.EjecutarEnTransaccionAsync(...)`: instancia `Consulta.Crear(...)`, llama `_consultaRepository.AgregarAsync(consulta, ct)` y `_unitOfWork.GuardarCambiosAsync(ct)`.
     4. **Post-commit:** consulta `_registroPresencia.HayEquipoConectadoEnConsulta(consulta.Id)`, emite notificación en tiempo real si aplica y publica `ConsultaCreadaEvento` vía `IPublicadorEventosPlataforma.PublicarConsultaCreadaAsync(...)` (si la publicación falla, se captura/registra vía `ILogger` o se deja propagar? **Importante:** la HU dice *"MS-PLT gestiona el aviso correspondiente en segundo plano sin bloquear el envío"*; por lo tanto, el fallo al publicar el aviso asíncrono en RabbitMQ **no** debe revertir el mensaje ya persistido ni devolver `500` al postulante — se registra con `[LoggerMessage]` en nivel `Warning`/`Error` y la respuesta al usuario sigue siendo `201 Created`).
   - `EnviarMensajeConsultaCommandHandler`:
     1. Valida comando (`ConsultaId != Empty`, `Contenido` 1..`LongitudMaximaMensaje`).
     2. Dentro de `_unitOfWork.EjecutarEnTransaccionAsync(...)`: carga `Consulta` por `Id` (`404 CONSULTA_NO_ENCONTRADA`), llama `consulta.AgregarMensajeSolicitante(...)` (valida `403`, `409 CONSULTA_CERRADA`, `400 MENSAJE_CONSULTA_INVALIDO`, transiciona `RESPONDIDA → ABIERTA` e incrementa `Version`), persiste el nuevo mensaje explícitamente con `_consultaRepository.AgregarMensajeAsync(mensaje, ct)` (evitando el problema de EF Core `ValueGeneratedNever` sin `.Include`) y confirma con `_unitOfWork.GuardarCambiosAsync(ct)`.
     3. **Post-commit:**
        - Invoca `_notificadorTiempoReal.NotificarMensajeRecibidoAsync(consulta, mensaje, estadoAnterior, ct)` para difundir por SignalR al grupo `consulta:{consulta.Id}` (y `EstadoConsultaActualizado` si `estadoAnterior != consulta.Estado`). Si el push en tiempo real falla por un error transitorio, se registra con `[LoggerMessage]` sin revertir el mensaje persistido.
        - Consulta `equipoConectado = _registroPresencia.HayEquipoConectadoEnConsulta(consulta.Id)` y publica `MensajeConsultaEnviadoEvento` (incluyendo `EquipoConectadoEnHilo = equipoConectado`) vía `IPublicadorEventosPlataforma.PublicarMensajeConsultaEnviadoAsync(...)` en modo tolerante a fallos (sin bloquear ni fallar la respuesta ya persistida).

5. **SignalR (`/hubs/consultas`), presencia y reconexión stateless:**
   - **Arquitectura Hexagonal limpia:** `Ascenso.Plataforma.Application` **no** puede referenciar `Microsoft.AspNetCore.*` (validado por `DependenciasEntreCapasTests`). Por ello:
     - Los puertos `INotificadorTiempoRealConsulta` y `IRegistroPresenciaConsultas` viven en `Ascenso.Plataforma.Application/Mensajeria/Interfaces/`.
     - Sus implementaciones (`NotificadorTiempoRealConsultasSignalR`, `RegistroPresenciaConsultasEnMemoria`) y el Hub (`ConsultasHub`) viven en `Ascenso.Plataforma.Api/Hubs/` y se registran en `Program.cs` junto a `builder.Services.AddSignalR()`.
   - **Autenticación JWT en SignalR:**
     - `[Authorize]` a nivel de clase `ConsultasHub`.
     - En `Program.cs`, `AddJwtBearer` configura `OnMessageReceived` para leer `context.Request.Query["access_token"]` cuando la ruta comienza por `/hubs/consultas`.
     - En `Program.cs`, la política CORS `"Frontend"` habilita `.AllowCredentials()` únicamente cuando `allowedOrigins.Length > 0` (si está vacío, conserva la configuración actual sin lanzar excepción de ASP.NET Core).
   - **Métodos del Hub `ConsultasHub`:**
     - `Task UnirseAConsulta(Guid consultaId)`: valida que la consulta exista y pertenezca al usuario autenticado (usando `ObtenerConsultaQueryHandler` o `IConsultaRepository`), si falla lanza `HubException("ACCESO_CONSULTA_DENEGADO")` / `HubException("CONSULTA_NO_ENCONTRADA")`; si es válida, agrega `Context.ConnectionId` al grupo `NombreGrupoConsulta(consultaId)` (`$"consulta:{consultaId:D}"`) y registra la conexión en `IRegistroPresenciaConsultas`.
     - `Task SalirDeConsulta(Guid consultaId)`: remueve del grupo y actualiza presencia.
     - `Task<MensajeConsultaDto> EnviarMensaje(Guid consultaId, string contenido)`: invoca `EnviarMensajeConsultaCommandHandler` (si lanza `DomainException` o `ValidationException`, traduce a `HubException($"{codigo}: {mensaje}")` para preservar el código de error exacto en el cliente SignalR).
     - `OnDisconnectedAsync(Exception? exception)`: limpia `Context.ConnectionId` en `IRegistroPresenciaConsultas`.
   - **Eventos emitidos al cliente por el Hub:**
     - `"MensajeRecibido"` → payload `MensajeConsultaDto`
     - `"EstadoConsultaActualizado"` → payload `EstadoConsultaActualizadoDto(ConsultaId, EstadoAnterior, EstadoActual, FechaActualizacionUtc, Version)`
   - **Reconexión sin pérdida de historial:**
     - Endpoint REST `GET /api/v1/consultas/{consultaId}/mensajes?despuesDeFechaUtc={iso8601}&despuesDeMensajeId={guid}&limite={int}` (valor por defecto `limite = 100`, máximo `200`).
     - Ordenamiento determinista: `ORDER BY fecha_envio ASC, id ASC`.
     - Si se envía `despuesDeMensajeId`, busca ese mensaje dentro de la misma consulta (si no existe en la consulta, retorna `404 MENSAJE_CONSULTA_NO_ENCONTRADO` o filtra por su `(FechaEnvio, Id)` exacto usando tupla lexicográfica `(m.FechaEnvio > ref.FechaEnvio) || (m.FechaEnvio == ref.FechaEnvio && m.Id > ref.Id)`).
     - Si solo se envía `despuesDeFechaUtc`, retorna mensajes con `m.FechaEnvio > despuesDeFechaUtc`.
     - Si no se envía ninguno, retorna los mensajes desde el inicio en orden cronológico (hasta `limite`).

6. **Modelo de persistencia PostgreSQL (esquema `plataforma`):**
   - Tabla `plataforma.consultas`:
     - `id` (`uuid` PK, `ValueGeneratedNever`)
     - `usuario_solicitante_id` (`uuid` NOT NULL)
     - `tipo_referencia` (`varchar(20)` NOT NULL: `POSTULACION` | `BECA`)
     - `referencia_id` (`uuid` NOT NULL)
     - `postulacion_id` (`uuid` NULL)
     - `beca_id` (`uuid` NULL)
     - `programa_id` (`uuid` NOT NULL)
     - `asunto` (`varchar(200)` NOT NULL)
     - `estado` (`varchar(20)` NOT NULL: `ABIERTA` | `RESPONDIDA` | `CERRADA`)
     - `coordinador_asignado_id` (`uuid` NULL)
     - `fecha_ultimo_mensaje` (`timestamptz` NOT NULL)
     - `fecha_creacion` (`timestamptz` NOT NULL)
     - `usuario_creacion_id` (`uuid` NOT NULL)
     - `fecha_ultima_modificacion` (`timestamptz` NOT NULL)
     - `usuario_modificacion_id` (`uuid` NOT NULL)
     - `version` (`integer` NOT NULL, `IsConcurrencyToken()`)
     - Índices:
       - `ix_consultas_usuario_solicitante_fecha` sobre `(usuario_solicitante_id, fecha_ultimo_mensaje)`
       - `ix_consultas_tipo_referencia_referencia` sobre `(tipo_referencia, referencia_id)`
       - `ix_consultas_programa_estado` sobre `(programa_id, estado)`
   - Tabla `plataforma.mensajes_consulta`:
     - `id` (`uuid` PK, `ValueGeneratedNever`)
     - `consulta_id` (`uuid` NOT NULL FK → `plataforma.consultas(id)` `ON DELETE RESTRICT`)
     - `usuario_remitente_id` (`uuid` NOT NULL)
     - `rol_remitente` (`varchar(40)` NOT NULL)
     - `contenido` (`varchar(4000)` NOT NULL — margen superior al límite configurable por defecto de `2000` para permitir parametrización sin migraciones inmediatas)
     - `leido` (`boolean` NOT NULL, default `false`)
     - `fecha_envio` (`timestamptz` NOT NULL)
     - `fecha_lectura` (`timestamptz` NULL)
     - Índice:
       - `ix_mensajes_consulta_consulta_fecha_id` sobre `(consulta_id, fecha_envio, id)`

7. **Identidad JWT extendida en `IUsuarioActual`:**
   - Se agregan propiedades opcionales con valor seguro en `IUsuarioActual` (`IReadOnlyCollection<string> Roles`, `Guid? PostulanteId`) implementadas en `UsuarioActualJwt` (leyendo `roles` y `postulante_id` del `ClaimsPrincipal`) para derivar `RolRemitente` (`BECARIO` / `POSTULANTE`) y propagar `postulanteId` al verificador de titularidad sin romper los handlers existentes.

8. **Restricciones de compilación y analizadores de `MS-PLT` (recordatorio obligatorio para implementación):**
   - `TreatWarningsAsErrors=true`, `AnalysisMode=Recommended`, `EnforceCodeStyleInBuild=true`.
   - Evitar `CA1859` (en métodos privados, retornar tipos concretos como `string[]` o `List<T>` en vez de interfaces si basta).
   - Evitar `IDE1006` (todos los campos privados — incluidos `private static readonly` — deben iniciar con `_`).
   - Evitar `CA1848` y `CA1873` (usar `partial class` con `[LoggerMessage]` sin `.ToString()` en argumentos).
   - Evitar `CA1861` (no pasar arrays literales inline en llamadas repetidas, especialmente en migraciones EF Core y tests; usar campos `private static readonly string[] _...`).
   - Cero uso de `DateTimeOffset.UtcNow`, `DateTime.UtcNow` o `DateTime.Now` en producción y pruebas (inyectar `TimeProvider` y usar `RelojFijo` / `FakeTimeProvider`).
   - Cero setters públicos en entidades de `Domain` y cero colecciones mutables expuestas (`EncapsulamientoTests`).
   - Al agregar `Microsoft.AspNetCore.SignalR.Client` en `Directory.Packages.props` y `Ascenso.Plataforma.IntegrationTests.csproj`, ejecutar `dotnet restore Apps/services/ms-plt/Ascenso.Plataforma.sln --force-evaluate` para regenerar los `packages.lock.json`.
