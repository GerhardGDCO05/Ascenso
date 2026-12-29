## ADDED Requirements

### Requirement: Selección de personas del comité
El portal SHALL mostrar nombres y enviar a MS-POS únicamente el sujeto de una cuenta seleccionada para identificar a la persona.

#### Scenario: Jefatura propia
- **WHEN** el coordinador pulsa Usar mi usuario actual
- **THEN** se muestra su nombre o una etiqueta personal aunque el directorio esté caído

#### Scenario: Incorporación de evaluador
- **WHEN** el coordinador busca por nombre, usuario, correo o cédula registrada
- **THEN** puede elegir una cuenta habilitada del programa sin escribir un UUID ni obtener el documento

#### Scenario: Consulta sin autorización
- **WHEN** falta permiso, segundo factor o alcance
- **THEN** MS-PLT deniega la consulta sin revelar personas
