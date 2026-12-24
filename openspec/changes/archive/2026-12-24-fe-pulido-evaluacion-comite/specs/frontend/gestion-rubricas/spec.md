## REMOVED Requirements

### Requirement: Creación en Borrador y Consulta de Rúbrica de Evaluación (HU 7.1)
**Reason**: El requisito exige entrada de identificadores técnicos (UUID manual) y un directorio solo en memoria de sesión, lo que contradice el lenguaje ubicuo estricto y la búsqueda por nombre de esta fase.
**Migration**: Reemplazado por los requisitos "Creación de Rúbrica de Evaluación en Borrador con Selección por Nombre", "Consulta de Rúbrica de Evaluación por Referencia" y "Buscador de Rúbrica por Nombre o Referencia con Historial Local".

## ADDED Requirements

### Requirement: Creación de Rúbrica de Evaluación en Borrador con Selección por Nombre
El sistema SHALL permitir al usuario con permiso `rubricas:gestionar` crear una Rúbrica de Evaluación en estado Borrador mediante `POST /api/v1/rubricas` (con `programaBecaId`, `convocatoriaId` y `nombre` de hasta 200 caracteres), eligiendo Programa de Beca y Convocatoria por nombre o código en buscadores desplegables.

#### Scenario: Creación exitosa de una rúbrica en estado Borrador
- **GIVEN** un usuario autenticado con permiso `rubricas:gestionar` en `/rubricas` que elige un Programa de Beca y una Convocatoria escribiendo su nombre o código en el buscador desplegable y escribe un nombre válido
- **WHEN** confirma la creación de la rúbrica
- **THEN** el sistema envía `POST /api/proxy/postulaciones/api/v1/rubricas`
- **AND** al recibir `201 Created`, carga inmediatamente la rúbrica en estado **Borrador** en el editor principal y la registra en el historial local de rúbricas asociada al nombre de su Programa de Beca y de su Convocatoria.

#### Scenario: Degradación limpia a ingreso manual en lenguaje natural cuando faltan catálogos auxiliares
- **GIVEN** un usuario con permiso `rubricas:gestionar` cuyo token no incluye `programas:leer` ni `convocatorias:leer`, o cuyo catálogo auxiliar responde `403`, error de red o lista vacía
- **WHEN** abre el modal de creación o clonación
- **THEN** el sistema degrada sin mostrar errores bloqueantes, muestra un aviso breve no bloqueante y habilita de forma discreta un campo de **referencia** del Programa de Beca y de la Convocatoria, rotulado en español natural sin los términos `UUID` ni `GUID`
- **AND** mientras el catálogo devuelva opciones no se muestra ningún botón para ingresar identificadores manualmente.

#### Scenario: Intento de crear una rúbrica duplicada para el mismo programa y convocatoria
- **GIVEN** que ya existe una Rúbrica de Evaluación registrada para la misma combinación de Programa de Beca y Convocatoria
- **WHEN** el usuario intenta crear una nueva rúbrica para esa misma combinación y `ms-postulaciones` responde `409` con código `RUBRICA_DUPLICADA`
- **THEN** el modal de creación permanece abierto mostrando la alerta RFC 7807 e indica que puede abrir la rúbrica existente mediante el buscador **Buscar rúbrica por nombre o referencia**.

### Requirement: Consulta de Rúbrica de Evaluación por Referencia
El sistema SHALL permitir consultar una Rúbrica de Evaluación mediante `GET /api/v1/rubricas/{id}` a usuarios con `rubricas:gestionar` o `evaluaciones:calificar`, aceptando una referencia directa cuando la rúbrica no figure en el historial local.

#### Scenario: Consulta de rúbrica inexistente
- **GIVEN** un usuario autorizado en `/rubricas` que ingresa una referencia de rúbrica con formato válido que no está en su historial local
- **WHEN** solicita la carga y `ms-postulaciones` responde `404` con código `RUBRICA_NO_ENCONTRADA`
- **THEN** la interfaz muestra una alerta clara de recurso no encontrado y conserva el estado vacío o la rúbrica previa sin errores de renderizado.

#### Scenario: Entrada del historial local que ya no existe
- **GIVEN** una rúbrica del historial local que fue eliminada o ya no es accesible
- **WHEN** el usuario la elige en la lista desplegable y el servidor responde `404`
- **THEN** la interfaz informa que la rúbrica ya no está disponible y retira la entrada del historial local.

### Requirement: Buscador de Rúbrica por Nombre o Referencia con Historial Local
El sistema SHALL ofrecer en `/rubricas` el campo único **"Buscar rúbrica por nombre o referencia"** con lista desplegable en vivo respaldada por un historial local del navegador y SHALL aceptar una referencia directa cuando la rúbrica no figure en dicho historial.

#### Scenario: Sugerencias en vivo por nombre desde el historial local
- **GIVEN** un historial local con rúbricas creadas, clonadas o abiertas previamente en el mismo navegador
- **WHEN** el usuario enfoca el campo o escribe parte del nombre de la rúbrica, del Programa de Beca o de la Convocatoria
- **THEN** la lista desplegable muestra en vivo solo las coincidencias con su nombre, Programa de Beca y Convocatoria, y al elegir una carga la rúbrica mediante `GET /api/proxy/postulaciones/api/v1/rubricas/{id}`.

#### Scenario: Referencia directa de una rúbrica fuera del historial
- **GIVEN** una rúbrica existente que no figura en el historial local
- **WHEN** el usuario pega una referencia válida en el mismo campo y confirma la búsqueda
- **THEN** el sistema consulta la rúbrica por esa referencia, la muestra y la incorpora al historial local.

#### Scenario: Historial sin datos personales y con degradación segura
- **GIVEN** un navegador que bloquea el almacenamiento local o un historial con datos corruptos
- **WHEN** el usuario abre `/rubricas`
- **THEN** la pantalla opera sin errores con el historial vacío
- **AND** el historial persistido contiene únicamente referencia, nombre, nombre del Programa de Beca y nombre de la Convocatoria, sin datos personales ni tokens.

### Requirement: Selección de Programa de Beca y Convocatoria por Nombre o Código en Rúbricas
El sistema SHALL permitir elegir el Programa de Beca y la Convocatoria en la creación, clonación y filtros de rúbricas escribiendo su nombre o código en un buscador desplegable en vivo alimentado por los catálogos auxiliares existentes.

#### Scenario: Autocompletado por nombre o código
- **GIVEN** catálogos auxiliares de Programas de Beca y Convocatorias cargados correctamente
- **WHEN** el usuario enfoca el campo o escribe parte del nombre o del código
- **THEN** la lista muestra en vivo las opciones coincidentes con nombre y código legible y permite elegirlas con el ratón o con las teclas `ArrowUp`, `ArrowDown`, `Enter` y `Escape`
- **AND** la Convocatoria ofrecida se restringe al Programa de Beca elegido cuando este se haya seleccionado.

### Requirement: Lenguaje Ubicuo Estricto y Estados Legibles en Rúbricas
El sistema SHALL presentar en `/rubricas` y sus modales únicamente términos oficiales del dominio en español, con el eyebrow uniforme **"Evaluación y Comité"**, estados en español natural y sin códigos internos ni jerga técnica visibles.

#### Scenario: Eyebrows, títulos y estados sin códigos internos
- **GIVEN** cualquier estado de la pantalla de rúbricas, incluidos los modales de creación, criterio, publicación, clonación y eliminación
- **WHEN** se renderiza la interfaz
- **THEN** ningún texto visible contiene `RF-`, `HU `, `RN-`, `DEC-`, `UUID`, `GUID`, `DTO` ni estados en formato `UPPER_SNAKE`
- **AND** los estados se muestran como **Borrador**, **Publicada** y **Bloqueada**, y las identificaciones técnicas se presentan como "Referencia" acotada cuando no exista un nombre.

#### Scenario: Mensajes de validación en español natural
- **GIVEN** un formulario de rúbrica con una referencia o un campo obligatorio inválido
- **WHEN** el usuario intenta enviar
- **THEN** el mensaje de validación indica qué debe elegir o corregir (por ejemplo "Selecciona un Programa de Beca de la lista") sin mencionar identificadores técnicos.
