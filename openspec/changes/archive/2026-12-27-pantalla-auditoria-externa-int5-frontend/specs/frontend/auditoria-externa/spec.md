# Spec Delta: Frontend Auditoría Externa (RF-36)

## Purpose

Permitir a quien tenga `auditoria:exportar_externa` gestionar plantillas de exportación y generar paquetes verificables para entes externos (`HU-36A`, `HU-36B`).

## ADDED Requirements

### Requirement: Gestión de plantillas

El portal SHALL listar, crear, editar y retirar plantillas en `/auditoria/externa`, exigiendo nombre, al menos un periodo y al menos un contenido, y mostrando el alcance con nombres legibles.

#### Scenario: Crear plantilla incompleta

- **GIVEN** el formulario de nueva plantilla sin periodos elegidos
- **WHEN** el usuario intenta guardar
- **THEN** el botón queda deshabilitado y se indica «Elige al menos un periodo.»

### Requirement: Generación del paquete

El portal SHALL generar y descargar el ZIP de una plantilla activa y mostrar el código de verificación, la huella SHA-256 y el neto desembolsado por moneda.

#### Scenario: Paquete generado

- **GIVEN** una plantilla activa y una sesión con segundo factor
- **WHEN** el usuario pulsa «Generar paquete»
- **THEN** se descarga el ZIP y aparece el aviso con su código, huella y neto por moneda

### Requirement: Verificación del paquete

El portal SHALL consultar `GET /api/v1/auditoria-externa/paquetes/{codigo}` y mostrar la constancia con periodos, movimientos, becarios, neto, sumas verificadas, 2FA y huella.

#### Scenario: Código válido

- **GIVEN** un código de un paquete generado
- **WHEN** el usuario lo verifica
- **THEN** el portal confirma que el paquete es auténtico y muestra su constancia

### Requirement: Acceso restringido

El portal SHALL redirigir `/auditoria/externa` cuando la sesión no tenga `auditoria:exportar_externa`.

#### Scenario: Sin permiso

- **GIVEN** una sesión con `auditoria:leer` y sin `auditoria:exportar_externa`
- **WHEN** abre `/auditoria/externa`
- **THEN** el middleware la redirige a `/auditoria`
