# Spec Delta

## ADDED Requirements

### Requirement: Campana de Notificaciones del Equipo Interno y Sincronización Resiliente en `Topbar`
El sistema SHALL incorporar en el bloque de utilidades derecho del `Topbar` (fuera del `<nav>` principal para que nunca se colapse en el menú **Más**) un botón de campana con enlace directo a `/notificaciones` y badge de conteo de no leídas, visible exclusivamente para sesiones de equipo interno, sincronizado por eventos de ventana y recuperación de foco/navegación sin polling agresivo, y con degradación silenciosa ante `401 SEGUNDO_FACTOR_REQUERIDO` o errores transitorios.

#### Scenario: Visibilidad de la campana y formato del contador para equipo interno
- **GIVEN** un usuario interno autenticado visualizando cualquier pantalla del shell con `Topbar`
- **WHEN** se renderiza la barra superior en escritorio o móvil y `contarMisNotificacionesNoLeidas()` retorna un conteo mayor a `0`
- **THEN** el botón de campana permanece fijo en el bloque de utilidades derecho fuera del menú **Más**, enlaza directamente a `/notificaciones`, se resalta con estilo activo al encontrarse en `/notificaciones`, y muestra un badge circular en `#F97316` con el número exacto o `99+` cuando supera `99`
- **AND** para sesiones exclusivas de Postulante la campana no se renderiza ni dispara consultas a `ms-plt`.

#### Scenario: Sincronización por evento de lectura y degradación silenciosa ante 401 2FA o fallo transitorio
- **GIVEN** un usuario interno con la campana visible en el `Topbar`
- **WHEN** se emite el evento de ventana `ascenso:notificaciones-actualizadas`, cambia de ruta o la pestaña recupera foco, o bien `contarMisNotificacionesNoLeidas()` responde `401 SEGUNDO_FACTOR_REQUERIDO` o error de red
- **THEN** ante actualizaciones válidas el contador se refresca inmediatamente sin depender de intervalos cortos de polling
- **AND** ante `401 SEGUNDO_FACTOR_REQUERIDO` o fallo transitorio el `Topbar` absorbe silenciosamente el error ocultando el badge sin reintentos en bucle ni alertas disruptivas.
