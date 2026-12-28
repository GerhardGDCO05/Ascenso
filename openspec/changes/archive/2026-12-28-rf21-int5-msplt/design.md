## Context

MS-BEC administra la suspensión según la tabla 3.2 del DDD. MS-PLT administra
los avisos, los plazos y los recordatorios según RN-PLT-06.

## Decisions

- Separar el aviso de historial del plazo. Identificar el plazo mediante
  `suspensionId`, con unicidad parcial en PostgreSQL. Resolver el sujeto de
  identidad a partir de la proyección del titular y Keycloak.
- Guardar la recepción y el efecto local en una transacción. Mantener la marca
  de cierre aunque llegue antes del alta. Bloquear por suspensión la apertura,
  el cierre y la comprobación final del trabajo de recordatorios.
- Mantener 7 y 2 días por defecto y usar la fecha civil de Caracas.
  El portal reutiliza el mismo selector, las políticas de autorización y el BFF.

## Risks / Trade-offs

Sin proyección del titular o identidad resuelta se reintenta el evento sin
asignarlo a otro usuario. La aplicación de la migración debe preceder al
consumidor. No se cambia la activación de los servicios externos por defecto.
