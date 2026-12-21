# Tasks

## 1. Dominio

- [x] 1.1 Implementar `EventoHistorialBecario` y `HechoHistorialInvalidoException`, verificando datos obligatorios, normalización de códigos, truncado a microsegundos y fechas en UTC.

## 2. Aplicación

- [x] 2.1 Implementar `RegistrarHechoHistorialCommandHandler` idempotente por `eventId`, verificando el hecho nuevo, el duplicado y el rechazo sin abrir transacción.
- [x] 2.2 Implementar `ObtenerMiHistorialQuery` con `ValidacionPaginacion`, verificando que delega solo el postulante recibido y rechaza paginación inválida.

## 3. Infraestructura

- [x] 3.1 Crear la migración `HistorialBecario` con triggers de inmutabilidad, verificando contra PostgreSQL 17 el orden descendente, la idempotencia y el rechazo de `UPDATE`/`DELETE`.
- [x] 3.2 Implementar `HechoHistorialBecarioConsumidor` enlazado al intercambio de MS-BEC, verificando con el arnés de MassTransit la URN del productor, la proyección, la reentrega y la cola de error.

## 4. API

- [x] 4.1 Exponer `GET /api/v1/historial/mi-historial` con el permiso `historial:leer_propio`, verificando `401`, `403` sin el permiso o sin `postulante_id`, `200` con el postulante del token y `405` para `DELETE`.

## 5. Verificación y cierre

- [x] 5.1 Ejecutar build Release con `--warnaserror`, `dotnet format --verify-no-changes` y `dotnet test`, con el 100 % en verde.
- [x] 5.2 Documentar el contrato consumido en `docs/contratos/ms-aud/eventos.md`.
- [x] 5.3 Validar con `openspec validate --strict`, crear la bitácora y marcar `HU-28A` en los roadmaps.
