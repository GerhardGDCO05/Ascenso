## Why

El comité evaluador no tiene hoy ningún canal automático desde la plataforma: los evaluadores no se enteran de que se les asignaron expedientes (RF-06, reasignaciones por RF-39) ni se les recuerda que el periodo de evaluación está por cerrar. Esto retrasa la revisión y arriesga evaluaciones incompletas al cierre. `RF-31` (HU 31.1 y HU 31.2) cierra esa brecha en `MS-PLT` (BC-08 Comunicaciones), respetando la privacidad del postulante (`RN-PLT-05`) y la idempotencia de recordatorios (`RN-PLT-06`).

## What Changes

- **HU 31.1 — Notificación de asignación:** `MS-PLT` consume el evento de integración `EvaluadoresAsignadosAPostulacion` (publicado por `MS-POS`) y, por cada evaluador, genera **una sola `Notificacion` agrupada** por operación de asignación (incluidas reasignaciones por conflicto de interés). Se entrega por correo electrónico y copia en bandeja interna. El contenido solo incluye `codigoExpediente`, nombre del programa, fecha límite y enlace a la rúbrica; nunca datos del postulante.
- **Seguimiento de plazos del comité:** cada asignación crea un `PlazoVigilado` (tipo `EVALUACION_COMITE`) que se marca `cumplido` al recibir `EvaluacionCompletada` o `AsignacionEvaluacionDesasignadaPorConflicto`.
- **HU 31.2 — Recordatorios preventivos:** un job de Hangfire (`EnviarRecordatoriosPreventivosJob`, cola `background-low`) agrupa los plazos pendientes por evaluador, programa, convocatoria y fecha límite, y envía **un único recordatorio agrupado** con la cantidad de pendientes, la fecha límite y el enlace al formulario de calificación. Idempotente mediante `RegistroRecordatorio`.
- **Configuración por programa:** el Coordinador de programa define los días de anticipación (`ConfiguracionRecordatorio`) de su programa.
- **Bandeja interna:** el evaluador autenticado consulta y marca como leídas únicamente sus propias notificaciones.
- **Infraestructura transversal en `ms-plt`:** Hangfire sobre PostgreSQL (apagable), adaptador SMTP configurable con fallback sin operación, consumidores MassTransit con *Idempotent Inbox*. Nueva migración EF Core en el esquema `plataforma`.
- Fuera de alcance: `LoteEnvioMasivoNotificacion`, `PlantillaNotificacion`, recordatorios de documentos/renovación/reportes (RF-29/RF-30), cambios en `CatalogoRbacSistema`, y cualquier modificación en `MS-POS`, `MS-PRG` o `ms-becas`.

## Capabilities

### New Capabilities
- `ms-plt/comunicacion-comite`: notificación de asignaciones al comité evaluador, recordatorios preventivos de cierre del periodo de evaluación, configuración de anticipación por programa y bandeja interna propia del evaluador.

### Modified Capabilities
<!-- Ninguna: no cambian requisitos de `rbac` ni de `usuarios-internos`; solo se reutiliza el permiso existente `mensajeria:atender_postulaciones`. -->

## Impact

- **Código:** `Apps/services/ms-plt/` (Domain, Application, Infrastructure, Api y los tres proyectos de pruebas).
- **Base de datos:** nuevas tablas `notificaciones`, `configuraciones_recordatorio`, `plazos_vigilados`, `registros_recordatorio` en el esquema `plataforma` y tablas de MassTransit (`inbox_state`, `outbox_state`) del Idempotent Inbox.
- **Dependencias NuGet (nuevas en `ms-plt`):** `Hangfire`, `Hangfire.AspNetCore`, `Hangfire.PostgreSql` (versiones alineadas con `ms-prg`: 1.8.25 / 1.8.25 / 1.21.1). El adaptador SMTP usa `System.Net.Mail` (sin paquete adicional); `MassTransit.EntityFrameworkCore` ya está centralizado en `Directory.Packages.props`. Requiere actualizar `packages.lock.json`.
- **Contratos entre servicios:** `MS-POS` debe publicar tres eventos (`EvaluadoresAsignadosAPostulacion`, `EvaluacionCompletada`, `AsignacionEvaluacionDesasignadaPorConflicto`); hoy `MS-POS` no los publica. Su emisión queda como dependencia externa a coordinar y no se implementa en este cambio.
- **Seguridad:** sin nuevos permisos; se reutiliza `mensajeria:atender_postulaciones` y el filtro 2FA existente.
- **Configuración:** nuevas secciones `Smtp`, `Hangfire`, `Comunicaciones` en `appsettings.json`, todas deshabilitadas o neutras por defecto.
