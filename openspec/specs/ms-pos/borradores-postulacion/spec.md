# ms-pos/borradores-postulacion Specification

## Purpose

Definir el inicio y retomado idempotente de borradores de postulación (`BorradorPostulacion`) en `MS-POS`, validando prerrequisitos de perfil completo, vigencia síncrona de la convocatoria en `MS-PRG`, regla de no doble beneficio (`DEC-05`) contra `MS-PRG` y `MS-BEC`, unicidad concurrente en PostgreSQL y aislamiento en la consulta de borradores propios.

## Requirements

### Requirement: Inicio o retomado de borrador de postulación

El sistema `MS-POS` SHALL exponer `POST /api/v1/borradores-postulacion` para usuarios autenticados, creando un `BorradorPostulacion` en estado `EN_PROGRESO` cuando el postulante cumple todas las validaciones y no tiene borrador previo en esa convocatoria (`201 Created`), o retomando el borrador `EN_PROGRESO` existente (`200 OK`) sin crear duplicados.

#### Scenario: Creación exitosa de un nuevo borrador

- **GIVEN** un postulante autenticado con perfil `COMPLETO`, una convocatoria `PUBLICADA` dentro de su ventana vigente y sin conflictos de doble beneficio ni postulación previa
- **WHEN** envía `POST /api/v1/borradores-postulacion` con el `convocatoriaId`
- **THEN** el sistema crea el `BorradorPostulacion` en estado `EN_PROGRESO`, responde `201 Created` e incluye los documentos requeridos de la convocatoria para continuar hacia la carga de soporte.

#### Scenario: Retomado idempotente de un borrador existente

- **GIVEN** un postulante autenticado que ya posee un `BorradorPostulacion` en estado `EN_PROGRESO` para una convocatoria vigente
- **WHEN** vuelve a enviar `POST /api/v1/borradores-postulacion` para esa misma convocatoria
- **THEN** el sistema responde `200 OK` devolviendo el mismo borrador existente sin crear un segundo registro.

#### Scenario: Rechazo cuando la postulación ya fue enviada

- **GIVEN** un postulante autenticado cuyo borrador para la convocatoria ya se encuentra en estado `ENVIADO`
- **WHEN** intenta ejecutar `POST /api/v1/borradores-postulacion` para la misma convocatoria
- **THEN** el sistema responde `409 Conflict` con `codigo = POSTULACION_DUPLICADA` y no crea otro borrador.

### Requirement: Validación de perfil completo del postulante

El sistema `MS-POS` SHALL bloquear el inicio de un borrador si el usuario autenticado no tiene perfil registrado o si su `Postulante` está en estado `INCOMPLETO`, respondiendo `422 Unprocessable Entity` con `codigo = PERFIL_INCOMPLETO` e indicando la sección que debe completar antes de aplicar.

#### Scenario: Rechazo por usuario sin perfil registrado

- **GIVEN** un usuario autenticado que todavía no ha registrado su perfil de postulante
- **WHEN** intenta iniciar un borrador en una convocatoria
- **THEN** el sistema responde `422 Unprocessable Entity` con `codigo = PERFIL_INCOMPLETO` indicando que debe completar el registro de datos personales y académicos.

#### Scenario: Rechazo por perfil en estado incompleto

- **GIVEN** un postulante autenticado con `estadoPerfil = INCOMPLETO`
- **WHEN** intenta iniciar un borrador en una convocatoria
- **THEN** el sistema responde `422 Unprocessable Entity` con `codigo = PERFIL_INCOMPLETO` indicando que debe completar su perfil socioeconómico y grupo familiar.

### Requirement: Validación síncrona de vigencia de la convocatoria

El sistema `MS-POS` SHALL validar en tiempo real contra `MS-PRG` y el reloj del servidor que la convocatoria esté `PUBLICADA` y que el instante actual se encuentre entre `fechaApertura` y `fechaCierre` (inclusive), rechazando convocatorias inexistentes/no publicadas con `404` y convocatorias cerradas o fuera de ventana con `422 CONVOCATORIA_CERRADA`.

#### Scenario: Rechazo por convocatoria cerrada o vencida

- **GIVEN** una convocatoria en estado `CERRADA` o cuya `fechaCierre` (23:59:59 UTC-4) ya fue superada por el reloj del servidor
- **WHEN** un postulante intenta iniciar o retomar un borrador en esa convocatoria
- **THEN** el sistema responde `422 Unprocessable Entity` con `codigo = CONVOCATORIA_CERRADA` y no crea el borrador.

#### Scenario: Rechazo por convocatoria inexistente o en borrador

- **GIVEN** una convocatoria inexistente o en estado `BORRADOR` o `CANCELADA` en `MS-PRG`
- **WHEN** un postulante intenta iniciar un borrador
- **THEN** el sistema responde `404 Not Found` con `codigo = CONVOCATORIA_NO_ENCONTRADA`.

### Requirement: Validación de regla de no doble beneficio

El sistema `MS-POS` SHALL consultar la política del programa en `MS-PRG` y las becas activas del postulante en `MS-BEC` de forma *fail-closed*, bloqueando el inicio del borrador con `422 Unprocessable Entity` (`codigo = DOBLE_BENEFICIO`) si el postulante ya posee una beca `ACTIVA` de cobertura `TOTAL` al aplicar a otro programa `TOTAL`, o si posee una beca `ACTIVA` en el mismo periodo académico sin acumulación permitida en ambos programas.

#### Scenario: Rechazo por doble beca de cobertura total

- **GIVEN** un postulante con una beca `ACTIVA` de modalidad `TOTAL` en `MS-BEC` y una convocatoria cuyo programa es de modalidad `TOTAL`
- **WHEN** intenta iniciar un borrador de postulación
- **THEN** el sistema responde `422 Unprocessable Entity` con `codigo = DOBLE_BENEFICIO` indicando el conflicto de cobertura total.

#### Scenario: Rechazo por beca activa en el mismo periodo sin acumulación

- **GIVEN** un postulante con una beca `ACTIVA` en el mismo `periodoAcademicoId` de la convocatoria donde el programa actual o el destino tiene `permiteAcumulacion = false`
- **WHEN** intenta iniciar un borrador de postulación
- **THEN** el sistema responde `422 Unprocessable Entity` con `codigo = DOBLE_BENEFICIO` indicando que no se permite acumulación en el periodo.

#### Scenario: Aceptación cuando ambos programas permiten acumulación

- **GIVEN** un postulante con una beca `ACTIVA` de modalidad `PARCIAL` con `permiteAcumulacion = true` en el mismo periodo y una convocatoria de modalidad `PARCIAL` con `permiteAcumulacion = true`
- **WHEN** intenta iniciar un borrador de postulación
- **THEN** el sistema permite crear el borrador y responde `201 Created`.

#### Scenario: Falla cerrada ante indisponibilidad de MS-BEC o MS-PRG

- **GIVEN** que `MS-BEC` o `MS-PRG` no responde, excede el timeout o devuelve un error inesperado
- **WHEN** el postulante intenta iniciar un borrador
- **THEN** el sistema responde `503 Service Unavailable` con `codigo = DEPENDENCIA_NO_DISPONIBLE` y no persiste ningún borrador.

### Requirement: Unicidad concurrente en base de datos

El sistema `MS-POS` SHALL garantizar mediante una restricción única compuesta `(postulante_id, convocatoria_id)` en `postulaciones.borradores_postulacion` que dos solicitudes concurrentes del mismo postulante para la misma convocatoria nunca generen borradores duplicados.

#### Scenario: Resiliencia ante doble clic concurrente

- **GIVEN** dos solicitudes simultáneas de `POST /api/v1/borradores-postulacion` del mismo postulante para la misma convocatoria
- **WHEN** PostgreSQL rechaza la segunda inserción por violación de la restricción única `(postulante_id, convocatoria_id)`
- **THEN** la base de datos impide el duplicado y la aplicación resuelve devolviendo el borrador `EN_PROGRESO` existente (`200 OK`) o `409 POSTULACION_DUPLICADA` si ya fue enviado.

### Requirement: Consulta de borradores propios del postulante

El sistema `MS-POS` SHALL exponer `GET /api/v1/borradores-postulacion/mios` y `GET /api/v1/borradores-postulacion/{borradorId}` para que el postulante autenticado consulte exclusivamente sus propios borradores, respondiendo `404 BORRADOR_NO_ENCONTRADO` si el borrador no existe o pertenece a otro postulante.

#### Scenario: Listado de borradores propios

- **GIVEN** un postulante autenticado con borradores registrados
- **WHEN** consulta `GET /api/v1/borradores-postulacion/mios`
- **THEN** el sistema responde `200 OK` únicamente con los borradores asociados a su `postulanteId`.

#### Scenario: Aislamiento de borrador ajeno

- **GIVEN** un borrador perteneciente a otro postulante
- **WHEN** el usuario autenticado consulta `GET /api/v1/borradores-postulacion/{borradorId}`
- **THEN** el sistema responde `404 Not Found` con `codigo = BORRADOR_NO_ENCONTRADO`.
