# Verificación de uso de un periodo académico (RF-38)

MS-PLT consulta las referencias antes de eliminar un periodo en estado `PROGRAMADO`. El dominio sigue impidiendo eliminar periodos `VIGENTE` y `FINALIZADO`. Las consultas son de solo lectura y usan el token de servicio de `ms-plt-internal`, obtenido mediante `client_credentials`.

| Proveedor | Consulta | Acceso |
| --- | --- | --- |
| MS-PRG | `GET /internal/v1/programas/periodos/{periodoAcademicoId}/uso?codigo={codigo}` | Cliente MS-PLT, audiencia `ascenso-api` y permiso `programas:leer` |
| MS-BEC | `GET /internal/v1/becas/periodos/{periodoAcademicoId}/uso` | Cliente MS-PLT, audiencia `ms-bec` y alcance `becas.internal.read` |

MS-PLT obtiene el código del catálogo local. MS-PRG comprueba calendarios, periodos sucesores, planes de desembolso, programas, aportes, asignaciones, costos de matrícula, convocatorias, reservas y movimientos. Para las referencias de texto se admite el identificador con o sin guiones o el código académico literal, sin distinguir mayúsculas y minúsculas. MS-BEC comprueba becas, solicitudes de renovación tanto de origen como de destino, calendarios de desembolso y reportes académicos.

Ambos proveedores devuelven HTTP 200 con este esquema de respuesta.

```json
{
  "periodoAcademicoId": "01950000-0000-7000-8000-000000003801",
  "enUso": true
}
```

El identificador vacío o un código obligatorio ausente, en blanco o superior a 32 caracteres provoca un 400. La autenticación y la autorización pueden devolver 401 o 403. La ausencia de referencias se expresa con `enUso: false`. Un 404 nunca autoriza una eliminación.

MS-PLT devuelve 409 con `PERIODO_EN_USO` en cuanto se detecta una referencia. Solo prosigue si los dos proveedores responden con el identificador solicitado y `enUso: false`. Si falta la configuración, falla la autenticación S2S, vence el tiempo de espera o la respuesta es inválida, devuelve 503 con `DEPENDENCIA_NO_DISPONIBLE` y conserva el periodo.

La configuración reutiliza `ServiciosExternos:Programas` y `ServiciosExternos:Becas` con `Habilitado` y `UsaServiceToken` activos, `UrlBase`, `TimeoutSegundos` y el cliente de `Keycloak:ServiceToken`. Se deben desplegar primero las rutas de lectura en ambos proveedores. La comprobación refleja el uso en el momento de cada consulta y no crea bloqueos distribuidos entre bases de datos.
