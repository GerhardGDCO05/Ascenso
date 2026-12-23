# Spec Delta: MS-AUD Exportación del Reporte de Impacto (HU-33B)

## Purpose

Entregar el reporte de impacto como documento formal y verificable (`RF-33`, `HU-33B`).

## ADDED Requirements

### Requirement: Exportación con sello institucional

Un usuario con el permiso `reportes:exportar_impacto_donante` SHALL descargar el reporte de impacto de un donante en PDF o en Excel. El archivo SHALL contener los mismos datos anonimizados de `HU-33A`, el sello institucional de la Fundación, un código de verificación y la fecha de corte de los datos. Las hojas del Excel SHALL quedar protegidas contra edición.

#### Scenario: Exportación en PDF

- **GIVEN** un donante con becarios financiados
- **WHEN** la Fundación exporta su reporte con `formato=pdf`
- **THEN** recibe un PDF con el sello, el código de verificación y la fecha de corte, con páginas nuevas si el contenido no cabe en una

#### Scenario: Exportación en Excel

- **GIVEN** un donante con un caso individual consentido
- **WHEN** la Fundación exporta su reporte con `formato=xlsx`
- **THEN** recibe un libro con hojas de resumen, perfil general anonimizado y casos con consentimiento, todas protegidas

#### Scenario: Formato desconocido

- **GIVEN** un usuario con el permiso de exportación
- **WHEN** pide `formato=docx`
- **THEN** recibe `400` con el código `FORMATO_EXPORTACION_INVALIDO`

#### Scenario: Usuario que solo puede leer

- **GIVEN** un usuario con `reportes:leer_impacto_donante` pero sin el permiso de exportación
- **WHEN** intenta exportar
- **THEN** el acceso es denegado con `403`

### Requirement: Constancia verificable de cada exportación

`MS-AUD` SHALL registrar cada exportación con su código de verificación, la huella SHA-256 del archivo, el formato, los filtros, la fecha de corte y el usuario que la generó. La respuesta SHALL incluir el código y la huella en las cabeceras `X-Codigo-Verificacion` y `X-Hash-Sha256`, y la constancia SHALL poder consultarse por su código. La constancia no SHALL poder modificarse.

#### Scenario: Verificación de un archivo

- **GIVEN** un reporte exportado
- **WHEN** se consulta la constancia por el código de verificación
- **THEN** la huella registrada coincide con la del archivo descargado

#### Scenario: Código inexistente

- **GIVEN** un código que no corresponde a ninguna exportación
- **WHEN** se consulta la constancia
- **THEN** se responde `404` con el código `EXPORTACION_NO_ENCONTRADA`

#### Scenario: Intento de alterar una constancia

- **GIVEN** una constancia registrada
- **WHEN** se ejecuta un `UPDATE` directo sobre ella
- **THEN** PostgreSQL rechaza la operación
