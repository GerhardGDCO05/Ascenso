## ADDED Requirements

### Requirement: Vista dedicada de Mis Becas para el Portal del Postulante (`/mis-becas`)
El sistema MUST exponer la ruta `/mis-becas` para usuarios con rol `POSTULANTE` o `BECARIO`, replicando el estilo visual limpio de `/mis-postulaciones` (cabecera **Mis Becas**, tarjetas propias y estado vacío limpio), sin KPIs globales, sin columna `BENEFICIARIO`, sin etiqueta `Gestión de becas` y sin botón `← Volver al panel de becas`.

#### Scenario: Becario consulta sus becas otorgadas e historial propio en `/mis-becas`
- **WHEN** un usuario autenticado con rol `BECARIO` (o con permiso `historial:leer_propio`) accede a `/mis-becas`
- **THEN** el sistema consulta `GET /api/v1/historial/mi-historial` para identificar sus becas propias y enriquece cada una mediante `GET /api/v1/becas/{becaId}` y `GET /api/v1/programas`
- **AND** muestra una tarjeta por beca con código, estado, programa, período vigente, avance, cobertura/montos, estado del compromiso y su línea de tiempo propia, sin redirigir a `/becas/*`.

#### Scenario: Postulante sin becas otorgadas accede a `/mis-becas`
- **WHEN** un usuario autenticado con rol `POSTULANTE` (sin permiso `historial:leer_propio`) accede a `/mis-becas`
- **THEN** el sistema no invoca endpoints administrativos ni `GET /api/v1/historial/mi-historial`, evitando banners de error `403`
- **AND** muestra un estado vacío limpio indicando que aún no tiene becas otorgadas, con acceso a `/convocatorias-abiertas`, `/mis-ofertas` y consulta opcional por identificador de beca si dispone de uno.

#### Scenario: Becario ejecuta sus acciones propias desde `/mis-becas` sin entrar a `/becas/*`
- **WHEN** un `BECARIO` selecciona desde su beca propia **Cargar compromiso**, **Solicitar renovación**, **Solicitar pausa** o **Registrar reporte académico**
- **THEN** el sistema abre el modal correspondiente dentro de `/mis-becas`, valida los requisitos de dominio (incluyendo PDF de hasta 5 MB y huella SHA-256 cuando aplique) y envía el comando al endpoint real de `ms-becas` con `Idempotency-Key`
- **AND** actualiza el estado visible sin navegar a rutas administrativas bajo `/becas/*`.

### Requirement: Vista dedicada de Mis Ofertas para el Portal del Postulante (`/mis-ofertas`)
El sistema MUST exponer la ruta `/mis-ofertas` para usuarios con rol `POSTULANTE` o `BECARIO`, alineada con el estilo visual limpio de `/mis-postulaciones`, permitiendo consultar una oferta propia por `?ofertaId=` o buscador puntual (`GET /api/v1/becas/ofertas/{ofertaId}`) y responderla (**Aceptar** / **Rechazar**), sin exponer cromo ni botones administrativos.

#### Scenario: Postulante consulta y responde una oferta propia en `/mis-ofertas`
- **WHEN** un `POSTULANTE` accede a `/mis-ofertas` con un `ofertaId` válido (por parámetro URL o consulta directa)
- **THEN** el sistema invoca `GET /api/v1/becas/ofertas/{ofertaId}`, muestra las condiciones de cobertura, carta PDF, fecha de vencimiento y estado de la oferta
- **AND** si está en `PENDIENTE_RESPUESTA`, habilita únicamente **Aceptar oferta** y **Rechazar oferta** (sin botones de emitir ni anular) y enlaza a `/mis-becas?becaId={becaId}` tras aceptar.

#### Scenario: Postulante sin oferta seleccionada abre `/mis-ofertas`
- **WHEN** un `POSTULANTE` o `BECARIO` accede a `/mis-ofertas` sin `ofertaId`
- **THEN** el sistema no invoca el listado administrativo `GET /api/v1/becas/ofertas`, evitando errores `403` o avisos de cartera institucional
- **AND** presenta una vista limpia para ingresar el identificador recibido en su notificación o volver a `/mis-postulaciones`.

## MODIFIED Requirements

### Requirement: Navegación y redirección diferenciada para el Postulante
El sistema MUST presentar una navegación exclusiva de portal externo para usuarios cuya sesión corresponda únicamente a roles externos (`POSTULANTE` y/o `BECARIO`), ocultando menús administrativos internos, enlazando **Mis Ofertas** a `/mis-ofertas` y **Mis Becas** a `/mis-becas`, protegiendo todas las rutas en `middleware.ts` y redirigiendo `/` y `/becas/*` de forma limpia.

#### Scenario: Postulante inicia sesión y accede a la raíz
- **WHEN** un usuario autenticado con rol únicamente `POSTULANTE` accede a `/`
- **THEN** el sistema lo redirige automáticamente a `/convocatorias-abiertas`
- **AND** el encabezado muestra el distintivo **Portal del Postulante** y los enlaces del portal externo (**Mis Ofertas** → `/mis-ofertas`, **Mis Becas** → `/mis-becas`) sin enlaces administrativos internos.

#### Scenario: Becario navega con el encabezado del Portal del Postulante
- **WHEN** un usuario autenticado cuya sesión contiene el rol `BECARIO` (con o sin `POSTULANTE`, incluyendo `historial:leer_propio`, `mensajeria:atender_becas` y `consentimiento:gestionar_propio`) accede a `/` o navega por el portal
- **THEN** el encabezado muestra el distintivo **Portal del Postulante** con **Mis Ofertas** → `/mis-ofertas` y **Mis Becas** → `/mis-becas`, ocultando **Panel de Becas**, **Donantes**, **Universidades**, **Programas** y **Control Presupuestario**
- **AND** al acceder a `/`, el sistema lo redirige a `/mis-becas`.

#### Scenario: Postulante o Becario intenta abrir manualmente una ruta bajo `/becas/*` u otra ruta interna
- **WHEN** un usuario con sesión exclusivamente externa (`POSTULANTE` o `BECARIO`) accede directamente por URL a `/becas/ofertas`, `/becas`, `/becas/otorgadas` o cualquier otra subruta bajo `/becas/*`, o a rutas internas (`/programas`, `/donantes`, `/universidades`, `/presupuesto`)
- **THEN** `middleware.ts` bloquea el acceso en el servidor y redirige `/becas/ofertas` a `/mis-ofertas` (preservando `?ofertaId=`), cualquier otro `/becas*` a `/mis-becas` (preservando `?becaId=`) y las demás rutas internas al portal externo sin renderizar la interfaz administrativa.

#### Scenario: Usuario no autenticado intenta abrir una ruta del portal
- **WHEN** un visitante sin sesión intenta abrir `/mi-perfil`, `/convocatorias-abiertas`, `/mis-postulaciones`, `/mis-ofertas` o `/mis-becas`
- **THEN** `middleware.ts` lo redirige a `/login` conservando `callbackUrl`.
