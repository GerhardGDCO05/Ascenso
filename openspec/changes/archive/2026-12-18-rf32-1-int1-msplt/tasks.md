# Tareas de Implementación: `rf32-1-int1-msplt` (HU 32.1 — Mensajería en Tiempo Real Lado Postulante/Becario)

> **Guía obligatoria para el agente ejecutor:**
> - Ejecutar **Grupo 1 → Grupo 2 → Grupo 3 → Grupo 4** en orden estricto.
> - Respetar las reglas de compilación de `MS-PLT` (`TreatWarningsAsErrors=true`, `AnalysisMode=Recommended`, `EnforceCodeStyleInBuild=true`):
>   - Campos privados (incluso `private static readonly`) con prefijo `_` (`IDE1006`).
>   - Usar `partial class` + `[LoggerMessage]` para logs (`CA1848`, `CA1873`).
>   - Extraer arrays constantes a `private static readonly string[] _...` en migraciones y pruebas (`CA1861`).
>   - Evitar tipos de interfaz en firmas de métodos privados si un tipo concreto sirve (`CA1859`).
>   - **Cero** `DateTimeOffset.UtcNow`, `DateTime.UtcNow` o `DateTime.Now` (usar `TimeProvider` y `RelojFijo`/`FakeTimeProvider`).
>   - **Cero** setters públicos o colecciones mutables expuestas en `Domain/` (`EncapsulamientoTests`).
>   - `Application/` **no** puede referenciar `Microsoft.AspNetCore.*`, `Microsoft.EntityFrameworkCore.*`, `MassTransit` ni `Npgsql` (`DependenciasEntreCapasTests`).
> - Al cerrar cada grupo, ejecutar su compuerta (`format`, `build -c Release --warnaserror`, `test` del grupo + `ArchitectureTests`, `format --verify-no-changes`), marcar `[x]` y avanzar. Si algo falla tras 2 intentos en el mismo grupo, detenerse y reportar el error exacto.

---

## Grupo 1 — Dominio (`Ascenso.Plataforma.Domain` + `Domain.Tests`)

- [x] **1.1** Crear enumeraciones de mensajería en `Apps/services/ms-plt/Ascenso.Plataforma.Domain/Mensajeria/Enums/`:
  - `TipoReferenciaConsulta.cs`: `Postulacion = 1`, `Beca = 2`.
  - `EstadoConsulta.cs`: `Abierta = 1`, `Respondida = 2`, `Cerrada = 3`.
- [x] **1.2** Crear excepciones de dominio (heredando de `DomainException`) en `Apps/services/ms-plt/Ascenso.Plataforma.Domain/Excepciones/`:
  - `ConsultaNoEncontradaException.cs` (`404`, código `"CONSULTA_NO_ENCONTRADA"`).
  - `AccesoConsultaDenegadoException.cs` (`403`, código `"ACCESO_CONSULTA_DENEGADO"`).
  - `ConsultaCerradaException.cs` (`409`, código `"CONSULTA_CERRADA"`).
  - `MensajeConsultaInvalidoException.cs` (`400`, código `"MENSAJE_CONSULTA_INVALIDO"`).
  - `ReferenciaConsultaNoEncontradaException.cs` (`404`, código `"REFERENCIA_CONSULTA_NO_ENCONTRADA"`).
  - `ServicioReferenciasNoDisponibleException.cs` (`503`, código `"SERVICIO_REFERENCIAS_NO_DISPONIBLE"`).
- [x] **1.3** Crear eventos de dominio (implementando `IDomainEvent`) en `Apps/services/ms-plt/Ascenso.Plataforma.Domain/Mensajeria/Eventos/`:
  - `ConsultaCreadaEvento.cs` (`EventoId`, `OcurridoEn`, `ConsultaId`, `UsuarioSolicitanteId`, `TipoReferencia`, `ReferenciaId`, `ProgramaId`, `MensajeInicialId`, `EquipoConectadoEnHilo`, `VersionConsulta`).
  - `MensajeConsultaEnviadoEvento.cs` (`EventoId`, `OcurridoEn`, `ConsultaId`, `MensajeId`, `UsuarioRemitenteId`, `RolRemitente`, `TipoReferencia`, `ReferenciaId`, `ProgramaId`, `EstadoAnterior`, `EstadoActual`, `EquipoConectadoEnHilo`, `VersionConsulta`).
- [x] **1.4** Crear entidad inmutable `MensajeConsulta.cs` en `Apps/services/ms-plt/Ascenso.Plataforma.Domain/Mensajeria/Entidades/`:
  - Propiedades solo con `private set`: `Id` (`Guid`), `ConsultaId` (`Guid`), `UsuarioRemitenteId` (`Guid`), `RolRemitente` (`string`), `Contenido` (`string`), `Leido` (`bool`), `FechaEnvio` (`DateTimeOffset`), `FechaLectura` (`DateTimeOffset?`).
  - Constructor privado sin parámetros para EF Core y fábrica `internal static MensajeConsulta Crear(...)` validando IDs no vacíos, `rolRemitente` no vacío (max 40), `contenido` trimmed no vacío y `<= longitudMaximaMensaje`, `fechaEnvioUtc != default`, `Leido = false`, `FechaLectura = null`.
  - Sin métodos de edición ni borrado.
- [x] **1.5** Crear agregado raíz `Consulta.cs` (heredando de `AggregateRoot`) en `Apps/services/ms-plt/Ascenso.Plataforma.Domain/Mensajeria/Agregados/`:
  - Constantes públicas: `LongitudMaximaAsunto = 200`, `LongitudMaximaMensajePorDefecto = 2000`, `LongitudMaximaRolRemitente = 40`.
  - Propiedades con `private set`: `UsuarioSolicitanteId`, `TipoReferencia`, `ReferenciaId`, `PostulacionId` (`Guid?`), `BecaId` (`Guid?`), `ProgramaId`, `Asunto`, `Estado`, `CoordinadorAsignadoId` (`Guid?`), `FechaUltimoMensaje`, y colección encapsulada `private readonly List<MensajeConsulta> _mensajes = [];` expuesta como `public IReadOnlyCollection<MensajeConsulta> Mensajes => _mensajes.AsReadOnly();`.
  - Fábrica `Consulta.Crear(Guid usuarioSolicitanteId, string rolRemitente, TipoReferenciaConsulta tipoReferencia, Guid referenciaId, Guid programaId, string asunto, string mensajeInicial, int longitudMaximaMensaje, DateTimeOffset ahoraUtc)`:
    - Valida parámetros (`MensajeConsultaInvalidoException` si `asunto` vacío/`>200`, `mensajeInicial` vacío/`>longitudMaximaMensaje`, `tipoReferencia` inválido, IDs vacíos).
    - Asigna `Id = Guid.CreateVersion7()`, `PostulacionId = tipoReferencia == Postulacion ? referenciaId : null`, `BecaId = tipoReferencia == Beca ? referenciaId : null`, `Estado = EstadoConsulta.Abierta`, crea el `MensajeConsulta` inicial, fija `FechaUltimoMensaje = mensajeInicial.FechaEnvio` y registra `ConsultaCreadaEvento`.
  - Método `ValidarTitularidad(Guid usuarioId)` → lanza `AccesoConsultaDenegadoException` si `usuarioId == Guid.Empty || usuarioId != UsuarioSolicitanteId`.
  - Método `AgregarMensajeSolicitante(Guid usuarioSolicitanteId, string rolRemitente, string contenido, int longitudMaximaMensaje, DateTimeOffset ahoraUtc)` → valida titularidad (`403`), rechaza si `Estado == Cerrada` (`ConsultaCerradaException` `409`), valida contenido (`400`), transiciona `Respondida → Abierta`, agrega `MensajeConsulta`, actualiza `FechaUltimoMensaje`, llama `ActualizarAuditoria(...)` (incrementa `Version`), registra `MensajeConsultaEnviadoEvento` y retorna el `MensajeConsulta` creado.
  - Método de dominio `RegistrarRespuestaEquipo(Guid usuarioEquipoId, string rolEquipo, string contenido, int longitudMaximaMensaje, DateTimeOffset ahoraUtc)` (para preparar HU 32.2 y probar deterministamente el paso `Abierta → Respondida → Abierta` en tests; rechaza si `Cerrada`, cambia `Estado = Respondida`, agrega mensaje y actualiza auditoría) y `Cerrar(Guid actorId, DateTimeOffset ahoraUtc)` (pasa a `Cerrada`, usado para pruebas de bloqueo en estado `Cerrada`).
- [x] **1.6** Crear puertos de dominio en `Apps/services/ms-plt/Ascenso.Plataforma.Domain/Interfaces/`:
  - `IConsultaRepository.cs`: `ObtenerPorIdAsync(Guid id, CancellationToken ct)`, `ObtenerPorIdConMensajesAsync(Guid id, int limiteMensajes, CancellationToken ct)`, `ListarPorSolicitanteAsync(Guid usuarioSolicitanteId, EstadoConsulta? estado, TipoReferenciaConsulta? tipoReferencia, int pagina, int tamanoPagina, CancellationToken ct)`, `ObtenerMensajesSincronizacionAsync(Guid consultaId, DateTimeOffset? despuesDeFechaUtc, Guid? despuesDeMensajeId, int limite, CancellationToken ct)`, `ExisteMensajeEnConsultaAsync(Guid consultaId, Guid mensajeId, CancellationToken ct)`, `AgregarAsync(Consulta consulta, CancellationToken ct)`, `AgregarMensajeAsync(MensajeConsulta mensaje, CancellationToken ct)`.
  - `IVerificadorTitularidadReferenciaClient.cs`: `ResultadoVerificacionTitularidad(bool Existe, bool EsTitular, Guid ProgramaId)` + `VerificarTitularidadAsync(TipoReferenciaConsulta tipoReferencia, Guid referenciaId, Guid usuarioId, Guid? postulanteId, CancellationToken ct)`.
  - Extender `IPublicadorEventosPlataforma.cs` con `PublicarConsultaCreadaAsync(ConsultaCreadaEvento evento, CancellationToken ct = default)` y `PublicarMensajeConsultaEnviadoAsync(MensajeConsultaEnviadoEvento evento, CancellationToken ct = default)`.
- [x] **1.7** Crear pruebas unitarias de dominio en `Apps/services/ms-plt/tests/Ascenso.Plataforma.Domain.Tests/Mensajeria/ConsultaDominioTests.cs`:
  - Creación válida para `POSTULACION` (`PostulacionId == ReferenciaId`, `BecaId == null`) y `BECA` (`BecaId == ReferenciaId`, `PostulacionId == null`), estado inicial `ABIERTA`, `Version == 1`, `ConsultaCreadaEvento` registrado.
  - Rechazo por asunto vacío/>200, mensaje vacío/espacios/>límite parametrizado, IDs vacíos (`400 MENSAJE_CONSULTA_INVALIDO`).
  - Validación de titularidad (`403 ACCESO_CONSULTA_DENEGADO` para otro usuario).
  - Envío en `ABIERTA` mantiene `ABIERTA`, incrementa `Version`, actualiza `FechaUltimoMensaje`, registra `MensajeConsultaEnviadoEvento`.
  - Envío en `RESPONDIDA` transiciona automáticamente a `ABIERTA` y registra `EstadoAnterior = Respondida`, `EstadoActual = Abierta`.
  - Envío en `CERRADA` lanza `ConsultaCerradaException` (`409 CONSULTA_CERRADA`) sin agregar mensaje ni emitir evento.
- [x] **1.8** Compuerta Grupo 1:
  - `dotnet format Apps/services/ms-plt/Ascenso.Plataforma.sln --no-restore`
  - `dotnet build Apps/services/ms-plt/Ascenso.Plataforma.sln -c Release --warnaserror --no-restore`
  - `dotnet test Apps/services/ms-plt/tests/Ascenso.Plataforma.Domain.Tests/Ascenso.Plataforma.Domain.Tests.csproj -c Release --no-build`
  - `dotnet test Apps/services/ms-plt/tests/Ascenso.Plataforma.ArchitectureTests/Ascenso.Plataforma.ArchitectureTests.csproj -c Release --no-build`
  - `dotnet format Apps/services/ms-plt/Ascenso.Plataforma.sln --verify-no-changes --no-restore --verbosity minimal`

---

## Grupo 2 — Aplicación (`Ascenso.Plataforma.Application` + `Application.Tests`)

- [x] **2.1** Extender `Apps/services/ms-plt/Ascenso.Plataforma.Application/Interfaces/IUsuarioActual.cs` agregando:
  - `IReadOnlyCollection<string> Roles { get; }`
  - `Guid? PostulanteId { get; }`
  - Actualizar temporalmente `UsuarioActualJwt.cs` (o hacerlo aquí mismo) y los fakes/mocks existentes en `Application.Tests` si implementan `IUsuarioActual` directamente para mantener compilación limpia.
- [x] **2.2** Crear opciones, interfaces y DTOs de mensajería en `Apps/services/ms-plt/Ascenso.Plataforma.Application/Mensajeria/`:
  - `Opciones/OpcionesMensajeriaConsultas.cs`: `LongitudMaximaMensaje` (default `2000`, validado `>= 100 && <= 4000`), `LimiteMensajesPorDefecto` (default `100`), `LimiteMaximoMensajes` (default `200`), con método `Leer(IConfiguration)` si aplica o constructor/binding limpio (recordar que `Application` no tiene que depender de `Microsoft.Extensions.Configuration` si no está referenciado; verificar `.csproj` y usar POCO con defaults).
  - `Interfaces/INotificadorTiempoRealConsulta.cs`: `NotificarMensajeRecibidoAsync(Guid consultaId, MensajeConsultaDto mensaje, EstadoConsulta estadoAnterior, EstadoConsulta estadoActual, int versionConsulta, DateTimeOffset fechaActualizacionUtc, CancellationToken ct = default)`.
  - `Interfaces/IRegistroPresenciaConsultas.cs`: `RegistrarConexion(string connectionId, Guid consultaId, bool esEquipoFundacion)`, `DesregistrarConexionDeConsulta(string connectionId, Guid consultaId)`, `DesregistrarConexion(string connectionId)`, `HayEquipoConectadoEnConsulta(Guid consultaId)`.
  - `DTOs/ConsultaDtos.cs`: `MensajeConsultaDto`, `ConsultaResumenDto`, `ConsultaDetalleDto`, `EstadoConsultaActualizadoDto`, `ResultadoSincronizacionMensajesDto`.
- [x] **2.3** Crear payloads de integración sin PII socioeconómica en `Apps/services/ms-plt/Ascenso.Plataforma.Application/IntegracionEventos/MensajeriaConsultaEventosPayloads.cs`:
  - `ConsultaCreadaPayload` + `CrearSobreIntegracion(ConsultaCreadaEvento)` (`EventoIntegracion<ConsultaCreadaPayload>`, `Producer = "ms-plt"`).
  - `MensajeConsultaEnviadoPayload` + `CrearSobreIntegracion(MensajeConsultaEnviadoEvento)` (`EventoIntegracion<MensajeConsultaEnviadoPayload>`, `Producer = "ms-plt"`, incluye `EstadoAnterior`, `EstadoActual`, `EquipoConectadoEnHilo`, sin contenido PII ni datos socioeconómicos).
- [x] **2.4** Implementar comando `CrearConsulta` en `Apps/services/ms-plt/Ascenso.Plataforma.Application/Mensajeria/Comandos/CrearConsulta/`:
  - `CrearConsultaCommand.cs` (`string TipoReferencia`, `Guid ReferenciaId`, `Guid ProgramaId`, `string Asunto`, `string MensajeInicial`).
  - `CrearConsultaCommandValidator.cs` (valida `TipoReferencia` en `POSTULACION`/`BECA`, `ReferenciaId != Empty`, `ProgramaId != Empty`, `Asunto` 1..200, `MensajeInicial` 1..`OpcionesMensajeriaConsultas.LongitudMaximaMensaje`, usando código de error `MENSAJE_CONSULTA_INVALIDO` para mensaje inválido).
  - `CrearConsultaCommandHandler.cs`: valida autenticación (`NoAutenticadoException`), valida comando, invoca `IVerificadorTitularidadReferenciaClient.VerificarTitularidadAsync(...)` (`404` si `!Existe`, `403` si `!EsTitular`), resuelve `programaIdEfectivo` y `rolRemitente` (`BECARIO` si tiene rol `BECARIO` o `TipoReferencia == Beca`, si no `POSTULANTE`), persiste en `_unitOfWork.EjecutarEnTransaccionAsync(...)`, y **post-commit** publica `ConsultaCreadaEvento` capturando errores de publicación con `[LoggerMessage]` para no bloquear ni fallar la creación ya persistida.
- [x] **2.5** Implementar comando `EnviarMensajeConsulta` en `Apps/services/ms-plt/Ascenso.Plataforma.Application/Mensajeria/Comandos/EnviarMensajeConsulta/`:
  - `EnviarMensajeConsultaCommand.cs` (`Guid ConsultaId`, `string Contenido`).
  - `EnviarMensajeConsultaCommandValidator.cs` (valida `ConsultaId != Empty`, `Contenido` no vacío y `<= LongitudMaximaMensaje` con código `MENSAJE_CONSULTA_INVALIDO`).
  - `EnviarMensajeConsultaCommandHandler.cs`: valida autenticación, ejecuta dentro de `_unitOfWork.EjecutarEnTransaccionAsync(...)`: obtiene `Consulta` (`404 CONSULTA_NO_ENCONTRADA`), guarda `estadoAnterior`, invoca `consulta.AgregarMensajeSolicitante(...)`, llama `_consultaRepository.AgregarMensajeAsync(mensaje, ct)` y `_unitOfWork.GuardarCambiosAsync(ct)`. **Post-commit:** primero emite tiempo real vía `INotificadorTiempoRealConsulta.NotificarMensajeRecibidoAsync(...)` y luego publica `MensajeConsultaEnviadoEvento` (con `equipoConectadoEnHilo = _registroPresencia.HayEquipoConectadoEnConsulta(consulta.Id)`) en modo tolerante a fallos con `[LoggerMessage]`.
- [x] **2.6** Implementar consultas CQRS-Lite en `Apps/services/ms-plt/Ascenso.Plataforma.Application/Mensajeria/Consultas/`:
  - `ListarMisConsultas/` (`ListarMisConsultasQuery`, `ListarMisConsultasQueryValidator`, `ListarMisConsultasQueryHandler`) → retorna `ListaPaginadaDto<ConsultaResumenDto>` solo del titular.
  - `ObtenerConsulta/` (`ObtenerConsultaQuery`, `ObtenerConsultaQueryHandler`) → carga `Consulta` con mensajes, valida titularidad (`403`), retorna `ConsultaDetalleDto`.
  - `SincronizarMensajesConsulta/` (`SincronizarMensajesConsultaQuery`, `SincronizarMensajesConsultaQueryValidator`, `SincronizarMensajesConsultaQueryHandler`) → carga `Consulta`, valida titularidad (`403`), si viene `DespuesDeMensajeId` verifica que exista en la consulta (`404 CONSULTA_NO_ENCONTRADA` o `MENSAJE_CONSULTA_NO_ENCONTRADO` — usar `MensajeConsultaInvalidoException` o `ConsultaNoEncontradaException`; especificar claramente: si `DespuesDeMensajeId` no pertenece a esa consulta, lanzar `ConsultaNoEncontradaException("El mensaje de referencia no existe en la consulta indicada.")`), consulta `ObtenerMensajesSincronizacionAsync(...)` y retorna `ResultadoSincronizacionMensajesDto` ordenado por `FechaEnvio ASC, Id ASC`.
- [x] **2.7** Registrar `OpcionesMensajeriaConsultas` y los 5 handlers en `Apps/services/ms-plt/Ascenso.Plataforma.Application/DependencyInjection.cs` (`TryAddSingleton(new OpcionesMensajeriaConsultas())` + 5 `AddScoped<...Handler>()`).
- [x] **2.8** Crear pruebas unitarias de aplicación en `Apps/services/ms-plt/tests/Ascenso.Plataforma.Application.Tests/Mensajeria/MensajeriaConsultasApplicationTests.cs` (usando fakes/stubs/spies + `RelojFijo`):
  - `CrearConsulta`: éxito para `POSTULACION` y `BECA`, rechazo `403` si verificador indica `!EsTitular`, `404` si `!Existe`, propagación `503`, `400` si mensaje vacío o excede límite, tolerancia a fallo del publicador post-commit.
  - `EnviarMensajeConsulta`: verifica orden estricto (persistencia en `IUnitOfWork` ocurre **antes** de `INotificadorTiempoRealConsulta`), transición `RESPONDIDA → ABIERTA`, rechazo `409 CONSULTA_CERRADA` sin emitir tiempo real ni evento, rechazo `403` a terceros sin persistir ni emitir, rechazo `400` por contenido vacío/>límite, reporte de `EquipoConectadoEnHilo = false` cuando no hay equipo conectado, tolerancia a fallo de bus/tiempo real post-commit.
  - `ListarMisConsultas`, `ObtenerConsulta` (incluyendo `403` y `404`) y `SincronizarMensajesConsulta` (con `despuesDeMensajeId` y `despuesDeFechaUtc`).
- [x] **2.9** Compuerta Grupo 2:
  - `dotnet format Apps/services/ms-plt/Ascenso.Plataforma.sln --no-restore`
  - `dotnet build Apps/services/ms-plt/Ascenso.Plataforma.sln -c Release --warnaserror --no-restore`
  - `dotnet test Apps/services/ms-plt/tests/Ascenso.Plataforma.Application.Tests/Ascenso.Plataforma.Application.Tests.csproj -c Release --no-build`
  - `dotnet test Apps/services/ms-plt/tests/Ascenso.Plataforma.ArchitectureTests/Ascenso.Plataforma.ArchitectureTests.csproj -c Release --no-build`
  - `dotnet format Apps/services/ms-plt/Ascenso.Plataforma.sln --verify-no-changes --no-restore --verbosity minimal`

---

## Grupo 3 — Infraestructura (`Ascenso.Plataforma.Infrastructure` + `IntegrationTests` de BD/HTTP/Bus)

- [x] **3.1** Crear configuraciones EF Core en `Apps/services/ms-plt/Ascenso.Plataforma.Infrastructure/Persistence/Configuraciones/`:
  - `ConsultaConfiguracion.cs`: tabla `consultas` en esquema `plataforma`, mapeo de enums a `VARCHAR` en MAYÚSCULAS (`POSTULACION`/`BECA`, `ABIERTA`/`RESPONDIDA`/`CERRADA`), `Version` como `IsConcurrencyToken()`, navegación `Mensajes` con `UsePropertyAccessMode(PropertyAccessMode.Field)` y `DeleteBehavior.Restrict`, e índices `ix_consultas_usuario_solicitante_fecha`, `ix_consultas_tipo_referencia_referencia`, `ix_consultas_programa_estado`.
  - `MensajeConsultaConfiguracion.cs`: tabla `mensajes_consulta` en esquema `plataforma`, `Id` `ValueGeneratedNever()`, `Contenido` `HasMaxLength(4000)`, índice `ix_mensajes_consulta_consulta_fecha_id` sobre `(consulta_id, fecha_envio, id)`.
- [x] **3.2** Agregar `DbSet<Consulta> Consultas` y `DbSet<MensajeConsulta> MensajesConsulta` en `Apps/services/ms-plt/Ascenso.Plataforma.Infrastructure/Persistence/PlataformaDbContext.cs`.
- [x] **3.3** Generar migración EF Core en PostgreSQL:
  - Ejecutar `dotnet ef migrations add AgregarMensajeriaConsultas --project Apps/services/ms-plt/Ascenso.Plataforma.Infrastructure/Ascenso.Plataforma.Infrastructure.csproj --startup-project Apps/services/ms-plt/Ascenso.Plataforma.Api/Ascenso.Plataforma.Api.csproj --output-dir Persistence/Migrations`
  - Revisar la migración generada y extraer cualquier array literal (`new[] { ... }`) a `private static readonly string[] _...` para cumplir `CA1861` con `--warnaserror`.
- [x] **3.4** Implementar `Apps/services/ms-plt/Ascenso.Plataforma.Infrastructure/Persistence/Repositorios/ConsultaRepository.cs`:
  - `ListarPorSolicitanteAsync` usando `AsNoTracking()`, filtros opcionales y orden `OrderByDescending(c => c.FechaUltimoMensaje).ThenByDescending(c => c.Id)`.
  - `ObtenerPorIdConMensajesAsync` cargando `Mensajes` ordenados por `FechaEnvio ASC, Id ASC`.
  - `ObtenerMensajesSincronizacionAsync` con `AsNoTracking()` y filtro exacto por `(FechaEnvio, Id)` cuando se indica `despuesDeMensajeId` o por `FechaEnvio > despuesDeFechaUtc`, ordenando siempre `OrderBy(m => m.FechaEnvio).ThenBy(m => m.Id).Take(limite)`.
  - `AgregarMensajeAsync(MensajeConsulta mensaje, CancellationToken ct)` usando `_dbContext.MensajesConsulta.AddAsync(mensaje, ct)`.
- [x] **3.5** Implementar adaptadores HTTP y SinOperacion para titularidad en `Apps/services/ms-plt/Ascenso.Plataforma.Infrastructure/Adapters/Referencias/`:
  - `OpcionesReferenciasExternas.cs` (lee `ServiciosExternos:Postulaciones` y `ServiciosExternos:Becas`: `Habilitado`, `UrlBase`, `TimeoutSegundos = 3`).
  - `VerificadorTitularidadReferenciaHttpClient.cs` (usa `IHttpClientFactory` con clientes nombrados `"ReferenciasPostulaciones"` y `"ReferenciasBecas"`; si el tipo correspondiente tiene `Habilitado == false`, retorna `ResultadoVerificacionTitularidad(true, true, Guid.Empty)`; si está `Habilitado == true`, llama `GET internal/v1/postulaciones/{id}/titularidad` o `GET internal/v1/becas/{id}/titularidad` con `?usuarioId=...[&postulanteId=...]`, traduce `200`, `403`, `404`, y falla cerrado con `ServicioReferenciasNoDisponibleException` ante `5xx`/timeout/error de red/JSON inválido).
  - `VerificadorTitularidadReferenciaSinOperacion.cs`.
- [x] **3.6** Extender `PublicadorEventosPlataformaMassTransit.cs` y `PublicadorEventosPlataformaSinOperacion.cs` con `PublicarConsultaCreadaAsync` y `PublicarMensajeConsultaEnviadoAsync` (usando `[LoggerMessage]` en `PublicadorEventosPlataformaMassTransit`).
- [x] **3.7** Registrar `IConsultaRepository`, `IVerificadorTitularidadReferenciaClient`, `OpcionesReferenciasExternas` y `OpcionesMensajeriaConsultas` (leyendo `MensajeriaConsultas:LongitudMaximaMensaje` de `IConfiguration`) en `Apps/services/ms-plt/Ascenso.Plataforma.Infrastructure/DependencyInjection.cs`.
- [x] **3.8** Crear pruebas de integración de infraestructura en `Apps/services/ms-plt/tests/Ascenso.Plataforma.IntegrationTests/`:
  - `Persistencia/MensajeriaConsultasPostgreSqlTests.cs` (PostgreSQL 17 real vía `PostgreSqlFixture`): persistencia de `Consulta` + `MensajeConsulta`, concurrencia optimista (`409 CONCURRENCY_CONFLICT`), `AgregarMensajeAsync` + transición `RESPONDIDA → ABIERTA`, listado paginado filtrado y sincronización incremental cronológica (`despuesDeMensajeId` y `despuesDeFechaUtc`).
  - `Adapters/VerificadorTitularidadReferenciaHttpClientTests.cs` (`WireMock.Net`): casos `200` titular, `200` no titular (`esTitular=false`), `403`, `404`, `500` → `503` fail-closed, timeout → `503`, para `POSTULACION` y `BECA`.
  - Extender `Mensajeria/PublicadorEventosPlataformaMassTransitTests.cs` (`MassTransit.Testing`): publicación real de `EventoIntegracion<ConsultaCreadaPayload>` y `EventoIntegracion<MensajeConsultaEnviadoPayload>` sin PII.
- [x] **3.9** Compuerta Grupo 3:
  - `dotnet format Apps/services/ms-plt/Ascenso.Plataforma.sln --no-restore`
  - `dotnet build Apps/services/ms-plt/Ascenso.Plataforma.sln -c Release --warnaserror --no-restore`
  - `dotnet test Apps/services/ms-plt/tests/Ascenso.Plataforma.IntegrationTests/Ascenso.Plataforma.IntegrationTests.csproj -c Release --no-build --filter "FullyQualifiedName~MensajeriaConsultasPostgreSqlTests|FullyQualifiedName~VerificadorTitularidadReferenciaHttpClientTests|FullyQualifiedName~PublicadorEventosPlataformaMassTransitTests"`
  - `dotnet test Apps/services/ms-plt/tests/Ascenso.Plataforma.ArchitectureTests/Ascenso.Plataforma.ArchitectureTests.csproj -c Release --no-build`
  - `dotnet format Apps/services/ms-plt/Ascenso.Plataforma.sln --verify-no-changes --no-restore --verbosity minimal`

---

## Grupo 4 — API REST + SignalR + Auditoría de Fábricas + CI (`Ascenso.Plataforma.Api` + `IntegrationTests`)

- [x] **4.1** Actualizar `Apps/services/ms-plt/Ascenso.Plataforma.Api/Seguridad/UsuarioActualJwt.cs` para implementar `Roles` (leyendo claim `"roles"`) y `PostulanteId` (leyendo claim `"postulante_id"` como `Guid?`).
- [x] **4.2** Implementar componentes SignalR en `Apps/services/ms-plt/Ascenso.Plataforma.Api/Hubs/`:
  - `RegistroPresenciaConsultasEnMemoria.cs` (thread-safe con `ConcurrentDictionary`, implementa `IRegistroPresenciaConsultas`).
  - `ConsultasHub.cs` (`[Authorize]`, ruta `/hubs/consultas`):
    - Constante `NombreGrupo(Guid consultaId) => $"consulta:{consultaId:D}"`.
    - `UnirseAConsulta(Guid consultaId)`: valida existencia y titularidad (usando `ObtenerConsultaQueryHandler`), lanza `HubException(ex.Codigo)` ante `DomainException`, agrega al grupo y registra presencia.
    - `SalirDeConsulta(Guid consultaId)`: remueve del grupo y limpia presencia.
    - `EnviarMensaje(Guid consultaId, string contenido)`: delega en `EnviarMensajeConsultaCommandHandler`, traduce `DomainException` / `ValidationException` a `HubException(codigo)`.
    - `OnDisconnectedAsync(Exception?)`: limpia `Context.ConnectionId` en `IRegistroPresenciaConsultas`.
  - `NotificadorTiempoRealConsultasSignalR.cs` (implementa `INotificadorTiempoRealConsulta` con `IHubContext<ConsultasHub>`): emite `"MensajeRecibido"` y, cuando `estadoAnterior != estadoActual`, emite `"EstadoConsultaActualizado"` al grupo `ConsultasHub.NombreGrupo(consultaId)`.
- [x] **4.3** Crear controlador REST `Apps/services/ms-plt/Ascenso.Plataforma.Api/Controllers/v1/ConsultasController.cs` (`[ApiController]`, `[Authorize]`, `[Route("api/v1/consultas")]`, sin `FiltroSegundoFactorRequerido`):
  - `POST /api/v1/consultas` → `201 Created` (`CreatedAtAction(nameof(ObtenerPorId), ...)`), documentando `201`, `400`, `401`, `403`, `404`, `503`.
  - `GET /api/v1/consultas/mias` (`pagina`, `tamanoPagina`, `estado?`, `tipoReferencia?`) → `200 OK`, documentando `200`, `400`, `401`.
  - `GET /api/v1/consultas/{consultaId:guid}` → `200 OK`, documentando `200`, `401`, `403`, `404`.
  - `GET /api/v1/consultas/{consultaId:guid}/mensajes` (`despuesDeFechaUtc?`, `despuesDeMensajeId?`, `limite?`) → `200 OK`, documentando `200`, `400`, `401`, `403`, `404`.
  - `POST /api/v1/consultas/{consultaId:guid}/mensajes` → `201 Created`, documentando `201`, `400`, `401`, `403`, `404`, `409`.
- [x] **4.4** Actualizar `Program.cs` y `appsettings.json` en `Ascenso.Plataforma.Api`:
  - Agregar `builder.Services.AddSignalR();`, `builder.Services.AddSingleton<IRegistroPresenciaConsultas, RegistroPresenciaConsultasEnMemoria>();`, `builder.Services.AddScoped<INotificadorTiempoRealConsulta, NotificadorTiempoRealConsultasSignalR>();`.
  - En `AddJwtBearer`, configurar `options.Events = new JwtBearerEvents { OnMessageReceived = ... }` para aceptar `?access_token=` únicamente cuando la ruta comience por `/hubs/consultas`.
  - En `AddCors("Frontend")`, agregar `.AllowCredentials()` solo cuando `allowedOrigins.Length > 0`.
  - Mapear `app.MapHub<ConsultasHub>("/hubs/consultas");`.
  - Agregar en `appsettings.json` las secciones `ServiciosExternos:Postulaciones`, `ServiciosExternos:Becas` (`Habilitado: false`, `TimeoutSegundos: 3`) y `MensajeriaConsultas:LongitudMaximaMensaje: 2000`.
- [x] **4.5** Agregar paquete `Microsoft.AspNetCore.SignalR.Client` versión `10.0.15` en `Apps/services/ms-plt/Directory.Packages.props` y referenciarlo únicamente en `Apps/services/ms-plt/tests/Ascenso.Plataforma.IntegrationTests/Ascenso.Plataforma.IntegrationTests.csproj`; ejecutar `dotnet restore Apps/services/ms-plt/Ascenso.Plataforma.sln --force-evaluate` para actualizar `packages.lock.json`.
- [x] **4.6** Auditar **todas** las fábricas de pruebas en `Apps/services/ms-plt/tests/Ascenso.Plataforma.IntegrationTests/` (`PlataformaWebApplicationFactory.cs`, `SwaggerApiTests.cs`, `RolesControllerTests.cs`, `UsuariosInternosControllerTests.cs`, `ComunicacionComiteControllerTests.cs`, `SeguridadPlataformaTests.cs`, `EnsambladoApiTests.cs`):
  - Registrar en `PlataformaWebApplicationFactory.RegistrarDoblesInfraestructuraPorDefecto` los dobles de `IConsultaRepository` e `IVerificadorTitularidadReferenciaClient` (configurado por defecto para retornar `ResultadoVerificacionTitularidad(true, true, Guid.Empty)`).
- [x] **4.7** Crear pruebas de integración HTTP + SignalR real en `Apps/services/ms-plt/tests/Ascenso.Plataforma.IntegrationTests/Controllers/ConsultasControllerYHubTests.cs` (contra PostgreSQL 17 real):
  - `POST /api/v1/consultas` crea consulta en `ABIERTA` (`201`) para `POSTULACION` y `BECA`, rechaza `401` anónimo, `403` si verificador niega titularidad, `400` por asunto/mensaje vacío o `>2000` caracteres.
  - `GET /api/v1/consultas/mias`, `GET /api/v1/consultas/{id}` y `POST /api/v1/consultas/{id}/mensajes`: valida `403` para otro postulante, transición `RESPONDIDA → ABIERTA`, bloqueo `409 CONSULTA_CERRADA`.
  - **SignalR real (`HubConnectionBuilder` + `fabrica.Server.CreateHandler()` + `HttpTransportType.LongPolling`):**
    - Titular se conecta a `/hubs/consultas`, invoca `UnirseAConsulta(id)` y recibe en tiempo real `"MensajeRecibido"` al enviar un mensaje por REST y por Hub (y `"EstadoConsultaActualizado"` al pasar de `RESPONDIDA → ABIERTA`).
    - Otro usuario recibe `HubException` con `ACCESO_CONSULTA_DENEGADO` al intentar `UnirseAConsulta` o `EnviarMensaje`.
    - Flujo de desconexión y reconexión: el cliente desconecta el Hub, se persisten 2 mensajes adicionales en BD, el cliente llama `GET /api/v1/consultas/{id}/mensajes?despuesDeMensajeId=...` y recupera exactamente los 2 mensajes faltantes en orden cronológico sin pérdida ni duplicados.
- [x] **4.8** Verificación final obligatoria (5 pasos exactos de `.github/workflows/ci-cd.yml` + OpenSpec):
  - `dotnet restore Apps/services/ms-plt/Ascenso.Plataforma.sln --locked-mode`
  - `dotnet build Apps/services/ms-plt/Ascenso.Plataforma.sln --no-restore --configuration Release --warnaserror`
  - `dotnet format Apps/services/ms-plt/Ascenso.Plataforma.sln --verify-no-changes --no-restore --verbosity minimal`
  - `dotnet test Apps/services/ms-plt/Ascenso.Plataforma.sln --no-build --no-restore --configuration Release --filter "FullyQualifiedName!~IntegrationTests"`
  - `dotnet test Apps/services/ms-plt/tests/Ascenso.Plataforma.IntegrationTests/Ascenso.Plataforma.IntegrationTests.csproj --no-build --no-restore --configuration Release`
  - `git diff --check` y `openspec validate rf32-1-int1-msplt --strict`

---

## Correcciones de Auditoría

- [x] **A.1** Determinismo UUIDv7: reemplazar `Guid.CreateVersion7()` por `UuidV7.Nuevo(ahoraUtc)` en `Consulta.cs` y `MensajeConsulta.cs` para alinear el timestamp interno del UUIDv7 con `TimeProvider`.
- [x] **A.2** Coherencia de `RolRemitente`: centralizar `ConsultaMapeador.ResolverRolSolicitante(TipoReferenciaConsulta)` en `CrearConsultaCommandHandler` y `EnviarMensajeConsultaCommandHandler` para etiquetar siempre `POSTULANTE` en consultas de `POSTULACION` y `BECARIO` en consultas de `BECA` (evitando ambigüedad cuando un usuario posee ambos roles).
- [x] **A.3** Blindaje fail-closed en `VerificadorTitularidadReferenciaHttpClient`: capturar también `NotSupportedException` (p. ej. `200 OK` con `Content-Type: text/plain`) y traducirlo a `503 SERVICIO_REFERENCIAS_NO_DISPONIBLE`, con prueba WireMock dedicada.
- [x] **A.4** Cobertura de `ConsultasHub` en `ConsultasControllerYHubTests`: agregar prueba de conexión anónima (`401`), envío directo por Hub (`EnviarMensaje` persistiendo y difundiendo `MensajeRecibido`), rechazo de mensaje vacío (`MENSAJE_CONSULTA_INVALIDO`) y rechazo en consulta cerrada (`CONSULTA_CERRADA`).
- [x] **A.5** Sincronización PostgreSQL con empate de timestamp: agregar prueba en `MensajeriaConsultasPostgreSqlTests` verificando el desempate `(FechaEnvio, Id)` sin omitir ni duplicar mensajes.
- [x] **A.6** Alineación al estándar de pruebas (`docs/est_ndar_de_testing_net_ddd_hexagonal .md`): separar reglas compuestas en pruebas individuales, usar valores literales fijos en aserciones de fechas, probar valores límite exactos (`asunto=200`, `mensaje=2000`, `limite=1/200/0/201`), prioridad de titularidad (`403`) sobre `CERRADA` (`409`), tolerancia a fallo de SignalR, `403`/`404` de `SincronizarMensajesConsulta` y coherencia de `RolRemitente` con usuario multi-rol.
