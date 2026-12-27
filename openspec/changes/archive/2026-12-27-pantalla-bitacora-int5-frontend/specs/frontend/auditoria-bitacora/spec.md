# Spec Delta: Frontend Bitácora de Auditoría (RF-35)

## Purpose

Permitir a la Dirección y a la auditoría interna buscar en la bitácora inmutable de decisiones de `MS-AUD` y verificar su integridad desde el portal (`HU-35B`).

## ADDED Requirements

### Requirement: Consulta de la bitácora de decisiones

El portal SHALL mostrar en `/auditoria` los registros de `GET /api/v1/auditoria/registros` vía proxy BFF `"aud"`, paginados y en orden cronológico, con filtros por rango de fechas y programa, y filtros por persona, beca o responsable fijados desde el detalle de un registro, sin pedir identificadores escritos a mano.

#### Scenario: Búsqueda por rango de fechas

- **GIVEN** un usuario con `auditoria:leer` en `/auditoria`
- **WHEN** elige «Desde» y «Hasta»
- **THEN** el portal consulta con el inicio y el fin de esos días en hora de Caracas y muestra fecha, acción, cambio de estado, responsable, justificación, OTP y huella de cada registro

#### Scenario: Decisiones relacionadas

- **GIVEN** el detalle de un registro abierto
- **WHEN** el usuario elige «Del mismo responsable»
- **THEN** la tabla se filtra por ese responsable y aparece un chip que permite quitar el filtro

### Requirement: Verificación de integridad

El portal SHALL invocar `GET /api/v1/auditoria/integridad` a pedido del usuario e informar si la cadena SHA-256 está íntegra, cuántos registros se recalcularon y, si está alterada, la primera secuencia comprometida.

#### Scenario: Cadena alterada

- **GIVEN** un registro modificado fuera del sistema
- **WHEN** el usuario pulsa «Verificar integridad»
- **THEN** el portal muestra un aviso rojo con la secuencia comprometida

### Requirement: Acceso restringido

El portal SHALL mostrar la entrada «Auditoría» y permitir `/auditoria` solo a sesiones con `auditoria:leer`.

#### Scenario: Usuario sin permiso

- **GIVEN** una sesión interna sin `auditoria:leer`
- **WHEN** navega a `/auditoria`
- **THEN** el middleware la redirige a su ruta autorizada y el menú no muestra la entrada
