# Acta de validación en vivo — tareas 1.1 y 1.2

**Fecha/hora UTC:** 2026-12-28T00:36:14Z – 2026-12-28T00:50:47Z\
**Rama y commit verificados:** `develop` @ `ea2164a1` (árbol limpio)\
**Responsable:** David Yépez — MS-PLT / Identidad\
**Entorno:** Docker Compose con PostgreSQL 17, RabbitMQ 4, Keycloak 26 y WireMock 3.13.1. `MS-BEC` respondió `200 Healthy` en `/health/live` y `/health/ready`; se verificó OIDC Discovery y se aplicaron las 14 migraciones de `BecasDbContext`.

## Realm compartido

- Se confirmaron los nueve roles oficiales: `COORDINADOR_PROGRAMA`, `DIRECCION`, `POSTULANTE`, `BECARIO`, `MIEMBRO_COMITE`, `ADMIN_FINANCIERO`, `AUDITOR_INTERNO`, `AUDITOR_EXTERNO` y `ENLACE_UNIVERSIDAD`.
- Los seis roles internos sujetos a 2FA son `COORDINADOR_PROGRAMA`, `DIRECCION`, `MIEMBRO_COMITE`, `ADMIN_FINANCIERO`, `AUDITOR_INTERNO` y `AUDITOR_EXTERNO`.
- Se verificaron los clientes S2S `ms-bec-internal`, `ms-pos-internal`, `ms-plt-internal` y `ms-prg-internal` con `client_credentials`, `serviceAccountsEnabled=true` y `directAccessGrantsEnabled=false`.
- Se confirmaron las audiencias `ascenso-api` y `ms-bec`, además de los claims `amr`, `aud`, `azp`, `exp`, `iat`, `iss`, `jti`, `permissions`, `programa_ids`, `roles`, `scope`, `sid`, `sub` y `typ`; `postulante_id` se emite para postulante/becario.
- Keycloak 26 no emite un `acr` personalizado para esta validación. La evidencia de 2FA se determina por `amr`: `password` antes del segundo factor y `password`, `totp` después del re-login.

## Evidencia TOTP y escenarios HTTP

`coordinador.local` completó `CONFIGURE_TOTP` mediante Authorization Code + PKCE en `ascenso-web` (`redirect_uri=http://localhost:3000/callback`, `scope=openid`). Tras cerrar sesión y volver a autenticarse con TOTP, el token emitió `amr=["password","totp"]` y el alcance de programa esperado.

Se ejecutaron ocho escenarios contra MS-BEC, todos conformes:

1. Emisión administrativa con 2FA: `201 Created`.
2. Emisión sin 2FA: `401 SEGUNDO_FACTOR_REQUERIDO`.
3. Coordinador con programa permitido: `200 OK`.
4. Coordinador fuera de alcance: `403 PERMISO_DENEGADO`.
5. Postulante propietario consulta y acepta; becario ajeno recibe `403`.
6. S2S con audiencia incorrecta: `401 NO_AUTENTICADO`.
7. Token sin scopes internos: `403 PERMISO_DENEGADO`.
8. S2S válido: `200 OK`, con beca `ACTIVA` recuperable.

**Dictamen:** `APROBADO (8/8 escenarios conformes)`.

Esta acta constituye la aceptación formal de MS-PLT/Identidad para las tareas 1.1 y 1.2. Los identificadores de oferta y beca usados en la corrida se conservan únicamente como evidencia de prueba y no son datos productivos.
