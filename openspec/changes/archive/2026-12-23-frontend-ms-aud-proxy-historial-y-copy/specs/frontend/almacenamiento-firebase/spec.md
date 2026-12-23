# Spec Delta: frontend/almacenamiento-firebase

## ADDED Requirements

### Requirement: Copy Neutro Orientado al Dominio en la Interfaz de Carga de Documentos
Los componentes visibles de la interfaz de usuario para carga de documentos y vistas operativas asociadas SHALL utilizar lenguaje neutro orientado al dominio (por ejemplo `"Seleccionar documento"`, `"Subiendo comprobante..."`, `"Subiendo PDF de convenio..."`) y MUST NOT mostrar menciones de infraestructura como `"Firebase"` o `"Firebase Storage"` al usuario final, manteniendo intactos los nombres internos de variables de entorno, módulos técnicos y campos de contrato.

#### Scenario: Selector de carga de documentos sin mención de proveedor
- **GIVEN** un usuario que abre un formulario con el componente de carga de documentos (`FileUploadDropzone`)
- **WHEN** el control se muestra en estado vacío
- **THEN** la etiqueta visible invita a seleccionar o adjuntar el documento con texto neutro de dominio
- **AND** no contiene las cadenas `"Firebase"` ni `"Firebase Storage"`.

#### Scenario: Vistas y estados de progreso de donantes y universidades sin menciones de infraestructura
- **GIVEN** un usuario que visualiza las pantallas de donantes o universidades aliadas, o carga un comprobante de aporte o convenio en PDF
- **WHEN** se muestran descripciones o estados de progreso de carga
- **THEN** todos los textos visibles describen la acción documental en términos de dominio sin mencionar `"Firebase"` ni `"Firebase Storage"`
- **AND** las variables `NEXT_PUBLIC_FIREBASE_*`, el adaptador `firebaseStorageAdapter` y los campos de contrato (`urlComprobanteFirebase`, `urlDocumentoPdfFirebase`) permanecen sin cambios.
