# Diseño Técnico: Bandeja de Seguimiento, Respuesta en Tiempo Real y Cierre de Consultas (`rf32-2-int1-msplt`)

## Contexto y decisiones arquitectónicas

1. **PBAC oficial y control de alcance (`ValidadorAlcanceEquipoConsultas`):**
   - Se utilizan exclusivamente los permisos atómicos ya registrados en `CatalogoRbacSistema` y `docs/est_ndar_de_permisos_y_realm.md`:
     - `CatalogoRbacSistema.PermisoMensajeriaAtenderPostulaciones` (`"mensajeria:atender_postulaciones"`) → habilita operaciones sobre `TipoReferenciaConsulta.Postulacion`.
     - `CatalogoRbacSistema.PermisoMensajeriaAtenderBecas` (`"mensajeria:atender_becas"`) → habilita operaciones sobre `TipoReferenciaConsulta.Beca`.
   - **Política HTTP de entrada (`PoliticasPermisosPlataforma.AtencionMensajeria`):** exige usuario autenticado con **al menos uno** de los dos permisos anteriores (`TieneAlgunoDePermisos`). Así `MIEMBRO_COMITE`, `AUDITOR_INTERNO`, `AUDITOR_EXTERNO`, `POSTULANTE` y `BECARIO` reciben `403 Forbidden` inmediatamente.
   - **Regla de tipos permitidos y alcance por programa (`ValidadorAlcanceEquipoConsultas`):**
     - `ObtenerTiposPermitidos(IUsuarioActual)`: incluye `Postulacion` si tiene `mensajeria:atender_postulaciones` y `Beca` si tiene `mensajeria:atender_becas`. Si queda vacío → lanza `AccesoConsultaDenegadoException` (`403 ACCESO_CONSULTA_DENEGADO`).
     - `ValidarAccesoConsulta(IUsuarioActual, Consulta)`:
       1. Verifica que `consulta.TipoReferencia` esté dentro de `ObtenerTiposPermitidos(usuario)`. Si no → `403 ACCESO_CONSULTA_DENEGADO`.
       2. Evalúa alcance de programa:
          - Si `usuario.ProgramaIds.Count > 0`: exige `usuario.ProgramaIds.Contains(consulta.ProgramaId)`. Si no → `403 ACCESO_CONSULTA_DENEGADO`.
          - Si `usuario.ProgramaIds.Count == 0`: si el usuario posee el rol `COORDINADOR_PROGRAMA` (y **no** posee `DIRECCION`), no tiene programas asignados → `403 ACCESO_CONSULTA_DENEGADO`. En caso contrario (p. ej. `DIRECCION`, `ADMIN_FINANCIERO` o rol personalizado global sin restricción de programas) tiene acceso global sobre los tipos permitidos.
     - Para `ListarBandejaConsultasEquipo`:
       - Calcula `tiposPermitidos` y `programasRestringidos` (`IReadOnlyCollection<Guid>?`, `null` = alcance global, colección vacía = coordinador sin programas → retorna lista vacía sin consultar BD).
       - Si el query pide un `programaId` específico y existe restricción de programas que **no** lo contiene → lanza `AccesoConsultaDenegadoException` (`403 ACCESO_CONSULTA_DENEGADO`) para no ocultar intentos fuera de alcance.
       - Si el query pide un `tipoReferencia` que el usuario **no** tiene permiso de atender → lanza `AccesoConsultaDenegadoException` (`403 ACCESO_CONSULTA_DENEGADO`).
   - **2FA obligatorio (`RN-PLT-01`):**
     - En `ConsultasEquipoController`: `[TypeFilter(typeof(FiltroSegundoFactorRequerido))]` a nivel de clase (`401 SEGUNDO_FACTOR_REQUERIDO` si `OpcionesSeguridadPlataforma.Validar2Fa == true` y falta `amr`/`acr` de segundo factor).
     - En `ConsultasHub`: cuando un usuario que **no** es `UsuarioSolicitanteId` intenta `UnirseAConsulta`, o invoca `ResponderComoEquipo` / `CerrarConsultaComoEquipo`, el Hub valida 2FA mediante `VerificadorSegundoFactorJwt.TieneSegundoFactorActivo(Context.User)` si `_opcionesSeguridad.Validar2Fa == true` (lanzando `HubException(SegundoFactorRequeridoException.CodigoError)` si falta) y valida PBAC + alcance a través de los handlers de Aplicación.

2. **Extensión del agregado `Consulta` (Dominio):**
   - Constante pública adicional: `public const int LongitudMaximaNotaInternaCierre = 500;`.
   - Propiedades nuevas con `private set`:
     - `public Guid? UsuarioCierreId { get; private set; }`
     - `public DateTimeOffset? FechaCierreUtc { get; private set; }`
     - `public string? NotaInternaCierre { get; private set; }`
   - Actualizar `Consulta.Cerrar(Guid actorId, DateTimeOffset ahoraUtc, string? notaInterna = null)`:
     - Valida `actorId != Guid.Empty` y `ahoraUtc != default` (`MensajeConsultaInvalidoException` `400`).
     - Si `Estado == EstadoConsulta.Cerrada`, lanza `ConsultaCerradaException(Id)` (`409 CONSULTA_CERRADA`).
     - Normaliza `notaInterna`: si `!string.IsNullOrWhiteSpace(notaInterna)`, hace `.Trim()` y valida `<= LongitudMaximaNotaInternaCierre` (`MensajeConsultaInvalidoException` `400`); si viene vacía/espacios, guarda `null`.
     - Guarda `var estadoAnterior = Estado;`, fija `Estado = EstadoConsulta.Cerrada`, `UsuarioCierreId = actorId`, `FechaCierreUtc = ahoraUtc.ToUniversalTime()`, `NotaInternaCierre = notaNormalizada`, llama `ActualizarAuditoria(actorId, ahoraUtc)` (incrementa `Version`), y registra `ConsultaCerradaEvento` (con `ConsultaId`, `UsuarioSolicitanteId`, `UsuarioCierreId`, `TipoReferencia`, `ReferenciaId`, `ProgramaId`, `EstadoAnterior`, `TieneNotaInterna`, `VersionConsulta`, `FechaCierreUtc` — **sin** incluir el texto de la nota interna ni PII en el evento de integración, o opcionalmente solo metadatos seguros; para trazabilidad sin fuga de datos, `TieneNotaInterna` booleano es limpio y seguro).
   - `Consulta.RegistrarRespuestaEquipo(...)` ya existe desde HU 32.1: valida que no esté `Cerrada` (`409 CONSULTA_CERRADA`), valida contenido (`400 MENSAJE_CONSULTA_INVALIDO`), pasa `Estado = EstadoConsulta.Respondida`, asigna `CoordinadorAsignadoId ??= usuarioEquipoId`, agrega `MensajeConsulta` inmutable, actualiza `FechaUltimoMensaje` + `ActualizarAuditoria` (incrementa `Version`) y registra `MensajeConsultaEnviadoEvento`.

3. **Control de concurrencia optimista entre operadores (`C1` / Criterio 4):**
   - Tanto `ResponderConsultaEquipoCommand` (`int? VersionEsperada = null`) como `CerrarConsultaCommand` (`int? VersionEsperada = null`, `string? NotaInterna = null`) validan dentro de la transacción:
     - Primero validan acceso (`ValidadorAlcanceEquipoConsultas.ValidarAccesoConsulta`, prioridad `403` antes de revelar `409`!).
     - Luego, si `command.VersionEsperada.HasValue && consulta.Version != command.VersionEsperada.Value`: lanzan `ExcepcionConflictoConcurrencia($"La consulta '{consulta.Id}' fue modificada por otro operador (versión actual: {consulta.Version}, esperada: {command.VersionEsperada.Value}).")` (`409 CONCURRENCY_CONFLICT`).
     - Además, PostgreSQL mantiene `Version` configurado con `.IsConcurrencyToken()`, por lo que dos transacciones simultáneas con la misma versión reciben `DbUpdateConcurrencyException` traducida por `PlataformaDbContext` a `ExcepcionConflictoConcurrencia` (`409 CONCURRENCY_CONFLICT`).

4. **Tiempo real (SignalR) + presencia de solicitante + notificación offline sin PII:**
   - **Presencia (`IRegistroPresenciaConsultas`):**
     - Actualizar firma: `RegistrarConexion(string connectionId, Guid consultaId, Guid usuarioId, bool esEquipoFundacion)` y agregar `bool HaySolicitanteConectadoEnConsulta(Guid consultaId, Guid usuarioSolicitanteId)`.
     - En `RegistroPresenciaConsultasEnMemoria`: almacenar por consulta `ConcurrentDictionary<string, (Guid UsuarioId, bool EsEquipoFundacion)>` (100% thread-safe).
     - `HayEquipoConectadoEnConsulta(consultaId)` retorna `true` si alguna conexión tiene `EsEquipoFundacion == true`.
     - `HaySolicitanteConectadoEnConsulta(consultaId, usuarioSolicitanteId)` retorna `true` si alguna conexión tiene `UsuarioId == usuarioSolicitanteId`.
   - **Difusión en tiempo real (`INotificadorTiempoRealConsulta`):**
     - Mantener `NotificarMensajeRecibidoAsync(...)` (usado tanto por el solicitante como por el equipo: emite `EstadoConsultaActualizado` si cambió el estado y `MensajeRecibido` a todo el grupo `consulta:{consultaId}`, alcanzando simultáneamente al postulante/becario y a otros operadores conectados!).
     - Agregar `NotificarConsultaCerradaAsync(Guid consultaId, EstadoConsulta estadoAnterior, int versionConsulta, DateTimeOffset fechaCierreUtc, CancellationToken ct = default)` → emite `EstadoConsultaActualizado` (`EstadoAnterior` → `"CERRADA"`) al grupo `consulta:{consultaId}`.
   - **Notificación offline sin PII (Criterio 5):**
     - Nuevo puerto en `Application/Mensajeria/Interfaces/IDespachadorAvisoRespuestaOffline.cs`:
       ```csharp
       public sealed record SolicitudAvisoRespuestaOffline(
           Guid ConsultaId,
           Guid UsuarioSolicitanteId,
           TipoReferenciaConsulta TipoReferencia,
           Guid ReferenciaId,
           string UrlConsulta,
           DateTimeOffset FechaRespuestaUtc);

       public interface IDespachadorAvisoRespuestaOffline
       {
           Task DespacharAsync(SolicitudAvisoRespuestaOffline solicitud, CancellationToken ct = default);
       }
       ```
     - En `ResponderConsultaEquipoCommandHandler`, **post-commit**:
       1. Emite tiempo real por `INotificadorTiempoRealConsulta.NotificarMensajeRecibidoAsync(...)` (tolerante a fallos con `_registradorFallos`).
       2. Evalúa `solicitanteConectado = _registroPresencia.HaySolicitanteConectadoEnConsulta(consulta.Id, consulta.UsuarioSolicitanteId)`.
       3. Publica `MensajeConsultaEnviadoEvento` vía `IPublicadorEventosPlataforma` (tolerante a fallos).
       4. Si `!solicitanteConectado`: compone `urlConsulta = $"{urlBaseFrontend}/consultas/{consulta.Id:D}"` y llama `_despachadorAvisoOffline.DespacharAsync(...)` (tolerante a fallos, **sin** incluir el contenido del mensaje ni datos socioeconómicos).
     - En `Infrastructure/Adapters/Correo/DespachadorAvisoRespuestaOffline.cs`:
       - Asunto fijo sin PII: `"Tienes una nueva respuesta en tu consulta - Plataforma ASCENSO"`.
       - Cuerpo genérico sin PII: indica el tipo de expediente (`postulación` o `beca`), que el equipo de la Fundación respondió la consulta y proporciona el enlace `solicitud.UrlConsulta` para ingresar al portal (nunca incluye montos, ingresos, composición familiar ni el texto del mensaje).
       - Resuelve el destinatario con `IResolvedorDestinatarioCorreo.ResolverPorUsuarioIdAsync(solicitud.UsuarioSolicitanteId, ct)`. Si tiene correo activo, envía mediante `IServicioCorreoElectronico.EnviarAsync(...)`. Si el correo está deshabilitado (`ServicioCorreoSinOperacion`) o el destinatario no tiene correo en `MS-PLT`, registra log con `[LoggerMessage]` sin fallar la respuesta.
       - Si Hangfire está disponible (`IBackgroundJobClient?` inyectado opcionalmente, o ejecución directa desacoplada cuando Hangfire está deshabilitado): encola el trabajo en segundo plano con `IBackgroundJobClient.Enqueue<TrabajoEnviarAvisoRespuestaOffline>(t => t.EjecutarAsync(solicitud, CancellationToken.None))` cuando `IBackgroundJobClient` está registrado, y si no está registrado (Hangfire deshabilitado en pruebas/dev), ejecuta el envío directamente sobre `IResolvedorDestinatarioCorreo` + `IServicioCorreoElectronico` sin bloquear la persistencia ya confirmada.

5. **Enlace directo a entidad asociada (`UrlEntidadAsociada`) y `NombreSolicitante` en la bandeja:**
   - `ConsultaMapeador.ConstruirUrlEntidadAsociada(string urlBaseFrontend, TipoReferenciaConsulta tipoReferencia, Guid referenciaId)`:
     - `Postulacion` → `$"{baseNormalizada}/postulaciones/{referenciaId:D}"`
     - `Beca` → `$"{baseNormalizada}/becas/{referenciaId:D}"`
   - `ConsultaMapeador.ConstruirUrlConsulta(string urlBaseFrontend, Guid consultaId)`:
     - `$"{baseNormalizada}/consultas/{consultaId:D}"`
   - `ConsultaRepository.ObtenerNombresSolicitantesAsync(IReadOnlyCollection<Guid> usuarioIds, CancellationToken ct)`:
     - Consulta en lote `_dbContext.Usuarios.AsNoTracking().Include(u => u.Persona)` filtrando por `KeycloakSubjectId` o `Id` y devuelve `IReadOnlyDictionary<Guid, string>` (`$"{Nombres} {Apellidos}".Trim()`). Si un solicitante no existe en `plataforma.usuarios`, simplemente no aparece en el diccionario y el DTO devuelve `NombreSolicitante = null` (jamás omite la consulta de la bandeja).

6. **Persistencia PostgreSQL (`plataforma.consultas`):**
   - Migración aditiva `AgregarMetadatosCierreConsulta`:
     - `usuario_cierre_id` (`uuid` NULL)
     - `fecha_cierre_utc` (`timestamptz` NULL)
     - `nota_interna_cierre` (`varchar(500)` NULL)
   - Sin cambios en tablas existentes de RF-31 ni en `mensajes_consulta`.

7. **Restricciones de compilación, analizadores y estándar de pruebas (obligatorios):**
   - `TreatWarningsAsErrors=true`, `AnalysisMode=Recommended`, `EnforceCodeStyleInBuild=true`.
   - `IDE1006` (prefijo `_` en campos privados incluyendo `private static readonly`), `CA1848`/`CA1873` (`partial` + `[LoggerMessage]`), `CA1861` (arrays constantes en migraciones y tests), `CA1859`, `IDE0005`, `IDE0161` (file-scoped namespace en migración).
   - Cero `DateTimeOffset.UtcNow`/`DateTime.UtcNow`/`DateTime.Now` (usar `TimeProvider` y `UuidV7.Nuevo(ahoraUtc)`).
   - Pruebas estrictamente alineadas a `docs/est_ndar_de_testing_net_ddd_hexagonal .md`: una regla por prueba, valores literales en aserciones de fechas, pruebas en/antes/pasando el borde exacto (`notaInterna` 500 vs 501, `contenido` 2000 vs 2001), prioridad entre reglas (`403` antes que `409`), sin `Verify` en consultas.
