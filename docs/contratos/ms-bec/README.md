# Contratos de MS-BEC

- [OpenAPI](./openapi.json): endpoints públicos e internos publicados por la API.
- [AsyncAPI](./asyncapi.json): 29 eventos de salida implementados, sus esquemas JSON, exchanges RabbitMQ y operaciones de publicación.
- [Eventos](./eventos.md): sobres, exchanges y payloads de integración.
- [Identidad e integraciones HTTP](./identidad-integraciones.md): claims de Keycloak y contratos consumidos de MS-POS/MS-PRG.
- [Política de pausas](./politica-pausas.md): contrato interno propuesto a MS-PRG para RF-27.
- [API de pausas](./pausas-api.md): solicitud con soporte, evaluación y reactivación de RF-27.
- [Evidencia por RF](./evidencia-rf.md): pruebas y estado de aceptación por responsabilidad de MS-BEC.
- [Renovación y conclusión](renovacion.md) y [aceptación de RF-26](evidencia-rf26.md#aceptación-funcional-de-rf-26).
- [Acuerdos pendientes](./acuerdos-pendientes.md): rutas y acuses propuestos para los servicios colaboradores; no equivalen a aceptación externa.

El documento OpenAPI se genera desde el endpoint `/swagger/v1/swagger.json`
usando el host de pruebas de la API. Para actualizarlo:

```bash
dotnet run --project Apps/services/ms-becas/tools/ExportOpenApi/ExportOpenApi.csproj -- docs/contratos/ms-bec/openapi.json
```

`OpenApiDocumentoTests` verifica las rutas, el esquema de seguridad, los
encabezados de idempotencia y los ejemplos publicados. Los contratos de
identidad e integraciones quedan sujetos a la validación de sus equipos
propietarios antes de considerarse congelados.
El exportador omite `servers`, porque la URL `localhost` del host de pruebas
no representa la dirección de ningún despliegue.

El documento AsyncAPI 3.0 describe los mensajes `EventoIntegracion<T>` que
publica `MS-BEC` mediante Outbox. Cada canal corresponde al exchange
`Ascenso.Becas:<nombre-del-payload>` configurado en MassTransit; el host,
credenciales y vhost de RabbitMQ se definen por entorno, no en el contrato.
`MS-BEC` no declara operaciones de consumo de catálogos. Los consumidores
`MS-PLT` y `MS-AUD` deben aceptar sus contratos e implementar Inbox por
`eventId`; esa aceptación y los efectos de correo/auditoría siguen pendientes.
