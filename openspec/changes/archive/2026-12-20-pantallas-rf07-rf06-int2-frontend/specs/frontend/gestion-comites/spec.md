# frontend/gestion-comites Specification (Delta)

## Purpose

Definir el comportamiento de la pantalla de gestión de Comités Evaluadores, carga de evaluadores, asignaciones de evaluación y Excepción de Evaluador Único en `/comites` del portal web Ascenso (`RF-06`: HU 6.1, HU 6.2 y HU 6.3), conectada a `ms-postulaciones` a través del proxy BFF `"postulaciones"` y protegida mediante autenticación OIDC y autorización RBAC por rol.

## ADDED Requirements

### Requirement: Ruta Protegida, Sub-navegación y Control de Acceso RBAC en Comités y Asignaciones (RF-06)
El sistema SHALL proteger la ruta `/comites` exigiendo sesión autenticada, integrarla en la sub-navegación horizontal compartida de **Evaluación y Comité** junto a `/rubricas`, habilitar la conformación de comités, gestión de miembros, consulta de carga y asignación de evaluadores para el rol `COORDINADOR_PROGRAMA`, y restringir en interfaz el flujo de autorización de **Excepción de Evaluador Único** exclusivamente al rol `DIRECCION`.

#### Scenario: Acceso independiente de un usuario con rol DIRECCION
- **GIVEN** un usuario autenticado cuyo token incluye el rol `DIRECCION` (sin rol `COORDINADOR_PROGRAMA`) que navega a `/comites`
- **WHEN** accede a la pantalla
- **THEN** la interfaz oculta las acciones exclusivas de `COORDINADOR_PROGRAMA` y habilita directamente el panel independiente de **Excepción de Evaluador Único** por identificador de postulación
- **AND** evita bloquear la vista si las consultas exclusivas de coordinador no son invocadas o devuelven `403 PERMISO_DENEGADO`.

#### Scenario: Usuario sin roles habilitados para comités o excepciones
- **GIVEN** un usuario autenticado que no posee ni `COORDINADOR_PROGRAMA` ni `DIRECCION`
- **WHEN** visita `/comites`
- **THEN** el sistema presenta un aviso informativo claro indicando los roles requeridos sin disparar mutaciones no autorizadas.

### Requirement: Conformación, Consulta y Gestión de Miembros del Comité Evaluador (HU 6.1)
El sistema SHALL permitir al `COORDINADOR_PROGRAMA` crear un Comité Evaluador con su Jefatura (`POST /api/v1/comites-evaluadores`), consultarlo por programa y convocatoria (`GET .../programas/{programaBecaId}/convocatorias/{convocatoriaId}`) o por ID (`GET .../{id}`), agregar miembros `INTERNO`/`EXTERNO` (`POST .../{id}/miembros`) y desvincular miembros (`DELETE .../{id}/miembros/{miembroId}`).

#### Scenario: Creación y consulta de un Comité Evaluador por programa y convocatoria
- **GIVEN** un `COORDINADOR_PROGRAMA` en `/comites` que selecciona un Programa de Beca y una Convocatoria (o ingresa sus UUIDs válidos)
- **WHEN** consulta el comité o, al recibir `404 COMITE_NO_ENCONTRADO`, completa el modal de conformación con nombre del comité y `jefaturaUsuarioId`
- **THEN** el sistema invoca `GET /api/proxy/postulaciones/api/v1/comites-evaluadores/programas/{programaBecaId}/convocatorias/{convocatoriaId}` o `POST /api/proxy/postulaciones/api/v1/comites-evaluadores`
- **AND** muestra la ficha del comité con su versión, fecha de conformación, Jefatura y tabla de miembros activos e inactivos.

#### Scenario: Incorporación y desvinculación de miembros del comité
- **GIVEN** un Comité Evaluador activo cargado en `/comites`
- **WHEN** el coordinador agrega un nuevo evaluador seleccionando tipo `INTERNO` o `EXTERNO` (`POST .../miembros`) o confirma la desvinculación de un miembro evaluador (`DELETE .../miembros/{miembroId}`)
- **THEN** la tabla de miembros y los contadores se refrescan con el `ComiteEvaluadorDto` actualizado, mostrando la `fechaDesvinculacion` y estado inactivo del miembro desvinculado
- **AND** si el backend responde `409 MIEMBRO_COMITE_DUPLICADO` o `422 JEFATURA_NO_DESVINCULABLE`, la interfaz exhibe la alerta RFC 7807 sin cerrar el diálogo ni perder datos.

### Requirement: Consulta de Carga de Evaluadores y Asignación a Postulaciones en Evaluación (HU 6.2)
El sistema SHALL mostrar la carga abierta de evaluadores del comité (`GET /api/v1/asignaciones-evaluacion/comites/{comiteId}/carga`), consultar asignaciones por postulación (`GET .../postulaciones/{postulacionId}`) y asignar evaluadores (`POST /api/v1/asignaciones-evaluacion`) en modo manual o automático balanceado con `fechaLimiteEvaluacion` obligatoria.

#### Scenario: Visualización de carga y asignación exitosa de evaluadores
- **GIVEN** un Comité Evaluador cargado con su tabla de carga (`asignacionesAbiertas`) desde `GET .../comites/{comiteId}/carga` y un `postulacionId` válido en estado `EN_EVALUACION`
- **WHEN** el coordinador elige el modo de asignación (manual con `usuariosEvaluadoresIds` o automático balanceado con `cantidadEvaluadores`), define `fechaLimiteEvaluacion` y envía el formulario
- **THEN** el sistema envía `POST /api/proxy/postulaciones/api/v1/asignaciones-evaluacion` sin combinar ambos modos en el mismo payload
- **AND** al recibir `201 Created`, muestra las asignaciones creadas, agrega la postulación al historial reciente en memoria y refresca automáticamente la carga de evaluadores del comité.

#### Scenario: Manejo de postulación fuera de estado EN_EVALUACION y conflictos de dominio
- **GIVEN** un coordinador intentando asignar evaluadores a una postulación en `/comites`
- **WHEN** `ms-postulaciones` responde `409` (`POSTULACION_NO_EN_EVALUACION`, `ASIGNACION_DUPLICADA`), `404` (`POSTULACION_NO_ENCONTRADA`) o `422` (`EVALUACIONES_INSUFICIENTES`, `EVALUADOR_CON_CONFLICTO_INTERES`, `EVALUADOR_NO_MIEMBRO_ACTIVO`, `ASIGNACION_INVALIDA`)
- **THEN** el sistema mantiene los datos ingresados en el formulario y muestra el mensaje y código de error exacto mediante una alerta RFC 7807 clara.

### Requirement: Autorización y Verificación de Excepción de Evaluador Único (HU 6.3)
El sistema SHALL habilitar exclusivamente para usuarios con rol `DIRECCION` el registro de una **Excepción de Evaluador Único** sobre una postulación mediante `POST /api/v1/asignaciones-evaluacion/postulaciones/{postulacionId}/excepcion-evaluador-unico` exigiendo una justificación obligatoria entre 10 y 1000 caracteres, y mostrar al `COORDINADOR_PROGRAMA` el estado vigente de dicha excepción (`GET .../excepcion-evaluador-unico`) para habilitar la asignación de 1 solo evaluador.

#### Scenario: Autorización exitosa de Excepción de Evaluador Único por DIRECCION
- **GIVEN** un usuario autenticado con rol `DIRECCION` en el panel de **Excepción de Evaluador Único** de `/comites`
- **WHEN** ingresa un `postulacionId` válido, redacta una justificación de al menos 10 caracteres y confirma la autorización
- **THEN** el sistema envía `POST /api/proxy/postulaciones/api/v1/asignaciones-evaluacion/postulaciones/{postulacionId}/excepcion-evaluador-unico`
- **AND** al recibir `201 Created`, muestra el comprobante de la excepción autorizada (`id`, `usuarioAutorizadorId`, `fechaAutorizacion`, `justificacion`) indicando que la postulación queda habilitada para asignación de 1 evaluador.

#### Scenario: Validación de justificación y errores de dominio al autorizar excepción
- **GIVEN** un usuario con rol `DIRECCION` intentando autorizar una Excepción de Evaluador Único
- **WHEN** intenta enviar una justificación vacía o menor a 10 caracteres, o `ms-postulaciones` responde `400` (`JUSTIFICACION_REQUERIDA`), `403` (`CONFLICTO_INTERES_DECISOR`), `404` (`POSTULACION_NO_ENCONTRADA`), `409` (`POSTULACION_NO_EN_EVALUACION`, `EXCEPCION_YA_AUTORIZADA`) o `422` (`EXCEPCION_NO_APLICABLE`)
- **THEN** la interfaz previene el envío inválido en cliente o muestra la alerta RFC 7807 correspondiente sin cerrar el formulario ni perder la justificación redactada.

#### Scenario: Visualización de excepción autorizada habilitando asignación de 1 evaluador
- **GIVEN** un `COORDINADOR_PROGRAMA` que consulta una postulación en `/comites`
- **WHEN** `GET /api/proxy/postulaciones/api/v1/asignaciones-evaluacion/postulaciones/{postulacionId}/excepcion-evaluador-unico` retorna `200 OK`
- **THEN** la interfaz muestra un badge y resumen de **Excepción de Evaluador Único autorizada** y permite enviar el formulario de asignación con `1` solo evaluador (en lugar de exigir el mínimo estándar de `2`).
