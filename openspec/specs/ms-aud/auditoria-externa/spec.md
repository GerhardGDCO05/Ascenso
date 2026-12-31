# ms-aud/auditoria-externa Specification

## Purpose

Permitir que el personal autorizado defina qué información entregar a entes reguladores o auditorías externas y descargue el paquete verificable (`RF-36`, `HU-36A`, `HU-36B`).

## Requirements

### Requirement: Acceso con permiso y segundo factor

Las plantillas de exportación SHALL requerir el permiso `auditoria:exportar_externa` y un token emitido tras completar el segundo factor (claim `amr` con `otp`, `totp` o `mfa`, o claim `acr` de nivel 2FA). Sin segundo factor SHALL responderse `401` con el código `SEGUNDO_FACTOR_REQUERIDO`; sin el permiso, `403`.

#### Scenario: Token sin segundo factor

- **GIVEN** un usuario con el permiso cuyo token solo registra contraseña
- **WHEN** consulta las plantillas
- **THEN** recibe `401` con el código `SEGUNDO_FACTOR_REQUERIDO`

#### Scenario: Usuario sin permiso

- **GIVEN** un usuario con segundo factor pero sin `auditoria:exportar_externa`
- **WHEN** consulta las plantillas
- **THEN** recibe `403`

### Requirement: Definición de parámetros de exportación

Un usuario autorizado SHALL crear, actualizar, listar y desactivar plantillas con: nombre único entre las activas, al menos un periodo académico, filtros opcionales de programas, donantes y universidades (vacío significa todos), al menos un contenido (resumen de fondos desembolsados, nóminas de becarios o respaldos contables) y formato preferido PDF o XLSX. Una plantilla desactivada no SHALL modificarse.

#### Scenario: Ciclo de vida de una plantilla

- **GIVEN** un usuario autorizado con segundo factor
- **WHEN** crea una plantilla, la actualiza y luego la desactiva
- **THEN** recibe `201`, `200` y `204`; la plantilla deja de aparecer en la lista de activas y un nuevo intento de modificarla responde `409`

#### Scenario: Nombre repetido

- **GIVEN** una plantilla activa con un nombre
- **WHEN** se crea otra con el mismo nombre
- **THEN** se responde `409` con el código `PLANTILLA_EXPORTACION_DUPLICADA`

#### Scenario: Parámetros inválidos

- **GIVEN** una plantilla sin periodos académicos o con un formato desconocido
- **WHEN** se intenta crear
- **THEN** se responde `400` con `PLANTILLA_EXPORTACION_INVALIDA` o `FORMATO_EXPORTACION_INVALIDO`

### Requirement: Conservación de las plantillas

Las plantillas no SHALL borrarse: PostgreSQL SHALL rechazar `DELETE` y `TRUNCATE` sobre la tabla, para que los paquetes generados mantengan su referencia.

#### Scenario: Intento de borrado directo

- **GIVEN** una plantilla registrada
- **WHEN** se ejecuta un `DELETE` directo sobre ella
- **THEN** PostgreSQL rechaza la operación

### Requirement: Paquete descargable según la plantilla

Un usuario con `auditoria:exportar_externa` y segundo factor SHALL generar, a partir de una plantilla activa, un ZIP con el resumen en el formato preferido (PDF o Excel protegido, con sello institucional, código de verificación y fecha de corte) y `manifiesto.json` con el alcance, los totales y la huella SHA-256 de cada archivo. Según la plantilla SHALL incluir además `desembolsos.csv`, `nomina_becarios.csv` y `respaldos_contables.csv`. El código SHALL mostrarse con el formato legible `VER-XXXXXX-XXXXX-XXXXX-XXXXX-XXXXX` (base 32 sin I, L, O ni U), que se convierte sin pérdida al identificador interno; la consulta SHALL aceptar también el UUID de las constancias anteriores. Los documentos SHALL identificar becas, donantes, programas, universidades, carreras y periodos con folios (`BECA-`, `DON-`, `PRG-`, `UNI-`, `CAR-`, `PER-`) y nunca con UUID; el folio de beca SHALL coincidir con el que imprime `MS-BEC`. Los CSV y el manifiesto conservan los UUID porque son datos para cruzar con los sistemas de origen; el manifiesto añade `codigoVerificacionLegible`.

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
