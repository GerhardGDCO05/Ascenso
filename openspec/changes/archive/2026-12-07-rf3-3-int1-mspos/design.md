# Design: Envío Formal de Postulación y Congelamiento de Documentos (HU 3.3)

## Context

`MS-POS` ya implementa el ciclo de borrador (`BorradorPostulacion` + `DocumentoSoporteBorrador`) con validación de perfil completo (`IPostulanteRepository`), vigencia síncrona de convocatoria (`IConvocatoriasClient`), política de no doble beneficio (`IProgramasClient`, `IBecasActivasClient`, `ValidadorNoDobleBeneficio`), almacenamiento privado (`IAlmacenamientoArchivosBorrador`) y auditoría (`IPublicadorAuditoria`).

La HU 3.3 formaliza la transición del borrador hacia la entidad oficial `Postulacion` en estado `Recibida`, garantizando atomicidad, congelamiento de documentos, control de concurrencia e inicio desacoplado de notificación y verificación automática.

## Goals / Non-Goals

**Goals:**
- Exponer el resumen previo al envío (`GET /api/v1/borradores-postulacion/{borradorId}/resumen-envio`) con lista exacta de documentos obligatorios faltantes y `PuedeEnviar`.
- Ejecutar el envío formal (`POST /api/v1/borradores-postulacion/{borradorId}/enviar`) en una única transacción atómica que cierra el borrador (`ENVIADO`), crea la `Postulacion` (`RECIBIDA`) con código inmutable y congela todos sus `DocumentoPostulacion`.
- Revalidar en servidor: perfil `Completo`, convocatoria `Publicada` y vigente `<= 23:59:59 UTC-4`, no doble beneficio y completitud de todos los documentos obligatorios (opcionales omitibles).
- Proteger contra doble clic concurrente mediante bloqueo optimista (`version` en `borradores_postulacion`) + índice único `(postulante_id, convocatoria_id)` en `postulaciones.postulaciones`.
- Registrar el hito de trazabilidad (`IPublicadorAuditoria`) y publicar `PostulacionRecibidaEvento` vía `IPublicadorEventosPostulacion` **después** de confirmar la transacción, sin degradar el tiempo de respuesta ni introducir Hangfire.
- Permitir al postulante consultar sus postulaciones enviadas y su comprobante (`GET /api/v1/postulaciones/mias` y `GET /api/v1/postulaciones/{postulacionId}`).

**Non-Goals:**
- No implementa la verificación/rechazo de documentos por el equipo (HU 3.4) ni la verificación automática de elegibilidad (HU 4.1); solo deja el modelo `DocumentoPostulacion` y el evento `PostulacionRecibidaEvento` preparados.
- No modifica `MS-PRG`, `MS-BEC` ni agrega Hangfire.

## Decisions

1. **Agregado `Postulacion` y copia congelada `DocumentoPostulacion`:**
   - Al enviar el borrador, `Postulacion.CrearDesdeBorrador(...)` copia los metadatos inmutables de cada `DocumentoSoporteBorrador` (ID de requisito, nombre original, MIME, tamaño, ruta de almacenamiento, SHA-256, fecha de carga) en entidades `DocumentoPostulacion` con `Congelado = true` y `Estado = EstadoDocumentoPostulacion.Congelado`.
   - El código de comprobante se genera de forma determinista a partir del año UTC-4 y el prefijo del `Guid` v7 (ej. `POST-2026-019B8F2A`), garantizando unicidad y legibilidad en el comprobante.
2. **Transacción atómica y concurrencia:**
   - `EnviarPostulacionCommandHandler` carga el borrador con seguimiento (`ObtenerParaActualizarPorIdAsync`), marca `borrador.MarcarComoEnviado(usuarioId, ahora)` (incrementando `Version`, que actúa como concurrency token), agrega `Postulacion` vía `IPostulacionRepository.AgregarAsync(...)` y confirma ambos cambios en una sola llamada a `IUnitOfWork.GuardarCambiosAsync`.
   - En PostgreSQL, la tabla `postulaciones.postulaciones` define `ux_postulaciones_postulante_convocatoria` sobre `(postulante_id, convocatoria_id)` (traducido a `409 POSTULACION_DUPLICADA`) y `ux_postulaciones_codigo` sobre `codigo_postulacion`. Un conflicto de concurrencia optimista (`DbUpdateConcurrencyException`) sobre el borrador se traduce a `409 BORRADOR_NO_EDITABLE`.
3. **Trazabilidad y publicación post-commit (`PostulacionRecibida`):**
   - Solo después de que `GuardarCambiosAsync` retorna con éxito, el handler registra el evento de auditoría (`IPublicadorAuditoria.PublicarAsync`, best-effort capturando fallos en `IRegistradorFalloAuditoria` igual que los demás handlers del servicio) y publica `PostulacionRecibidaEvento` a través de `IPublicadorEventosPostulacion.PublicarPostulacionRecibidaAsync(...)` (también best-effort para que un fallo transitorio del bus no revierta ni oculte el comprobante ya persistido).
   - En `Infrastructure`, `PublicadorEventosPostulacionSinOperacion` registra el evento por `ILogger` y cumple el puerto sin requerir broker externo en desarrollo/CI, listo para conectarse a MassTransit/RabbitMQ cuando se habilite mensajería.
4. **Aislamiento de consultas y registro en fábricas DI:**
   - Tanto el resumen previo como el envío y las consultas de postulaciones filtran estrictamente por el `Postulante` dueño del `UsuarioId` autenticado (`404` si pertenece a otro postulante).
   - `IPostulacionRepository` e `IPublicadorEventosPostulacion` se registrarán en `Infrastructure/DependencyInjection.cs` y como dobles `Substitute.For<...>()` en todas las fábricas de integración (`PostulacionesWebApplicationFactory`, `SwaggerApiTests`, `EnsambladoApiTests`, `Controllers/` y `Seguridad/`).
