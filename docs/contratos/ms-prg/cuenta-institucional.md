# Contrato interno — Cuenta institucional para desembolsos (`MS-PRG` ↔ `MS-BEC`)

> **Estado** — Contrato funcional aprobado por el equipo de MS-PRG el 28 de diciembre de 2026 para RF-20. La validación de la integración real de la tarea 2.12 sigue pendiente.
>
> **Referencias** — [RF-20 del PRD](../../Enunciado/PRD%20Desarrollo.md#L275), [plan de desembolsos](plan-desembolsos.md) y [contrato del consumidor](../ms-bec/cuenta-institucional.md).

MS-PRG resuelve la universidad y su cuenta para una matrícula. MS-BEC obtiene las tres referencias de la beca bloqueada y conserva el destino cifrado al registrar la ejecución. El operador no elige la cuenta. Para pagos al becario se usa el flujo propio de MS-BEC.

## 1. Ruta, seguridad y encabezados

```http
GET /internal/v1/programas/{programaBecaId}/periodos/{periodoAcademicoId}/cuenta-institucional?costoMatriculaReferenciaId={id}
Authorization: Bearer <service-token>
X-Correlation-Id: <uuid>
```

| Concepto | Requisito |
| --- | --- |
| Autenticación | JWT de servicio de Keycloak mediante `client_credentials` con audiencia `ascenso-api` |
| Cliente | `ms-bec-internal` en `client_id` o `azp`. Si se presentan ambos deben coincidir |
| Permiso PBAC | `programas:leer` en `permissions` |
| Identificadores | Tres UUID obligatorios distintos de `Guid.Empty` |
| Operación | Consulta sin escritura ni reserva de fondos. Respuesta con `Cache-Control: no-store` |

## 2. Resolución del destinatario

1. El programa debe estar activo y disponer de un plan activo con cuotas para ese periodo y destino `INSTITUCION`. Si el plan fija una referencia de matrícula, debe coincidir con la solicitada.
2. La matrícula identifica una carrera. Su costo debe ser la versión vigente de esa carrera para el UUID del periodo solicitado y estar dentro de su vigencia temporal.
3. La carrera debe estar activa y pertenecer a una universidad activa con convenio vigente a la fecha UTC de consulta. Ambas deben figurar en los criterios de elegibilidad del programa.
4. Se devuelve exclusivamente la cuenta institucional de esa universidad. Si falta o su formato es incompatible, la operación se rechaza. No se busca otra universidad ni se sustituye la cuenta con datos del operador.

## 3. Respuesta HTTP 200

Ejemplo sintético para verificar el esquema. El sobre solo ilustra el formato y carece de valor bancario.

```json
{
  "programaBecaId": "019abcde-0000-7000-8000-000000000001",
  "periodoAcademicoId": "019abcde-0000-7000-8000-000000000002",
  "costoMatriculaReferenciaId": "019abcde-0000-7000-8000-000000000003",
  "universidadAliadaId": "019abcde-0000-7000-8000-000000000004",
  "vigente": true,
  "numeroCuentaCifrado": "v1:AAAAAAAAAAAAAAAA:AAAAAAAAAAAAAAAAAAAAAA==:AQID"
}
```

Los tres primeros UUID reproducen la consulta. El cuarto identifica la universidad resuelta. `vigente` expresa que se cumplieron las reglas anteriores al consultar. MS-PRG no certifica el estado de la cuenta ante el banco.

El sobre existente usa `v1:nonce:etiqueta:cifrado` en Base64, con nonce de 12 bytes, etiqueta de 16 bytes y contenido no vacío. La validación es estructural. Se debe comprobar por separado la interoperabilidad y la custodia de claves. No registrar cuerpos de respuesta, datos bancarios, tokens, OTP ni claves en la evidencia.

## 4. Errores

| HTTP | Condición |
| --- | --- |
| 400 | UUID vacío, referencia omitida o parámetro de consulta mal formado |
| 401 | Token ausente o rechazado por la autenticación JWT |
| 403 | Principal autenticado sin permiso, sin la audiencia requerida o con cliente ausente, distinto o contradictorio |
| 404 | Programa inexistente o inactivo, ruta que no satisface las restricciones GUID o destino no disponible |
| 500 | Error interno inesperado |

Cuando falla la resolución del destino, MS-PRG devuelve `CUENTA_INSTITUCIONAL_NO_DISPONIBLE` sin exponer la cuenta. MS-BEC trata cualquier respuesta distinta de 200, dato inconsistente o fallo de transporte como dependencia no disponible y detiene el registro de ejecución.

## 5. Verificación y aceptación de RF-20

### Aceptación funcional de MS-PRG

El 28 de diciembre de 2026, el responsable de MS-BEC comunicó la aprobación del equipo de MS-PRG como proveedor. El acuerdo cubre la consulta por programa, periodo y matrícula, las reglas de selección de la universidad, los requisitos de autorización S2S, los seis campos de respuesta y los errores de las secciones 1 a 4.

La aprobación define el contrato que consumirá MS-BEC. La autorización efectiva en Keycloak, la interoperabilidad del cifrado y el pago institucional de extremo a extremo requieren evidencia de ejecución independiente.

### Pruebas y criterios de cierre

Desde la raíz del repositorio, con Docker disponible para PostgreSQL 16, ejecutar

```bash
dotnet test Apps/services/ms-prg/tests/Ascenso.Programas.IntegrationTests --filter FullyQualifiedName~CuentaInstitucionalInternaApiTests
dotnet test Apps/services/ms-becas/tests/Ascenso.Becas.IntegrationTests --filter FullyQualifiedName~CuentaInstitucionalProgramaClientTests
```

La prueba del proveedor usa HTTP en memoria, identidad de prueba, autorización PBAC y PostgreSQL real. La del consumidor valida su cliente HTTP con respuestas simuladas.

Para aceptar 2.12, registrar las versiones y resultados con el token S2S real, verificar el destino cifrado interoperable y ejecutar el pago institucional con MS-BEC, MS-PRG y MS-PLT. MS-BEC conserva la responsabilidad de registrar fecha, monto, método y destinatario, resolver fallos o devoluciones y exigir OTP para confirmar. Verificar la recuperación con autorización expirada o bloqueada y comprobar que la repetición deja un único pago y un único movimiento. Mantener deshabilitada la integración por defecto hasta su aceptación.

## Registro y custodia de la cuenta institucional

El alta de universidad conserva por compatibilidad el campo de entrada
`cuentaBancariaInstitucional.numeroCuentaCifrado`. El portal envía entre 10 y 24
dígitos por el canal autenticado. Fuera del entorno local se requiere HTTPS.
MS-PRG cifra antes de persistir mediante AES-256-GCM con un nonce aleatorio
por alta. También admite un sobre `v1` compatible de hasta 200 caracteres
y lo conserva sin volver a cifrarlo. La vista pública devuelve «Cuenta registrada»
en ese campo. Solo la consulta interna autorizada devuelve el sobre.

MS-PRG lee `Seguridad:CuentasAesKeyB64` o, en su ausencia,
`PROGRAMAS_CUENTAS_AES_KEY_B64` (32 bytes en Base64), independiente de la clave
para pagos a becarios. Si falta en producción o es inválida, un alta con
cuenta falla con 503 y no guarda la universidad. El alta sin cuenta sigue disponible.
Fuera de producción, ejecutar la API sin configurar la clave genera una efímera.
Para conservarla entre reinicios, `make dev-up` usa `.local/ascenso/cuentas-prg.key`.
Los registros históricos en texto plano no se convierten durante el arranque.
Requieren una migración controlada con respaldo y la clave del propietario
antes de usarse en pagos institucionales. La consulta rechaza formatos incompatibles.
