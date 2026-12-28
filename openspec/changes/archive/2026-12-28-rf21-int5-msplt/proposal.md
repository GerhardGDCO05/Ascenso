## Why

El aviso de suspensión de RF-21 ya llega al becario, pero el plazo de revisión
no entraba en el barrido de recordatorios de RF-30. La tarea 3.8 de MS-BEC
requiere validar este tramo en el servicio propietario de comunicaciones.

## What Changes

- Consumir los dos eventos v1 de desembolsos suspendidos y reanudados.
- Abrir una revisión con fecha, cerrarla por suspensión y evitar reenvíos.
- Permitir configurar la anticipación desde el selector de Administración.

## Capabilities

### Modified Capabilities

- `ms-plt/hitos-postulante` incorpora revisión de suspensión en los plazos vigilados.

## Impact

MS-PLT, su esquema PostgreSQL, la cola de hitos del becario y el selector
existente. Se conserva el contrato publicado por MS-BEC y su propiedad
sobre el estado de la beca. No se añade una notificación inmediata adicional.
