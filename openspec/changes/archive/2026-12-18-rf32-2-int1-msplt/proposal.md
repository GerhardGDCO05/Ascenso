# Propuesta: Bandeja de Seguimiento, Respuesta en Tiempo Real y Cierre de Consultas — Lado Fundación (`RF-32` / HU 32.2)

## Por qué

Tras implementar el lado postulante/becario de la mensajería contextual (`rf32-1-int1-msplt`), el personal autorizado de la Fundación necesita una bandeja centralizada y filtrable por estado y programa para dar seguimiento a las consultas, responder en tiempo real viendo el contexto de la postulación o beca, cerrar hilos resueltos con control de concurrencia optimista (`C1`) y notificar en segundo plano sin PII cuando el destinatario esté desconectado (`RF-32`).

## Qué cambia

Se implementa en **`MS-PLT`** (`Apps/services/ms-plt/`, esquema `plataforma`) el lado Fundación de `RF-32` (HU 32.2), cerrando el requerimiento `RF-32` completo:

- **Dominio (`Ascenso.Plataforma.Domain/Mensajeria/`):**
  - Extensión de `Consulta` con metadatos inmutables de cierre: `UsuarioCierreId` (`Guid?`), `FechaCierreUtc` (`DateTimeOffset?`) y `NotaInternaCierre` (`string?`, máx. 500 caracteres, oculta al postulante/becario).
  - Extensión de `Consulta.Cerrar(Guid actorId, DateTimeOffset ahoraUtc, string? notaInterna = null)` validando longitud máxima de `notaInterna` y registrando el nuevo evento de dominio `ConsultaCerradaEvento`.
  - Extensión de `IConsultaRepository` con `ListarBandejaEquipoAsync(...)` y `ObtenerNombresSolicitantesAsync(...)` (resolución en lote sin N+1 vía `plataforma.usuarios`/`personas`) y extensión de `IPublicadorEventosPlataforma` con `PublicarConsultaCerradaAsync(...)`.
- **Aplicación (`Ascenso.Plataforma.Application/Mensajeria/`):**
  - Extensión de `IUsuarioActual` con `Permisos` (`IReadOnlyCollection<string>`) y `ProgramaIds` (`IReadOnlyCollection<Guid>`).
  - Servicio `ValidadorAlcanceEquipoConsultas` aplicando estrictamente PBAC oficial (`mensajeria:atender_postulaciones` para `POSTULACION`, `mensajeria:atender_becas` para `BECA`, rechazando `MIEMBRO_COMITE` y roles sin permiso con `403 ACCESO_CONSULTA_DENEGADO`) y alcance por `programa_ids` (Coordinador limitado a sus programas; Dirección/Finanzas globales si no tienen `COORDINADOR_PROGRAMA` acotado).
  - Casos de uso CQRS-Lite: `ListarBandejaConsultasEquipo`, `ObtenerConsultaEquipo`, `ResponderConsultaEquipo` (con `VersionEsperada` opcional → `409 CONCURRENCY_CONFLICT`, transición `ABIERTA → RESPONDIDA`, broadcast SignalR y despacho de aviso offline sin PII) y `CerrarConsulta` (con `VersionEsperada` opcional → `409 CONCURRENCY_CONFLICT`, `NotaInterna` opcional, broadcast SignalR `EstadoConsultaActualizado` y publicación `ConsultaCerradaEvento`).
  - Extensión de `INotificadorTiempoRealConsulta` con `NotificarConsultaCerradaAsync(...)`, de `IRegistroPresenciaConsultas` con `HaySolicitanteConectadoEnConsulta(Guid consultaId, Guid usuarioSolicitanteId)` y nuevo puerto `IDespachadorAvisoRespuestaOffline`.
- **Infraestructura (`Ascenso.Plataforma.Infrastructure/`):**
  - Actualización de `ConsultaConfiguracion` + migración aditiva PostgreSQL `AgregarMetadatosCierreConsulta` (`usuario_cierre_id`, `fecha_cierre_utc`, `nota_interna_cierre`).
  - Implementación de `ListarBandejaEquipoAsync` y `ObtenerNombresSolicitantesAsync` en `ConsultaRepository`.
  - Implementación de `DespachadorAvisoRespuestaOffline` (en segundo plano vía `IBackgroundJobClient` cuando Hangfire está habilitado o ejecución best-effort asíncrona usando `IResolvedorDestinatarioCorreo` + `IServicioCorreoElectronico` existentes, enviando un correo genérico con enlace al portal y cero datos socioeconómicos).
  - Extensión de `PublicadorEventosPlataformaMassTransit` y `PublicadorEventosPlataformaSinOperacion` con `PublicarConsultaCerradaAsync`.
- **API + SignalR (`Ascenso.Plataforma.Api/`):**
  - Nuevo `ConsultasEquipoController` (`/api/v1/equipo/consultas`) protegido a nivel de clase con política PBAC `AtencionMensajeria` (`mensajeria:atender_postulaciones` o `mensajeria:atender_becas`) + `[TypeFilter(typeof(FiltroSegundoFactorRequerido))]` (`401 SEGUNDO_FACTOR_REQUERIDO`).
  - Extensión de `ConsultasHub` (`/hubs/consultas`) para permitir que operadores autorizados con 2FA se unan al mismo grupo `consulta:{consultaId}` (recibiendo mensajes y cambios de estado en tiempo real junto al postulante y otros operadores) e invoquen `ResponderComoEquipo` y `CerrarConsultaComoEquipo`.
  - Extensión de `RegistroPresenciaConsultasEnMemoria`, `PoliticasPermisosPlataforma` y `UsuarioActualJwt`.

## Fuera de alcance explícito

- Reapertura de consultas en estado `CERRADA` (`CERRADA` es terminal/solo lectura según DDD V7 Tabla 3.3 y acuerdo de HU 32.1).
- Modificación de agregados/tablas de `RF-31` (`Notificacion`, `PlazoVigilado`), otros microservicios (`MS-POS`, `MS-BEC`, `MS-PRG`, `MS-AUD`) o `deploy/keycloak/ascenso-realm.json`.
- Carga de archivos adjuntos (`ArchivoAdjunto`).

## Capacidades

### Capacidades nuevas
- Ninguna carpeta nueva de capacidad; se extiende la capacidad existente `mensajeria-consultas`.

### Capacidades modificadas
- `mensajeria-consultas`: se agregan los requisitos de bandeja del equipo filtrable por estado/programa con PBAC+2FA, respuesta en tiempo real con notificación offline sin PII, cierre inmutable con nota interna y control de concurrencia optimista entre operadores.

## Impacto

- **Microservicio afectado:** exclusivamente `Apps/services/ms-plt/`.
- **Base de datos:** migración aditiva en `plataforma.consultas` (3 columnas nullable, sin ruptura hacia atrás).
- **Roadmaps:** al completar y archivar `rf32-2-int1-msplt`, se marcarán `[x] HU 32.2` y `[x] **RF-32**` completos en `openspec/roadmaps/por_integrante.md` y `openspec/roadmaps/por_microservicio.md`.
