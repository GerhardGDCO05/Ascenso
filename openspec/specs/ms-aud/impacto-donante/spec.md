# ms-aud/impacto-donante Specification

## Purpose

Informar a cada donante del uso de su aporte con datos agregados y anonimizados, respetando el consentimiento de cada becario (`RF-33`, `HU-33A`, `RN-AUD-02`).

## Requirements

### Requirement: Reporte de impacto anonimizado

Un usuario con el permiso `reportes:leer_impacto_donante` SHALL obtener, para un donante y opcionalmente un periodo o un programa, los programas financiados, el número de becarios (activos y finalizados), la ejecución presupuestaria por moneda, la distribución por carrera, universidad y rango de ingreso, el promedio académico general y la fecha de corte. Las categorías con menos de tres becarios SHALL agruparse en `OTROS`, y el promedio SHALL omitirse si menos de tres becarios tienen notas.

#### Scenario: Donante con un programa financiado

- **GIVEN** un fondo del donante en un programa con tres becas, una finalizada, y desembolsos confirmados y revertidos
- **WHEN** la Fundación consulta el reporte del periodo
- **THEN** recibe tres becarios, dos activos, el aporte y lo desembolsado neto, y el promedio con el último resultado de cada beca

#### Scenario: Categoría pequeña

- **GIVEN** una carrera con un solo becario
- **WHEN** se genera el reporte
- **THEN** esa carrera no aparece por su nombre y su becario se cuenta en `OTROS`

#### Scenario: Usuario sin permiso

- **GIVEN** un becario sin `reportes:leer_impacto_donante`
- **WHEN** pide el reporte de un donante
- **THEN** el acceso es denegado con `403`

### Requirement: Datos individuales solo con consentimiento

El reporte SHALL incluir casos individuales únicamente de becas con un consentimiento vigente del becario para ese mismo donante, y nunca SHALL incluir el ingreso familiar exacto: solo el código de rango. `MS-AUD` SHALL rechazar un rango de ingreso que parezca un monto.

#### Scenario: Becario que autorizó al donante

- **GIVEN** un consentimiento vigente para el donante, uno revocado y otro para un donante distinto
- **WHEN** se genera el reporte del donante
- **THEN** solo aparece el caso del consentimiento vigente, con su rango de ingreso

#### Scenario: Rango con un monto

- **GIVEN** un `BECA_ACTIVADA` con `rangoIngresoFamiliar` igual a `1500.00`
- **WHEN** `MS-AUD` lo recibe
- **THEN** lo rechaza y pasa a la cola de error

### Requirement: Gestión del consentimiento por el becario

Un becario con el permiso `consentimiento:gestionar_propio` SHALL poder otorgar el consentimiento para una beca propia y un donante, ver sus consentimientos y revocarlos. No SHALL existir más de un consentimiento vigente por beca y donante, y un consentimiento no SHALL borrarse ni reactivarse, tampoco directamente en la base de datos.

#### Scenario: Beca propia

- **GIVEN** un becario con una beca en su historial
- **WHEN** otorga el consentimiento para esa beca y un donante
- **THEN** recibe `201` y el consentimiento queda vigente

#### Scenario: Beca ajena

- **GIVEN** una beca que no está en el historial del becario
- **WHEN** intenta otorgar el consentimiento
- **THEN** recibe `403` con el código `CONSENTIMIENTO_AJENO`

#### Scenario: Revocación repetida

- **GIVEN** un consentimiento vigente del becario
- **WHEN** lo revoca dos veces
- **THEN** la primera responde `204` y la segunda `409`

#### Scenario: Intento de reactivar en la base

- **GIVEN** un consentimiento revocado
- **WHEN** se ejecuta un `UPDATE` o un `DELETE` directo sobre la fila
- **THEN** PostgreSQL rechaza la operación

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

`MS-AUD` SHALL registrar cada exportación con su código de verificación, la huella SHA-256 del archivo, el formato, los filtros, la fecha de corte y el usuario que la generó. La respuesta SHALL incluir el código y la huella en las cabeceras `X-Codigo-Verificacion` y `X-Hash-Sha256`, y la constancia SHALL poder consultarse por su código. La constancia no SHALL poder modificarse. El código SHALL mostrarse con el formato legible `VER-XXXXXX-XXXXX-XXXXX-XXXXX-XXXXX` (base 32 sin I, L, O ni U), que se convierte sin pérdida al identificador interno; la consulta SHALL aceptar también el UUID de las constancias anteriores. Los documentos SHALL identificar becas, donantes, programas, universidades, carreras y periodos con folios (`BECA-`, `DON-`, `PRG-`, `UNI-`, `CAR-`, `PER-`) y nunca con UUID; el folio de beca SHALL coincidir con el que imprime `MS-BEC`.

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
