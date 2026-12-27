## Context

`MS-PLT` ya tenía, desde `RF-31`, el agregado `Notificacion`, `PlazoVigilado`, `ConfiguracionRecordatorio`, `RegistroRecordatorio`, el job de recordatorios y la bandeja `notificaciones/mias` filtrada por el `sub` del JWT. `MS-POS` publica eventos de dominio crudos y `MS-BEC` publica sobres `EventoIntegracion<T>` en exchanges `Ascenso.Becas:<Nombre>`.

## Decisions

1. **Un solo caso de uso de hitos** (`ProcesarHitosPostulanteCommandHandler`) con una sobrecarga por evento: deduplica por `EventId`, resuelve el usuario, aplica proyección y plazos, y crea la notificación en una sola transacción. El correo se envía después; si falla, la notificación queda `FALLIDA` sin revertir nada.
2. **Proyección `ExpedienteDestinatario`** en lugar de consultar a otros servicios: los desembolsos solo traen `BecaId` y la oferta solo `PostulacionId`. Si el titular aún no está proyectado se lanza una excepción transitoria y el bus reintenta (consistencia eventual).
3. **Usuario por atributo de Keycloak `postulante_id`.** Si no se resuelve, la notificación queda con el `PostulanteId` y la advertencia `USUARIO_NO_RESUELTO`, sin bloquear el flujo.
4. **Fechas en hora de Caracas (UTC-4)** para los plazos y textos, como el resto de la plataforma.
5. **Configuración por tipo de plazo** reutilizando el comando y la consulta de `RF-31` con un parámetro `TipoPlazo` (por defecto `EVALUACION_COMITE`), expuesto por slug en la API. Valores por defecto: comité 5/2 días, postulante y becario 7/2 días.
6. **MS-POS solo cambia configuración** (`SetEntityName`) para que los exchanges tengan nombres estables, sin tocar dominio ni mensajes.

## Risks / Trade-offs

- Un plazo de subsanación reprogramado conserva los registros de recordatorio ya enviados para los mismos días; es aceptable porque la reapertura genera su propia notificación inmediata.
- Si `MS-PRG` no responde al activar la beca, no se registran los plazos de reporte y renovación; se registra en logs y la notificación se entrega igual.
