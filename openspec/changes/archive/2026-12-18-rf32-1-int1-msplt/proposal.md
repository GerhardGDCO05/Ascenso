# Propuesta: Mensajería Contextual en Tiempo Real — Lado Postulante/Becario (`RF-32` / HU 32.1)

## Por qué

Los postulantes y becarios necesitan un canal de comunicación directo, contextual y casi en tiempo real con el equipo de la Fundación, vinculado obligatoriamente a una postulación o beca específica (`RF-32`). De acuerdo con el DDD V7 (`MS-PLT`), la mensajería vive desacoplada en `MS-PLT` para mantener las conexiones persistentes (SignalR) y las notificaciones en segundo plano aisladas de los microservicios transaccionales (`MS-POS` y `MS-BEC`).

## Qué cambia

Se implementa en **`MS-PLT`** (`Apps/services/ms-plt/`, esquema `plataforma`) el lado Postulante/Becario de `RF-32` (HU 32.1):

- **Dominio (`Ascenso.Plataforma.Domain/Mensajeria/`):**
  - Agregado raíz `Consulta` (nomenclatura literal del DDD V7; hereda `AggregateRoot` con concurrencia optimista `Version` por `C1`), vinculado obligatoriamente a `TipoReferenciaConsulta` (`POSTULACION` / `BECA`), `ReferenciaId` (y columnas explícitas `PostulacionId` / `BecaId`), `ProgramaId` (necesario para filtrado por alcance de coordinación en HU 32.2), `UsuarioSolicitanteId`, `Asunto`, `EstadoConsulta` (`ABIERTA`, `RESPONDIDA`, `CERRADA`), `CoordinadorAsignadoId` (nullable, reservado para HU 32.2) y `FechaUltimoMensaje`.
  - Entidad inmutable `MensajeConsulta` (sin edición ni borrado silencioso, `FechaEnvio` UTC generada por el servidor).
  - Reglas de ciclo de vida del solicitante: nace en `ABIERTA` con su mensaje inicial; un nuevo mensaje en `RESPONDIDA` transiciona automáticamente a `ABIERTA`; cualquier envío sobre `CERRADA` se rechaza (`409 CONSULTA_CERRADA`, terminal según Tabla 3.3 del DDD V7).
  - Excepciones de dominio (`400`, `403`, `404`, `409`, `503`), eventos de dominio (`ConsultaCreadaEvento`, `MensajeConsultaEnviadoEvento`) y puertos (`IConsultaRepository`, `IVerificadorTitularidadReferenciaClient`, extensión de `IPublicadorEventosPlataforma`).
- **Aplicación (`Ascenso.Plataforma.Application/Mensajeria/`):**
  - Casos de uso CQRS-Lite: `CrearConsulta`, `EnviarMensajeConsulta`, `ListarMisConsultas` (paginado), `ObtenerConsulta`, `SincronizarMensajesConsulta` (recuperación incremental tras reconexión).
  - Validación con `FluentValidation` y longitud máxima de mensaje parametrizada (`OpcionesMensajeriaConsultas.LongitudMaximaMensaje`, valor por defecto `2000`).
  - Persistencia en PostgreSQL **antes** de emitir eventos en tiempo real (`INotificadorTiempoRealConsulta`) y publicar eventos de integración en segundo plano (`ConsultaCreadaPayload`, `MensajeConsultaEnviadoPayload`, sin PII socioeconómica).
- **Infraestructura (`Ascenso.Plataforma.Infrastructure/`):**
  - Tablas `plataforma.consultas` y `plataforma.mensajes_consulta` con índices optimizados y migración EF Core PostgreSQL.
  - `ConsultaRepository`.
  - `VerificadorTitularidadReferenciaHttpClient` (fail-closed `503`, `404`, `403` contra `MS-POS` / `MS-BEC` cuando `ServiciosExternos:Postulaciones:Habilitado` / `ServiciosExternos:Becas:Habilitado` estén activos) + `VerificadorTitularidadReferenciaSinOperacion` para desarrollo/CI aislado.
  - Extensión de `PublicadorEventosPlataformaMassTransit` y `PublicadorEventosPlataformaSinOperacion`.
- **API + Tiempo Real (`Ascenso.Plataforma.Api/`):**
  - `ConsultasController` (`/api/v1/consultas`) con autenticación JWT obligatoria (sin exigir 2FA porque `POSTULANTE` y `BECARIO` tienen `Exige2FA = false` según `RN-PLT-01`) y validación estricta de titularidad (`403 ACCESO_CONSULTA_DENEGADO`).
  - `ConsultasHub` (`/hubs/consultas`) con SignalR autenticado por JWT (soportando `Authorization: Bearer` y query string `?access_token=`), grupos aislados `consulta:{consultaId}`, validación de titularidad en cada método del Hub y registro de presencia en tiempo real para informar en el evento en segundo plano si el equipo responsable estaba desconectado.

## Fuera de alcance explícito (HU 32.1)

- Bandeja de coordinación/atención, asignación de coordinador, respuesta del equipo y cierre manual de consultas (corresponden a **HU 32.2**).
- Carga de `ArchivoAdjunto` en Firebase Storage (no solicitado en HU 32.1; `MensajeConsulta` queda preparado para extensión futura).
- Modificación de `MS-POS`, `MS-BEC` o `deploy/keycloak/ascenso-realm.json` (se respeta el alcance estricto del microservicio `MS-PLT`; el contrato interno esperado para `MS-POS`/`MS-BEC` queda documentado en `design.md`).

## Capacidades

### Capacidades nuevas
- `mensajeria-consultas`: Creación de consultas contextuales, envío/recepción de mensajes inmutables en tiempo real vía SignalR, control estricto de titularidad y sincronización incremental tras reconexión en `MS-PLT`.

### Capacidades modificadas
- Ninguna capacidad previa de `MS-PLT` cambia su contrato público; se extiende `IPublicadorEventosPlataforma` con dos eventos de mensajería y se habilita el middleware JWT query-string (`access_token`) únicamente para `/hubs/consultas`.

## Impacto

- **Microservicio afectado:** exclusivamente `Apps/services/ms-plt/`.
- **Base de datos:** nueva migración aditiva en esquema `plataforma` (tablas `consultas` y `mensajes_consulta`).
- **Dependencias NuGet:** se añade `Microsoft.AspNetCore.SignalR.Client` (`10.0.15`) únicamente en `Ascenso.Plataforma.IntegrationTests` (con regeneración de `packages.lock.json` vía `--force-evaluate`); el servidor SignalR forma parte del framework compartido ASP.NET Core 10 (`Microsoft.NET.Sdk.Web`).
- **Roadmaps:** `RF-32` se marcará completo cuando también se cierre HU 32.2 (en este cambio se documenta el avance de HU 32.1).
