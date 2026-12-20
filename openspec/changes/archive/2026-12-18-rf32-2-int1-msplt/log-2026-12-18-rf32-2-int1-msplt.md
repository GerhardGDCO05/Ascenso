# Bitácora de Cambio: `rf32-2-int1-msplt` (2026-12-18)

## Resumen
- **Historia de Usuario:** HU 32.2 — Bandeja de Seguimiento, Respuesta en Tiempo Real y Cierre de Consultas (Lado Fundación) (`RF-32`).
- **Microservicio:** `MS-PLT` (`Apps/services/ms-plt/`, esquema PostgreSQL `plataforma`).
- **Rama:** `feature/hu-32-2-ms-plt-bandeja-equipo-consultas` (creada desde `origin/develop` `a5bca0f`).
- **Estado:** Implementado, auditado (anti-alucinaciones + estándar de pruebas) y verificado en `Release`. Cierra completamente `RF-32` junto a `rf32-1-int1-msplt`.

## Implementación realizada
1. **Dominio (`Ascenso.Plataforma.Domain/Mensajeria/`):**
   - Extensión de `Consulta` con metadatos inmutables de cierre (`UsuarioCierreId`, `FechaCierreUtc`, `NotaInternaCierre`, máx. 500 caracteres) y método `Cerrar(actorId, ahoraUtc, notaInterna)`.
   - Nuevo evento de dominio `ConsultaCerradaEvento` sin texto de nota interna ni PII; extensión de `IConsultaRepository` (`ListarBandejaEquipoAsync`, `ObtenerNombresSolicitantesAsync`) e `IPublicadorEventosPlataforma` (`PublicarConsultaCerradaAsync`).
2. **Aplicación (`Ascenso.Plataforma.Application/Mensajeria/`):**
   - Extensión de `IUsuarioActual` con `Permisos` y `ProgramaIds` (y adaptador `UsuarioActualJwt`).
   - Servicio `ValidadorAlcanceEquipoConsultas` aplicando estrictamente PBAC oficial (`mensajeria:atender_postulaciones` para `POSTULACION`, `mensajeria:atender_becas` para `BECA`, rechazo `403` para `MIEMBRO_COMITE` y roles sin permiso) y alcance por `programa_ids`.
   - Casos de uso CQRS-Lite: `ListarBandejaConsultasEquipo`, `ObtenerConsultaEquipo`, `ResponderConsultaEquipo` (con `VersionEsperada` opcional → `409 CONCURRENCY_CONFLICT`, broadcast SignalR y aviso offline sin PII vía `IDespachadorAvisoRespuestaOffline`) y `CerrarConsulta` (con `VersionEsperada` opcional, nota interna oculta al solicitante, broadcast `EstadoConsultaActualizado` y evento `ConsultaCerrada`).
3. **Infraestructura (`Ascenso.Plataforma.Infrastructure/`):**
   - Migración aditiva PostgreSQL `20261218222843_AgregarMetadatosCierreConsulta` (`usuario_cierre_id`, `fecha_cierre_utc`, `nota_interna_cierre` nullable en `plataforma.consultas`).
   - `ConsultaRepository.ListarBandejaEquipoAsync` y `ObtenerNombresSolicitantesAsync` (consulta en lote sin N+1 sobre `plataforma.usuarios`/`personas`).
   - `DespachadorAvisoRespuestaOffline` reutilizando `IResolvedorDestinatarioCorreo` + `IServicioCorreoElectronico` (y `IBackgroundJobClient` opcional cuando Hangfire está habilitado), enviando correo genérico con enlace al portal y cero datos socioeconómicos.
   - Publicación de `ConsultaCerradaPayload` en `PublicadorEventosPlataformaMassTransit` y `PublicadorEventosPlataformaSinOperacion`.
4. **API + SignalR (`Ascenso.Plataforma.Api/`):**
   - Nuevo `ConsultasEquipoController` (`/api/v1/equipo/consultas`) con política PBAC `AtencionMensajeria` + `[TypeFilter(typeof(FiltroSegundoFactorRequerido))]` (`401 SEGUNDO_FACTOR_REQUERIDO`).
   - Extensión de `ConsultasHub` (`/hubs/consultas`) soportando `UnirseAConsulta` para equipo con 2FA, `ResponderComoEquipo` y `CerrarConsultaComoEquipo`; ampliación de `RegistroPresenciaConsultasEnMemoria` con `HaySolicitanteConectadoEnConsulta` y `NotificadorTiempoRealConsultasSignalR` con `NotificarConsultaCerradaAsync`.

## Auditoría y verificación CI (`Release`)
- **Correcciones de auditoría aplicadas (`A.1–A.5`):** pruebas de borde inferior (`499`/`1999`), prioridad `409 CONSULTA_CERRADA` sobre nota excedida, tolerancia a fallos post-commit en cierre, pruebas dedicadas de `DespachadorAvisoRespuestaOffline` (destinatario inactivo/inexistente y encolado Hangfire), `EmptyBodyBehavior.Allow` en cierre, verificación de 4 nuevos esquemas OpenAPI en `SwaggerApiTests` y filtro combinado `?estado=ABIERTA&programaId=P1` en integración.
- **Resultados exactos:**
  - `dotnet restore --locked-mode`: OK
  - `dotnet build --no-restore -c Release --warnaserror`: **0 errores, 0 advertencias**.
  - `dotnet format --verify-no-changes` (52 archivos `.cs` tocados/nuevos): **0 incidencias**.
  - `Domain.Tests`: **112 / 112**
  - `Application.Tests`: **123 / 123**
  - `ArchitectureTests`: **11 / 11**
  - `IntegrationTests`: **101 / 101** (PostgreSQL 17, SignalR real, MassTransit.Testing, Swagger)
  - **Total: 347 / 347 pruebas en verde.**
