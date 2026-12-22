# Spec Delta: MS-AUD Paquete para Auditoría Externa (HU-36B)

## Purpose

Entregar a entes reguladores o auditores externos un paquete descargable, verificable y con sumas cuadradas (`RF-36`, `HU-36B`).

## ADDED Requirements

### Requirement: Paquete descargable según la plantilla

Un usuario con `auditoria:exportar_externa` y segundo factor SHALL generar, a partir de una plantilla activa, un ZIP con el resumen en el formato preferido (PDF o Excel protegido, con sello institucional, código de verificación y fecha de corte) y `manifiesto.json` con el alcance, los totales y la huella SHA-256 de cada archivo. Según la plantilla SHALL incluir además `desembolsos.csv`, `nomina_becarios.csv` y `respaldos_contables.csv`.

#### Scenario: Contenido según la plantilla

- **GIVEN** una plantilla con resumen de fondos, nóminas y respaldos
- **WHEN** se genera el paquete
- **THEN** el ZIP contiene el resumen, los tres CSV y el manifiesto, y cada huella del manifiesto coincide con su archivo

#### Scenario: Sin segundo factor

- **GIVEN** un usuario con el permiso cuyo token solo registra contraseña
- **WHEN** pide el paquete
- **THEN** recibe `401` con `SEGUNDO_FACTOR_REQUERIDO` y no se lee ningún dato

### Requirement: Alcance de los datos del paquete

Los datos del paquete SHALL limitarse a los periodos, programas, donantes y universidades de la plantilla y a los hechos recibidos hasta la fecha de corte. La nómina SHALL identificar a los becarios solo por UUID, sin datos personales.

#### Scenario: Paquete filtrado

- **GIVEN** desembolsos de dos universidades y de dos programas
- **WHEN** se genera el paquete de una plantilla limitada a un programa y una universidad
- **THEN** el ZIP y la cabecera `X-Neto-Desembolsado` solo reflejan ese programa y esa universidad, con los revertidos restados

### Requirement: Sumas verificadas antes de entregar

Antes de entregar el paquete, `MS-AUD` SHALL volver a leer los CSV generados y comprobar que el detalle de desembolsos tiene el mismo número de filas y suma exactamente el neto del resumen en cada moneda, y que la nómina coincide con lo desembolsado por beca. Si no cuadra SHALL responder `409 SUMATORIA_DESEMBOLSOS_NO_CUADRA` sin entregar ni registrar el paquete.

#### Scenario: Sumas que cuadran

- **GIVEN** desembolsos confirmados y revertidos
- **WHEN** se genera el paquete
- **THEN** la suma de `monto_neto` de `desembolsos.csv` y la de la nómina coinciden con el neto del resumen

#### Scenario: Sumas que no cuadran

- **GIVEN** un generador cuyo detalle difiere del resumen en un céntimo
- **WHEN** se procesa la solicitud
- **THEN** se rechaza con `SUMATORIA_DESEMBOLSOS_NO_CUADRA` y no se registra la constancia

### Requirement: Constancia inmutable del paquete

Cada paquete entregado SHALL quedar registrado con su código, plantilla, periodos, formato, fecha de corte, usuario, `verificado2FAEnSolicitud`, `sumatoriaDesembolsosVerificada`, neto por moneda, conteos, tamaño y huella SHA-256 del ZIP, consultable por el código. La constancia no SHALL poder modificarse ni borrarse.

#### Scenario: Verificación del ZIP

- **GIVEN** un paquete descargado
- **WHEN** se consulta su constancia por el código de la cabecera `X-Codigo-Verificacion`
- **THEN** la huella registrada coincide con la del ZIP y ambas verificaciones figuran en verdadero

#### Scenario: Intento de alterar la constancia

- **GIVEN** una constancia registrada
- **WHEN** se ejecuta un `UPDATE` directo sobre ella
- **THEN** PostgreSQL rechaza la operación
