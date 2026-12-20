# frontend/autenticacion-oidc Specification

## Purpose

Especificar la autenticación OIDC (Authorization Code + PKCE S256) del portal web contra Keycloak realm `ascenso`, la lectura de claims `roles` y `permissions` desde el `access_token` para autorización PBAC, el soporte nativo para 2FA/TOTP y el cierre de sesión federado.

## Requirements

### Requirement: Autenticación OIDC con PKCE contra Keycloak Realm `ascenso`
El sistema SHALL autenticar a los usuarios mediante el flujo **OIDC Authorization Code + PKCE (S256)** contra el realm `ascenso` definido en `deploy/keycloak/ascenso-realm.json` utilizando un cliente público dedicado (`ascenso-web`, sin usuarios ni secretos hardcodeados en el realm compartido), delegando completamente el desafío de **2FA/TOTP** en Keycloak para los roles internos marcados con `EXIGE_2FA`.

#### Scenario: Inicio de sesión exitoso mediante Keycloak con PKCE
- **GIVEN** un usuario no autenticado que accede a una ruta protegida del portal
- **WHEN** es redirigido a Keycloak (`/realms/ascenso/protocol/openid-connect/auth`) y completa sus credenciales (y el desafío TOTP si posee el rol compuesto `EXIGE_2FA`)
- **THEN** el frontend completa el intercambio de código con PKCE S256 usando `ascenso-web` sin requerir un secreto de cliente en el navegador
- **AND** establece una sesión protegida en servidor mediante cookies `HttpOnly` con acceso al `access_token` Bearer para invocar las APIs del backend.

#### Scenario: Bloqueo de acceso a rutas protegidas sin sesión válida
- **GIVEN** un usuario sin sesión activa o con sesión expirada
- **WHEN** intenta acceder a `/programas`, `/presupuesto`, `/donantes` o `/universidades`
- **THEN** el guard de autenticación impide renderizar contenido protegido y redirige al flujo de inicio de sesión o muestra la pantalla de acceso correspondiente.

#### Scenario: Ausencia de usuarios o secretos hardcodeados en el realm compartido
- **GIVEN** la definición del cliente público `ascenso-web` en `deploy/keycloak/ascenso-realm.json`
- **WHEN** se revisa el archivo del realm compartido
- **THEN** `ascenso-web` declara `publicClient: true`, `standardFlowEnabled: true`, `directAccessGrantsEnabled: false`, PKCE S256 y redirect URIs para `http://localhost:3000/*`
- **AND** el archivo no contiene usuarios de demostración ni secretos de cliente.

### Requirement: Lectura de Claims `roles` y `permissions` para Autorización PBAC
El sistema SHALL extraer los claims `roles` y `permissions` (arreglo de strings `recurso:accion`) directamente desde el `access_token` JWT emitido por Keycloak —ya que `ascenso-realm.json` emite `permissions` únicamente en el `access_token` y no en `id_token` ni `userinfo`— y exponer helpers PBAC para evaluar permisos en componentes y rutas.

#### Scenario: Evaluación positiva y negativa de permisos PBAC en la interfaz
- **GIVEN** un usuario autenticado cuyo `access_token` incluye `roles: ["COORDINADOR_PROGRAMA"]` y `permissions: ["programas:leer", "convocatorias:crear"]`
- **WHEN** la interfaz evalúa un bloque protegido mediante el helper o componente de autorización PBAC
- **THEN** el contenido protegido por `programas:leer` se renderiza normalmente
- **AND** el contenido que exige un permiso ausente (por ejemplo `programas:asignar_cupos`) no se renderiza o muestra un estado controlado de permiso insuficiente.

#### Scenario: Manejo seguro cuando el token carece del claim `permissions`
- **GIVEN** un usuario autenticado cuyo `access_token` no incluye el claim `permissions` o lo entrega vacío
- **WHEN** el sistema construye el objeto de sesión
- **THEN** normaliza `permissions` como un arreglo vacío `[]` sin lanzar excepciones y deniega por defecto cualquier evaluación PBAC.

### Requirement: Cierre de Sesión Federado en Keycloak
El sistema SHALL ejecutar un cierre de sesión federado (**RP-Initiated Logout**) que invalide la sesión local del frontend y redirija al endpoint `end_session_endpoint` de Keycloak con el `id_token_hint` y la URI de retorno configurada.

#### Scenario: Cierre de sesión completo desde el Header
- **GIVEN** un usuario autenticado visualizando el shell del portal
- **WHEN** selecciona la opción "Cerrar sesión"
- **THEN** el sistema elimina la sesión y cookies locales
- **AND** redirige al `end_session_endpoint` de Keycloak para cerrar la sesión SSO antes de volver a `http://localhost:3000`.
