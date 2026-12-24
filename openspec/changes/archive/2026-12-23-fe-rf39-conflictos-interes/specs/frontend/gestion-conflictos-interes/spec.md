# gestion-conflictos-interes Specification

## Purpose

Definir el comportamiento del módulo de Declaración y Gestión de Conflictos de Interés en `/conflictos-interes` y sus diálogos reutilizables del portal web Ascenso (`RF-39`: HU 39.1 y HU 39.2), conectados 1:1 con `ConflictosInteresController` de `ms-postulaciones` mediante el proxy BFF `"postulaciones"` y protegidos con autenticación OIDC y autorización PBAC estricta (`evaluaciones:calificar`, `comites:gestionar` y `conflictos_interes:gestionar`), preservando confidencialidad sin PII del postulante ni dirección IP de origen y aplicando lenguaje ubicuo en español natural.

## ADDED Requirements

### Requirement: Ruta Protegida, Navegación PBAC y Resolución Dinámica de Entrada a Conflictos de Interés (RF-39)

El sistema SHALL proteger `/conflictos-interes` por sesión autenticada, mostrar la pestaña **Conflictos de Interés** con `conflictos_interes:gestionar` o `comites:gestionar`, integrar la ruta en la barra superior con prioridad `/rubricas` → `/comites` → `/evaluaciones` → `/conflictos-interes`, y mostrar un aviso neutro sin llamadas a `ms-postulaciones` si faltan ambos permisos.

#### Scenario: Usuario con permiso exclusivo de gestión de conflictos accede desde la barra superior

- **GIVEN** un usuario autenticado cuyo arreglo de permisos incluye `conflictos_interes:gestionar` y no incluye `rubricas:gestionar`, `comites:gestionar`, `asignaciones:autorizar_excepcion` ni `evaluaciones:calificar`
- **WHEN** visualiza la barra superior del portal y selecciona **Evaluación y Comité**
- **THEN** el enlace de **Evaluación y Comité** resuelve directamente a `/conflictos-interes` y marca dicho ítem como activo
- **AND** la pantalla muestra la pestaña **Conflictos de Interés** activa en la sub-navegación, habilita el bloque de **Bandeja de Alertas y Delegación** y mantiene oculto el bloque de **Declaración de Coordinador**.

#### Scenario: Usuario con permiso de gestión de comités sin permiso de bandeja accede a Conflictos de Interés

- **GIVEN** un usuario autenticado cuyo arreglo de permisos incluye `comites:gestionar` y no incluye `conflictos_interes:gestionar`
- **WHEN** navega a `/conflictos-interes` desde la sub-navegación de **Evaluación y Comité**
- **THEN** la pantalla habilita el bloque de **Declaración de Coordinador** y mantiene oculto el bloque de **Bandeja de Alertas y Delegación** sin invocar `GET /api/v1/conflictos-interes`.

#### Scenario: Usuario autenticado sin permisos de conflictos ni comités intenta acceder a la pantalla

- **GIVEN** un usuario autenticado cuyo arreglo de permisos no incluye `conflictos_interes:gestionar` ni `comites:gestionar`
- **WHEN** solicita `/conflictos-interes`
- **THEN** el sistema muestra un aviso informativo neutro en español sin códigos internos, jerga técnica ni nombres de roles fijos
- **AND** omite cualquier consulta no autorizada a `ms-postulaciones`.

#### Scenario: Usuario no autenticado intenta acceder a Conflictos de Interés

- **GIVEN** un visitante sin sesión válida o con token de refresco expirado
- **WHEN** solicita `/conflictos-interes`
- **THEN** el middleware redirige a `/login` preservando `/conflictos-interes` (y sus parámetros de consulta si existen) como destino de retorno.

### Requirement: Declaración Irreversible de Conflicto de Interés de Coordinador en Conflictos de Interés (HU 39.2)

El sistema SHALL habilitar en `/conflictos-interes`, con permiso `comites:gestionar`, el bloque **Declaración de Coordinador** con modal reutilizable de declaración irreversible, sugerencias *best-effort* desde historial local, validación de identificador y motivo (`10..1000` caracteres tras `trim`), y envío a `POST /api/v1/postulaciones/{postulacionId}/conflictos-interes` con `rolDeclarante: "COORDINADOR"`.

#### Scenario: Declaración exitosa de conflicto de interés de coordinador seleccionando una postulación reciente

- **GIVEN** un usuario autenticado con permiso `comites:gestionar` en `/conflictos-interes` con postulaciones consultadas previamente en el historial local (`ascenso.evaluaciones.supervision.historial.v1`)
- **WHEN** pulsa **Declarar conflicto de interés**, selecciona un chip del historial reciente (o ingresa un identificador válido en el campo **Identificador de postulación**), redacta un motivo justificado de entre `10` y `1000` caracteres tras recortar espacios y confirma la advertencia de irreversibilidad
- **THEN** el sistema envía `POST /api/proxy/postulaciones/api/v1/postulaciones/{postulacionId}/conflictos-interes` con `{ motivoJustificado, rolDeclarante: "COORDINADOR" }` sin enviar dirección IP ni PII del postulante
- **AND** al recibir `201 Created`, cierra el modal, informa el registro irreversible del conflicto en estado pendiente de delegación y actualiza la bandeja de alertas e indicadores si el usuario también posee `conflictos_interes:gestionar`.

#### Scenario: Validación cliente de identificador y motivo sin jerga técnica

- **GIVEN** el modal de declaración de conflicto de interés abierto desde el bloque de Coordinador
- **WHEN** el usuario intenta enviar un identificador con formato inválido o un motivo justificado con menos de `10` o más de `1000` caracteres tras recortar espacios
- **THEN** el sistema impide el envío y muestra mensajes de validación claros en español natural sin utilizar los términos `UUID` ni `GUID` ni códigos internos.

#### Scenario: Degradación segura si el historial local no existe o no está disponible

- **GIVEN** un usuario con `comites:gestionar` cuyo navegador no tiene historial previo o bloquea el acceso a `localStorage`
- **WHEN** abre el modal **Declarar conflicto de interés**
- **THEN** el modal opera normalmente sin errores mostrando el campo manual **Identificador de postulación**.

### Requirement: Bandeja Global de Alertas, Indicadores Resilientes, Filtros y Detalle Sin PII (HU 39.1 y HU 39.2)

El sistema SHALL mostrar a usuarios con permiso `conflictos_interes:gestionar` cuatro indicadores resumen globales (`REEMPLAZO_PENDIENTE`, `DELEGACION_PENDIENTE`, `REEMPLAZADO`, `DELEGADO`) consultados en paralelo con `tamano=1` y tolerancia a fallos individuales, filtros por convocatoria (*best-effort*) y por estado de seguimiento, una tabla paginada consultada mediante `GET /api/v1/conflictos-interes` y un panel de detalle completo del conflicto sin exponer PII del postulante ni `ipOrigen`.

#### Scenario: Carga inicial de indicadores globales resilientes y tabla paginada de alertas

- **GIVEN** un usuario autenticado con permiso `conflictos_interes:gestionar` que accede a `/conflictos-interes`
- **WHEN** se inicializa el bloque de Bandeja de Alertas y Delegación
- **THEN** el sistema consulta en paralelo los cuatro totales globales mediante `GET /api/proxy/postulaciones/api/v1/conflictos-interes?estadoSeguimiento=<estado>&pagina=1&tamano=1` y la página activa de la bandeja mediante `GET /api/proxy/postulaciones/api/v1/conflictos-interes?pagina=1&tamano=...`
- **AND** renderiza las cuatro tarjetas resumen, la tabla paginada con referencia acotada de postulación, convocatoria (resuelta *best-effort* o referencia acotada), declarante, estado de seguimiento y resolución, sin mostrar nombre ni datos personales del postulante ni dirección IP de origen.

#### Scenario: Tolerancia a fallo individual en uno de los indicadores globales

- **GIVEN** la carga paralela de los cuatro indicadores globales de conflictos de interés
- **WHEN** una de las cuatro consultas con `tamano=1` falla mientras las demás consultas y la tabla principal responden correctamente
- **THEN** la tarjeta del indicador fallido muestra `—` sin interrumpir los otros tres indicadores ni bloquear la visualización y paginación de la tabla de alertas.

#### Scenario: Filtrado por convocatoria y estado de seguimiento con reinicio de paginación y detalle de conflicto

- **GIVEN** la bandeja de alertas con múltiples conflictos registrados en distintas convocatorias y estados
- **WHEN** el usuario selecciona una convocatoria o un estado de seguimiento específico, o abre el detalle de una fila
- **THEN** al cambiar cualquier filtro el sistema reinicia la consulta a la página `1` invocando `GET /api/v1/conflictos-interes` con los filtros activos y muestra estado de carga o estado vacío cuando no haya resultados
- **AND** al seleccionar ver detalle de una fila, abre el panel de detalle con el motivo justificado completo, fechas, marca de irreversibilidad, referencias de reemplazo o Autoridad Delegada y cero PII del postulante ni `ipOrigen`.

### Requirement: Asignación de Autoridad Delegada con Catálogo Auxiliar y Respaldo Manual (HU 39.2)

El sistema SHALL habilitar **Asignar delegación** solo en conflictos `DELEGACION_PENDIENTE` con permiso `conflictos_interes:gestionar`, mediante un modal con selector de `tipoDelegado`, carga *best-effort* desde `ms-plt` excluyendo al declarante, respaldo manual validado en cliente, advertencia de autodelegación (`CONFLICTO_INTERES_DECISOR`) y envío a `POST /api/v1/postulaciones/{postulacionId}/conflictos-interes/{conflictoId}/delegacion`.

#### Scenario: Visibilidad exclusiva de la acción Asignar delegación según estado de seguimiento

- **GIVEN** la bandeja de alertas mostrando conflictos en estados `REEMPLAZO_PENDIENTE`, `DELEGACION_PENDIENTE`, `REEMPLAZADO` y `DELEGADO`
- **WHEN** se renderizan las acciones de cada fila y del panel de detalle
- **THEN** el botón **Asignar delegación** aparece exclusivamente en conflictos cuyo estado de seguimiento es `DELEGACION_PENDIENTE` y permanece oculto en todos los demás estados.

#### Scenario: Asignación exitosa de Autoridad Delegada usando el catálogo de usuarios internos

- **GIVEN** un conflicto en estado `DELEGACION_PENDIENTE` y un usuario autenticado con `conflictos_interes:gestionar` distinto de `usuarioDeclaranteId`
- **WHEN** abre **Asignar delegación**, selecciona el tipo de delegado (`COORDINADOR` o `DIRECCION`), elige un candidato activo cargado desde `ms-plt` (lista que excluye a `usuarioDeclaranteId`) y confirma la delegación
- **THEN** el sistema envía `POST /api/proxy/postulaciones/api/v1/postulaciones/{postulacionId}/conflictos-interes/{conflictoId}/delegacion` con `{ usuarioDelegadoId, tipoDelegado }`
- **AND** al recibir `200 OK`, cierra el modal, informa que la Autoridad Delegada fue asignada y refresca la bandeja y los indicadores globales reflejando el estado `DELEGADO`.

#### Scenario: Degradación limpia a ingreso manual cuando ms-plt falla o el usuario carece de permiso

- **GIVEN** el modal **Asignar delegación** abierto para un conflicto en `DELEGACION_PENDIENTE`
- **WHEN** la consulta auxiliar a `ms-plt` falla (`403`, `503` o error de red) o no devuelve candidatos elegibles
- **THEN** el modal muestra un aviso breve informativo no bloqueante y habilita automáticamente el campo manual **Identificador del usuario delegado** con validación de formato en cliente (sin usar los términos `UUID` ni `GUID`) permitiendo completar la delegación sin bloqueos.

#### Scenario: Advertencia explícita cuando el usuario autenticado es el declarante del conflicto

- **GIVEN** un usuario autenticado con permiso `conflictos_interes:gestionar` cuyo identificador de sesión coincide con `conflicto.usuarioDeclaranteId`
- **WHEN** abre el modal **Asignar delegación** sobre dicho conflicto
- **THEN** el sistema muestra una advertencia clara en español indicando que no puede autodelegar ni designar reemplazo sobre una postulación en la que declaró conflicto de interés, evitando o informando el rechazo de negocio correspondiente (`CONFLICTO_INTERES_DECISOR`).

### Requirement: Manejo Explícito de Errores RFC 7807, Preservación de Formularios y Lenguaje Ubicuo Estricto

El sistema SHALL traducir explícitamente todos los códigos de error RFC 7807 de registro y delegación de conflictos de interés a mensajes claros en español natural, mantener abiertos los modales preservando el contenido ingresado ante cualquier respuesta de error, y excluir de toda la interfaz visible códigos internos, jerga técnica cruda y nombres de roles fijos.

#### Scenario: Mapeo claro de errores de negocio en registro y delegación sin perder datos escritos

- **GIVEN** el modal de declaración de conflicto o el modal de asignación de delegación abiertos con datos ingresados por el usuario
- **WHEN** `ms-postulaciones` responde con cualquiera de los códigos de error de registro (`ROL_DECLARANTE_NO_AUTORIZADO`, `ROL_DECLARANTE_REQUERIDO`, `EVALUADOR_SIN_ASIGNACION_VIGENTE`, `POSTULACION_SIN_CONTEXTO_EVALUACION`, `CONFLICTO_INTERES_YA_DECLARADO`, `CONSOLIDACION_CERRADA`, `CONFLICTO_CONCURRENCIA`, `VALIDACION_FALLIDA`) o de delegación (`CONFLICTO_INTERES_NO_ENCONTRADO`, `DELEGACION_YA_ASIGNADA`, `CONFLICTO_NO_REQUIERE_DELEGACION`, `DELEGADO_INVALIDO`, `CONFLICTO_INTERES_DECISOR`, `PERMISO_DENEGADO`)
- **THEN** el modal permanece abierto preservando íntegramente lo escrito y seleccionado por el usuario
- **AND** muestra una alerta clara en español natural correspondiente al código recibido, ocultando metadatos técnicos crudos (sin códigos HTTP, sin nombres de códigos internos y sin mencionar `UUID`, `GUID`, `DTO`, `payload`, `null` ni nombres de roles fijos).
