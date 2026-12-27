# Spec Delta: Frontend Impacto a Donantes (RF-33)

## Purpose

Permitir a la Dirección consultar y exportar el reporte de impacto de cada donante y al becario gestionar sus consentimientos (`HU-33A`, `HU-33B`).

## ADDED Requirements

### Requirement: Reporte de impacto agregado

El portal SHALL mostrar en `/auditoria/impacto-donantes` el resultado de `GET /api/v1/reportes/donantes/{id}/impacto` para el donante elegido, con filtros por programa y periodo, mostrando solo datos agregados y los casos individuales con consentimiento vigente.

#### Scenario: Consulta de un donante

- **GIVEN** un usuario con `reportes:leer_impacto_donante`
- **WHEN** elige un donante
- **THEN** ve becarios financiados, activos y finalizados, promedio académico, ejecución por moneda y distribuciones por universidad, carrera y rango de ingreso con nombres legibles

### Requirement: Exportación sellada y verificación

El portal SHALL permitir a quien tenga `reportes:exportar_impacto_donante` descargar el reporte en PDF o Excel, mostrar el código de verificación y la huella SHA-256, y comprobar cualquier código con `GET /api/v1/reportes/exportaciones/{codigo}`.

#### Scenario: Exportar y verificar

- **GIVEN** un reporte cargado
- **WHEN** el usuario exporta en PDF y luego verifica el código mostrado
- **THEN** se descarga el archivo y el portal confirma que el reporte es auténtico con su formato, fecha y huella

### Requirement: Consentimientos del becario

El portal SHALL permitir al becario, en `/mis-becas/consentimientos`, otorgar un consentimiento eligiendo una beca propia y un donante que financie su programa, y revocar los vigentes con confirmación.

#### Scenario: Revocar un consentimiento

- **GIVEN** un consentimiento vigente
- **WHEN** el becario confirma «Sí, revocar»
- **THEN** el portal invoca la revocación y lo muestra en la lista de revocados

### Requirement: Acceso por pestaña

El portal SHALL redirigir `/auditoria/impacto-donantes` cuando la sesión no tenga `reportes:leer_impacto_donante`, y enlazar el menú «Auditoría» a la primera pestaña autorizada.

#### Scenario: Administrador financiero

- **GIVEN** una sesión con `reportes:leer_impacto_donante` y sin `auditoria:leer`
- **WHEN** abre `/auditoria`
- **THEN** el middleware la redirige a `/auditoria/impacto-donantes`
