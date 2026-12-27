# Propuesta de Estándar de Permisos (PBAC) y Realm

## 1. Un solo `realm` para todo el proyecto
* Mantenemos **un único `realm`** (`ascenso-realm.json`) para toda la plataforma, de modo que usuarios, roles y sesiones vivan centralizados sin duplicar configuraciones ni romper tokens existentes.
* La fuente compartida es `deploy/keycloak/ascenso-realm.json`. El fixture de desarrollo de MS-BEC se genera desde ella con `scripts/generar-realm-local.py` y un overlay local separado (`Apps/services/ms-becas/deploy/local/keycloak-overlay.json`). El responsable de identidad/Keycloak revisa y aplica la configuración en el entorno común; importar el fixture local no equivale a desplegar el realm del equipo.
* La configuración compartida no contiene usuarios de demostración ni secretos. Los secretos locales de cuentas de servicio viven únicamente en el overlay local (habilitados explícitamente por cliente en `scripts/generar-realm-local.py`), y en entornos compartidos o productivos se gestionan fuera del repositorio.

## 2. Roles dinámicos vs. Permisos en el código
* **Keycloak / `MS-PLT`:** Keycloak es el proveedor de identidad y emite los claims; MS-PLT es dueño del RBAC de dominio (`Usuario`, `Rol`, `Permiso`, `AsignacionRol`) según el DDD. La sincronización de asignaciones al realm se coordina con el responsable de identidad.
* **Microservicios:** Validan **Permisos** (`recurso:accion`, en minúsculas y sin tildes), en vez de nombres fijos de roles, para evitar redespliegues cuando aparezcan nuevos cargos.
* **Adopción gradual:** Se aplica primero en lo nuevo (como `convocatorias` en `ms-programas`) y los demás servicios migran cuando les toque, sin romper las políticas que ya están funcionando.
* El catálogo `ascenso-permissions` declara los permisos de la plataforma como roles de cliente. El mapper del scope homónimo (`oidc-usermodel-client-role-mapper`) emite únicamente esos permisos en `permissions` como arreglo de strings; no convierte nombres de roles de realm en permisos arbitrarios, sino que resuelve los client roles asignados directamente o heredados mediante `composites` oficiales.
* **Herencia automática por `composites` en los 9 roles base:** En `deploy/keycloak/ascenso-realm.json`, cada uno de los 9 roles de realm base (`DIRECCION`, `COORDINADOR_PROGRAMA`, `MIEMBRO_COMITE`, `ADMIN_FINANCIERO`, `AUDITOR_INTERNO`, `AUDITOR_EXTERNO`, `POSTULANTE`, `BECARIO`, `ENLACE_UNIVERSIDAD`) es `composite: true` y declara en `composites.client["ascenso-permissions"]` exactamente su matriz de permisos en paridad 1:1 con `CatalogoRbacSistema.cs` (conservando `composites.realm: ["EXIGE_2FA"]` en los 6 roles internos). De este modo, cualquier usuario aprovisionado por `MS-PLT` hereda automáticamente su claim `permissions` sin depender de una sincronización manual previa de roles.
* **Convención oficial de audiencias (`aud`):**
  * `ascenso-api`: audiencia compartida para los microservicios de la plataforma (`MS-POS`, `MS-PRG`, `MS-PLT` y `MS-AUD`).
  * `ms-bec`: audiencia específica de `MS-BEC` (`ms-becas`).
  * Los clientes de usuario (`ascenso-web` y `ms-bec`) y los clientes S2S que consumen `MS-BEC` (`ms-bec-internal`, `ms-pos-internal` y `ms-plt-internal`) emiten ambas audiencias (`ascenso-api` y `ms-bec`); `ms-prg-internal` emite únicamente `ascenso-api`. Al incorporar un cliente nuevo, identidad debe asociarle el scope `ascenso-permissions`, configurar sus audiencias conforme a esta convención y comprobar que el JWT resultante satisface al consumidor.

**Alcance de HU 2.1 en MS-PRG:** aplicar PBAC únicamente a `convocatorias:*` (`crear`, `leer`, `editar`, `publicar`). `convocatorias:cerrar` queda reservado para el job o un endpoint futuro; no habrá cierre manual en esta HU. El claim `roles` se conserva y las políticas existentes basadas en roles no se migran; `programas:*` y los demás permisos quedan para sus cambios asignados.

## 3. Formato del token JWT
Se mantiene `roles` intacto y se agrega `permissions` como un **arreglo real de strings** (no un string con JSON adentro):

```json
{
  "sub": "11111111-1111-4111-8111-111111111111",
  "roles": ["COORDINADOR_PROGRAMA"],
  "permissions": [
    "convocatorias:crear",
    "convocatorias:leer",
    "convocatorias:editar",
    "convocatorias:publicar"
  ]
}
```

## 4. Permisos base oficiales (catálogo `recurso:accion`, 38 + 1 = 39)
* **`ms-programas` (9 en `CatalogoRbacSistema` + 1 S2S):** `convocatorias:crear`, `convocatorias:leer`, `convocatorias:editar`, `convocatorias:publicar`, `convocatorias:cerrar` y `programas:crear`, `programas:leer`, `programas:editar`, `programas:asignar_cupos`; adicionalmente, el catálogo de Keycloak `ascenso-permissions` incluye `universidades:leer` para los contratos internos S2S de solo lectura (`/internal/v1/universidades/*`).
* **`ms-postulaciones` (4):** `postulaciones:crear`, `postulaciones:leer_propias`, `postulaciones:leer_todas`, `postulaciones:revisar_documentos`.
* **`ms-evaluaciones` (10):** `evaluaciones:calificar`, `evaluaciones:registrar_propia`, `evaluaciones:aprobar_beca`, `evaluaciones:rechazar_beca`, `rubricas:gestionar` (excluido de `ADMIN_FINANCIERO`), `comites:gestionar` (exclusivo de `COORDINADOR_PROGRAMA`), `asignaciones:autorizar_excepcion`, `evaluaciones:leer_resultados`, `evaluaciones:consolidar`, `conflictos_interes:gestionar`. *(Nota: el permiso operativo de calificación consumido por `ms-postulaciones` es `evaluaciones:calificar`.)*
* **`ms-becas` / Finanzas (1):** `desembolsos:confirmar`.
* **`ms-plt` (Identidad, Mensajería y Calendario, 6):** `roles:gestionar`, `usuarios:asignar_roles`, `mensajeria:atender_postulaciones`, `mensajeria:atender_becas`, `calendario:gestionar`, `calendario:activar_periodo`.
* **`ms-aud` (Auditoría, 8):** `auditoria:leer`, `historial:leer_propio` (`BECARIO`, HU-28A), `historial:leer` (`COORDINADOR_PROGRAMA`, `ADMIN_FINANCIERO`, `DIRECCION`; HU-28B), `reportes:leer_institucional` (`DIRECCION`; HU-34A), `reportes:leer_impacto_donante` (`COORDINADOR_PROGRAMA`, `ADMIN_FINANCIERO`, `DIRECCION`; HU-33A), `reportes:exportar_impacto_donante` (`COORDINADOR_PROGRAMA`, `DIRECCION`; HU-33B), `consentimiento:gestionar_propio` (`BECARIO`; HU-33A), `auditoria:exportar_externa` (`ADMIN_FINANCIERO`, `DIRECCION`, `AUDITOR_EXTERNO`; HU-36A y HU-36B, exige segundo factor).

### Roles base protegidos en `MS-PLT` (RF-37 / RN-PLT-01)
La fuente de verdad del catálogo de roles y permisos dinámicos vive en `MS-PLT` (`CatalogoRbacSistema` y `openspec/specs/ms-plt/rbac/spec.md`), con 9 roles base no eliminables (`EsSistema = true`):
* **6 roles internos con 2FA obligatorio (`Exige2FA = true`, heredan `EXIGE_2FA`):** `DIRECCION`, `COORDINADOR_PROGRAMA`, `MIEMBRO_COMITE`, `ADMIN_FINANCIERO`, `AUDITOR_INTERNO`, `AUDITOR_EXTERNO`.
* **3 roles sin 2FA obligatorio (`Exige2FA = false`):** `ENLACE_UNIVERSIDAD`, `POSTULANTE`, `BECARIO`.

| Rol base de realm | `composites.realm` | Permisos heredados en `composites.client["ascenso-permissions"]` |
| :--- | :--- | :---: |
| `DIRECCION` | `EXIGE_2FA` | 31 |
| `COORDINADOR_PROGRAMA` | `EXIGE_2FA` | 24 |
| `MIEMBRO_COMITE` | `EXIGE_2FA` | 4 |
| `ADMIN_FINANCIERO` | `EXIGE_2FA` | 8 |
| `AUDITOR_INTERNO` | `EXIGE_2FA` | 5 |
| `AUDITOR_EXTERNO` | `EXIGE_2FA` | 4 |
| `ENLACE_UNIVERSIDAD` | — | 3 |
| `POSTULANTE` | — | 4 |
| `BECARIO` | — | 6 |

* Al sincronizar nuevos permisos o roles personalizados hacia el entorno común de Keycloak, los permisos del catálogo de `MS-PLT` deben existir como client roles dentro de `ascenso-permissions`. En `deploy/keycloak/ascenso-realm.json` están declarados los **38** permisos de `CatalogoRbacSistema` más `universidades:leer` (**39** en total), la herencia por `composites` en los 9 roles base, el catálogo completo de clientes S2S confidenciales (sin secretos en la base compartida) y los atributos declarativos del User Profile de Keycloak 26 (`postulante_id`, `programa_ids` multivalor y `plataforma_usuario_id`). Los secretos locales y las asignaciones de roles a cuentas de servicio viven en `Apps/services/ms-becas/deploy/local/keycloak-overlay.json`. `calendario:activar_periodo` es un permiso sensible asignado por defecto únicamente a `DIRECCION` (HU 38.2 / `RN-PLT-04`).

## 5. Clientes S2S, segundo factor (TOTP / `amr`) y operación del realm

### Catálogo completo de clientes S2S (`serviceAccountsEnabled: true`)
Todos los clientes de servicio son confidenciales (`publicClient: false`, `standardFlowEnabled: false`, `directAccessGrantsEnabled: false`), no incluyen secretos en `deploy/keycloak/ascenso-realm.json` y los clientes de comunicación entre microservicios emiten `client_id` mediante mapper dedicado (`oidc-hardcoded-claim-mapper`) junto con el mapper `roles`:

| Cliente (`clientId`) | Consumidor → Destinos | `defaultClientScopes` | Audiencias (`aud`) | Roles mínimos de servicio (overlay local / operación) |
| :--- | :--- | :--- | :--- | :--- |
| `ms-bec-internal` | `MS-BEC` → `MS-PRG`, `MS-POS`, `MS-PLT` | `becas.internal.read`, `postulaciones.internal.read`, `postulaciones.internal.write`, `ascenso-permissions` | `ms-bec`, `ascenso-api` | `ascenso-permissions`: `convocatorias:leer`, `programas:leer`, `universidades:leer`, `programas:asignar_cupos`, `postulaciones:leer_todas` |
| `ms-pos-internal` | `MS-POS` → `MS-PRG`, `MS-BEC`, `MS-PLT` | `becas.internal.read`, `ascenso-permissions` | `ascenso-api`, `ms-bec` | `ascenso-permissions`: `convocatorias:leer`, `programas:leer`, `universidades:leer` |
| `ms-plt-internal` | `MS-PLT` → `MS-PRG`, `MS-POS`, `MS-BEC` | `postulaciones.internal.read`, `becas.internal.read`, `ascenso-permissions` | `ascenso-api`, `ms-bec` | `ascenso-permissions`: `programas:leer` |
| `ms-prg-internal` | `MS-PRG` → `MS-PLT` | `ascenso-permissions` | `ascenso-api` | `ascenso-permissions`: ninguno (autenticación JWT S2S hacia `/internal/v1/periodos-academicos/*`) |
| `ascenso-plt-admin` | `MS-PLT` → Keycloak Admin REST API | *(por defecto de Keycloak)* | *(Admin API)* | `realm-management`: `manage-users`, `manage-realm`, `manage-clients`, `view-users`, `query-users`, `query-clients`, `view-clients` |

* **Aprovisionamiento operativo obligatorio en entornos sin overlay local:** `deploy/keycloak/ascenso-realm.json` declara los clientes S2S confidenciales sin secretos ni usuarios `service-account-*` preasignados. Al importar o aplicar el realm compartido en entornos compartidos, staging o producción (donde no se usa `Apps/services/ms-becas/deploy/local/keycloak-overlay.json`), identidad/operaciones debe asignar explícitamente:
  1. Los secretos reales de cada cliente S2S fuera del repositorio.
  2. Los client roles mínimos de `ascenso-permissions` sobre cada cuenta de servicio (`service-account-ms-bec-internal`, `service-account-ms-pos-internal`, `service-account-ms-plt-internal`) según la tabla anterior.
  3. Los roles de `realm-management` indicados arriba sobre `service-account-ascenso-plt-admin` para habilitar la sincronización RBAC de `MS-PLT` contra Keycloak Admin REST API.

### Vigencia `amr` (`maxAge: 900`) y criterio verificado para primer login con `CONFIGURE_TOTP`
* Los seis roles internos de `RN-PLT-01` heredan la marca técnica `EXIGE_2FA`. Los flujos `Browser - Conditional OTP` y `Direct Grant - Conditional OTP` exigen OTP cuando el usuario posee esa marca. El flujo `direct grant` permanece deshabilitado en `deploy/keycloak/ascenso-realm.json`; el overlay local lo habilita únicamente en el cliente `ms-bec` para demostraciones locales.
* **Semántica de `acr` vs. `amr` en Keycloak 26 estándar:** En Keycloak 26 estándar (sin mapeos LoA/ACR personalizados), el claim `acr` se emite con el valor genérico `"1"` incluso tras autenticar con TOTP; por ello, la verificación efectiva de 2FA en la plataforma opera sobre el claim `amr: ["password", "totp"]` con `default.reference.maxAge: "900"` (**15 minutos**). Los microservicios conservan compatibilidad con valores explícitos de `acr` (p. ej. `"2fa"`), pero no deben asumir que Keycloak 26 emitirá `acr != "1"`.
* Los cuatro authenticators con referencia AMR (`local-password-amr`, `local-totp-amr`, `local-direct-password-amr` y `local-direct-totp-amr`) fijan `default.reference.maxAge: "900"` (**15 minutos**) tanto en el realm compartido como en el fixture local, evitando que el claim `amr` pierda la marca `totp` tras 2 minutos al refrescar tokens dentro de la misma sesión.
* **Comportamiento verificado en Keycloak 26 para primer login con `CONFIGURE_TOTP`:**
  * En el flujo estándar `Browser - Conditional OTP`, la ejecución `auth-otp-form` (`REQUIRED`, con `local-totp-amr` -> `default.reference.value: "totp"`, `maxAge: "900"`) solo se ejecuta cuando el usuario ya tiene una credencial TOTP registrada.
  * Cuando un usuario interno inicia sesión por primera vez sin TOTP configurado, Keycloak omite la ejecución de `auth-otp-form` y dispara la Required Action `CONFIGURE_TOTP` para enrolar el autenticador. En Keycloak 26 estándar (sin SPIs custom), una Required Action no registra referencias en `AUTHENTICATORS_COMPLETED` ni admite `default.reference.value`, por lo que el primer token emitido inmediatamente al finalizar `CONFIGURE_TOTP` contiene únicamente `amr: ["password"]` (sin `"totp"`).
  * **Política operativa oficial:** se conserva intacto el flujo estándar `Browser - Conditional OTP` (sin hacks frágiles ni SPIs personalizados) junto con `default.reference.maxAge: "900"`. Tras completar el enrolamiento inicial con `CONFIGURE_TOTP`, el usuario interno debe cerrar sesión e iniciar sesión nuevamente (re-login) validando un código TOTP en `auth-otp-form` para recibir `amr: ["password", "totp"]` antes de ejecutar operaciones protegidas por 2FA.
* El fixture local (`Apps/services/ms-becas/deploy/local/keycloak-overlay.json`) mantiene alineados a `CatalogoRbacSistema.cs` los usuarios de demostración (`direccion.local`, `coordinador.local`, `miembro-comite.local`, `admin-financiero.local`, `auditor-interno.local`, `auditor-externo.local`, `postulante.local`, `becario.local`) y conserva `lector-convocatorias.local` como cuenta mínima de prueba del claim `permissions`.

## 6. Contrato interno de periodo académico (MS-PLT)

Contrato completo en `docs/contratos/ms-plt/periodos-academicos.md`. `MS-PRG` consulta por identificador el periodo elegido antes de crear o publicar una convocatoria (`PROGRAMADO`, `VIGENTE` o `FINALIZADO`), mientras `MS-POS` y `MS-BEC` consultan el período vigente actual (`/actual`):

```http
GET /internal/v1/periodos-academicos/{periodoAcademicoId}
GET /internal/v1/periodos-academicos/actual
```

Respuesta `200 OK`:

```json
{
  "id": "22222222-2222-2222-2222-222222222222",
  "periodoAcademicoId": "22222222-2222-2222-2222-222222222222",
  "codigo": "2026-I",
  "nombre": "2026-I",
  "ordenSecuencia": 1,
  "fechaInicio": "2026-01-01",
  "fechaFin": "2026-06-30",
  "estado": "VIGENTE",
  "esActual": true
}
```

- `id` y `periodoAcademicoId` siempre coinciden (`id == periodoAcademicoId`).
- Estados esperados: `PROGRAMADO`, `VIGENTE`, `FINALIZADO` (`GET /{periodoAcademicoId}` soporta períodos no actuales con `esActual: false`).
- Responde `400 Bad Request` (`SOLICITUD_INVALIDA`) si `periodoAcademicoId` es `00000000-0000-0000-0000-000000000000`, `401`/`403` por política S2S `ServicioInterno` y `404 Not Found` (`PERIODO_ACADEMICO_NO_ENCONTRADO`) cuando el identificador no exista.
- Si MS-PLT no responde o devuelve una respuesta inválida, el consumidor falla cerrado con `503 Service Unavailable` y no crea ni publica la convocatoria.
- La URL base se configura en MS-PRG mediante `ServiciosExternos:PeriodoAcademico:UrlBase`; `TimeoutSegundos` configura el tiempo límite.
- La ruta es interna y protegida por la política S2S `ServicioInterno` (audiencia `ascenso-api`). El realm compartido provee los clientes confidenciales `ms-prg-internal`, `ms-pos-internal` y `ms-bec-internal` con audiencia `ascenso-api` y mapper `client_id`.
