# Propuesta: HU 4.2 — Visualización y Notificación del Resultado de Elegibilidad al Postulante (`MS-POS`)

## 1. Contexto y Problema
Con la HU 4.1 (`rf4-1-int1-mspos`), `ms-postulaciones` (`MS-POS`) ya ejecuta el motor síncrono `MotorElegibilidadBasica` al enviarse una postulación y persiste `VerificacionElegibilidad` con sus 7 `DetalleReglaEvaluada`. Sin embargo, al contrastar contra los criterios de aceptación de la **Historia 4.2** y la sección 6.1 del DDD V7, existen cuatro brechas en `MS-POS`:

1. **Control de acceso (`403 Forbidden`):** `GET /api/v1/postulaciones/{postulacionId}/verificacion-elegibilidad` responde hoy `404` ante un usuario no titular en lugar de `403 Forbidden`, y no contempla el conjunto de roles internos administrativos autorizados de la Fundación (excluyendo explícitamente a `MIEMBRO_COMITE` y otros postulantes).
2. **Privacidad en eventos asíncronos (cero PII socioeconómica):** `PostulacionDictaminadaNoElegibleEvento` hoy copia el texto crudo de `MotivoNoElegibilidad`, el cual incluye montos exactos de ingresos familiares. Según DDD V7 §6.1 y el Criterio 3 de HU 4.2, ese detalle solo debe verse dentro del portal autenticado, nunca en el evento de RabbitMQ ni en el correo.
3. **Vista liviana y contextualizada para el expediente del postulante:** `VerificacionElegibilidadDto` no incluye el `EstadoPostulacion` actual, `CausaNoElegibilidad`, el listado filtrado de `ReglasIncumplidas` (`esExcluyente && !cumple`), el `MensajeEstadoPostulante` (favorable sin mensajes de rechazo en `EN_VERIFICACION`/`EN_EVALUACION`, o explicativo en `NO_ELEGIBLE`) ni el indicador/enlace al canal de consultas (`RF-32`).
4. **Publicación real con MassTransit/RabbitMQ y sobre `EventoIntegracion<T>`:** `MS-POS` necesita emitir `PostulacionDictaminadaNoElegible` envuelto en el sobre canónico `EventoIntegracion<T>` (con `eventId` UUIDv7 para *Idempotent Inbox* en `MS-PLT`, `urlAccion` y cero PII) a través de un adaptador MassTransit condicional (`Mensajeria:Habilitada`).

## 2. Alcance y Límites de Microservicios
- **Dentro de alcance (`Apps/services/ms-postulaciones/`):**
  - Excepción de dominio `403 Forbidden` para acceso no autorizado al dictamen.
  - Sanitización estricta sin PII en `PostulacionDictaminadaNoElegibleEvento` y textos legibles en español en `MotorElegibilidadBasica`.
  - Enriquecimiento de `VerificacionElegibilidadDto` y `PostulacionMapeador` para Criterios 1 y 2 (reflejando inmediatamente cambios de estado actuales y futuras anulaciones de HU 4.3).
  - Sobre canónico `EventoIntegracion<TPayload>` y `PostulacionDictaminadaNoElegiblePayload` (alineado con `ms-becas` y DDD V7 §6.1).
  - Adaptador `PublicadorEventosPostulacionMassTransit` activado cuando `Mensajeria:Habilitada = true` (conservando `PublicadorEventosPostulacionSinOperacion` por defecto cuando es `false`) y pruebas con `MassTransit.TestFramework`.
  - Actualización de `PostulacionesController`, `SwaggerApiTests` y suite completa en `Release`.
- **Fuera de alcance:**
  - Consumidor *Idempotent Inbox* y envío SMTP/notificación interna en `MS-PLT` (`RF-29`, responsabilidad del Integrante 5; `ms-plataforma` aún no existe en el repositorio). `MS-POS` deja listo el contrato estable con `eventId` UUIDv7 y `urlAccion` sin PII para su consumo directo.
  - No se modifican `ms-prg`, `ms-becas` ni módulos del Integrante 2. No se requieren migraciones EF Core (no cambian tablas ni columnas).

## 3. Referencias
- `docs/Enunciado/PRD Desarrollo.md` (`RF-04`, `RF-29`, `RF-32`)
- `docs/Explicacion_del_DDD_V7.md` (`DEC-09`, `RN-PLT-01`, sección `6.1`)
- `openspec/roadmaps/por_integrante.md` y `openspec/roadmaps/por_microservicio.md`
- `Apps/services/ms-becas/Ascenso.Becas.Application/IntegracionEventos/EventoIntegracion.cs`
