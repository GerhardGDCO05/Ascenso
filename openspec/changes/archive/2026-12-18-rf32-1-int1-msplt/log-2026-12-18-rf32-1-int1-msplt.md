# Bitácora de Cambio: `rf32-1-int1-msplt` (2026-12-18)

## Resumen
- **Historia de Usuario:** HU 32.1 — Creación de Consultas y Mensajería en Tiempo Real (Lado Postulante/Becario) (`RF-32`).
- **Microservicio:** `MS-PLT` (`Apps/services/ms-plt/`, esquema PostgreSQL `plataforma`).
- **Rama:** `feature/hu-32-1-ms-plt-mensajeria-postulante` (creada desde `origin/develop` `c4c7dca`).
- **Estado:** Implementado, auditado (anti-alucinaciones + estándar de pruebas) y verificado en `Release`.

## Implementación realizada
1. **Dominio (`Ascenso.Plataforma.Domain/Mensajeria/`):**
   - Agregado raíz `Consulta` (hereda `AggregateRoot`, UUIDv7 determinista vía `UuidV7.Nuevo(ahoraUtc)`, concurrencia optimista `Version` por `C1`, `TipoReferenciaConsulta`, `ReferenciaId`, `PostulacionId`, `BecaId`, `ProgramaId`, `Asunto`, `EstadoConsulta`, `CoordinadorAsignadoId`, `FechaUltimoMensaje`) y entidad inmutable `MensajeConsulta`.
   - 6 excepciones de dominio (`400`, `403`, `404`, `409`, `503`), eventos de dominio (`ConsultaCreadaEvento`, `MensajeConsultaEnviadoEvento`) y puertos (`IConsultaRepository`, `IVerificadorTitularidadReferenciaClient`, extensión de `IPublicadorEventosPlataforma`).
2. **Aplicación (`Ascenso.Plataforma.Application/Mensajeria/`):**
   - Comandos `CrearConsulta` y `EnviarMensajeConsulta`; consultas `ListarMisConsultas`, `ObtenerConsulta` y `SincronizarMensajesConsulta`; validadores `FluentValidation`; `OpcionesMensajeriaConsultas` (`LongitudMaximaMensaje = 2000`); puertos `INotificadorTiempoRealConsulta` e `IRegistroPresenciaConsultas`; payloads sin PII (`ConsultaCreadaPayload`, `MensajeConsultaEnviadoPayload`).
3. **Infraestructura (`Ascenso.Plataforma.Infrastructure/`):**
   - Tablas `plataforma.consultas` y `plataforma.mensajes_consulta` con migración `20261218212838_AgregarMensajeriaConsultas`.
   - `ConsultaRepository` (con sincronización cronológica exacta por `(FechaEnvio, Id)`).
   - `VerificadorTitularidadReferenciaHttpClient` fail-closed (`503`) + `VerificadorTitularidadReferenciaSinOperacion`.
   - Extensión de `PublicadorEventosPlataformaMassTransit` y `PublicadorEventosPlataformaSinOperacion`.
4. **API + SignalR (`Ascenso.Plataforma.Api/`):**
   - `ConsultasController` (`/api/v1/consultas`, sin 2FA obligatorio por `RN-PLT-01`, validación estricta de titularidad `403`).
   - `ConsultasHub` (`/hubs/consultas`), `NotificadorTiempoRealConsultasSignalR`, `RegistroPresenciaConsultasEnMemoria` y `ContextoPrincipalSignalR` (`AsyncLocal<ClaimsPrincipal?>` para propagar `Context.User` en SignalR).
   - Soporte JWT `?access_token=` para `/hubs/consultas` y CORS condicional `.AllowCredentials()`.

## Auditoría y verificación CI (`Release`)
- **Correcciones de auditoría aplicadas (`A.1–A.6`):** UUIDv7 determinista con `TimeProvider`, resolución coherente de `RolRemitente` por `TipoReferenciaConsulta`, captura de `NotSupportedException` fail-closed en HTTP, cobertura completa de `ConsultasHub` (`401`, `EnviarMensaje`, `CERRADA`, vacío), desempate PostgreSQL con misma `FechaEnvio`, y alineación completa al estándar de pruebas (`docs/est_ndar_de_testing_net_ddd_hexagonal .md`).
- **Resultados exactos:**
  - `dotnet restore --locked-mode`: OK (`Microsoft.AspNetCore.SignalR.Client 10.0.15` en `IntegrationTests`, `packages.lock.json` actualizado).
  - `dotnet build --no-restore -c Release --warnaserror`: **0 errores, 0 advertencias**.
  - `dotnet format --verify-no-changes` (archivos modificados/nuevos): **0 incidencias**.
  - `Domain.Tests`: **100 / 100**
  - `Application.Tests`: **91 / 91**
  - `ArchitectureTests`: **11 / 11**
  - `IntegrationTests`: **91 / 91** (PostgreSQL 17, WireMock.Net, MassTransit.Testing, Swagger, SignalR real)
  - **Total: 293 / 293 pruebas en verde.**
