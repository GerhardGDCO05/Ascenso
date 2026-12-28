## Context

BC-07 evalúa el reporte de RF-24 contra las condiciones congeladas al otorgar la beca. El titular debe poder consultar la decisión aun después de una suspensión o revocación.

## Decisions

- Validar por separado los PDF y sus huellas. Compensar los archivos si falla el registro.
- Separar evaluación, decisión y aplicación. El llamado de atención conserva la beca activa. Suspender detiene cuotas y revocar cancela las pendientes.
- Exigir OTP para revocar. Ante incertidumbre consultar el recibo y conciliar la intención financiera antes de permitir operaciones incompatibles.
- Resolver la cuenta por el atributo de postulante en Keycloak. Deduplicar por evento y coordinar el aviso de consecuencia con el historial por correlación y beca.
- Mantener la proyección de MS-AUD basada en el historial previo. Los identificadores aditivos conservan la compatibilidad con mensajes anteriores.

## Risks / Trade-offs

La integración usó identidades y becas sintéticas. Las pruebas de fallos financieros y consumo incierto usaron PostgreSQL y dobles de los proveedores. El alcance y las limitaciones se detallan en el [acta](../../../../docs/contratos/ms-bec/evidencia-rf25.md).
