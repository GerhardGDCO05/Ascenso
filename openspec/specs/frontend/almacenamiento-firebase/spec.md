# frontend/almacenamiento-firebase Specification

## Purpose

Especificar el adaptador encapsulado de Firebase Storage del portal web para subir comprobantes de aportes (`RF-13`) y convenios universitarios (`RF-14`) con validación previa de tipo MIME, tamaño y configuración, retornando URIs inmutables.

## Requirements

### Requirement: Adaptador Encapsulado de Carga en Firebase Storage
El sistema SHALL encapsular toda interacción con Firebase Storage dentro de `frontend/src/lib/storage/` detrás de una interfaz desacoplada, subiendo archivos según las rutas esperadas por `ms-prg` y retornando la URI inmutable compatible con `urlComprobanteFirebase` (`RF-13`) y `urlDocumentoPdfFirebase` (`RF-14`).

#### Scenario: Carga exitosa de comprobante de aporte para RF-13
- **GIVEN** un archivo PDF o imagen válida (`application/pdf`, `image/png`, `image/jpeg`, `image/webp`) dentro del límite de tamaño permitido y un `donanteId` válido
- **WHEN** se invoca el adaptador con el perfil de carga de comprobante de aporte
- **THEN** sube el archivo a Firebase Storage bajo la convención de ruta `/donantes/{donanteId}/aportes/{uuid}.{ext}` (usando `.pdf` cuando corresponda a PDF)
- **AND** retorna la URI inmutable resultante junto con metadatos (`ruta`, `nombreOriginal`, `tipoMime`, `tamanoBytes`).

#### Scenario: Carga exitosa de documento de convenio para RF-14
- **GIVEN** un archivo PDF (`application/pdf`) dentro del límite de tamaño permitido y un `universidadId` (o identificador de borrador)
- **WHEN** se invoca el adaptador con el perfil de carga de convenio universitario
- **THEN** sube el archivo bajo la ruta `/universidades/{universidadId}/convenios/{uuid}.pdf` garantizando extensión `.pdf` conforme a la validación de `MS-PRG`
- **AND** retorna la URI inmutable lista para enviarse en `urlDocumentoPdfFirebase`.

### Requirement: Validación Previa de Tipo MIME, Tamaño y Configuración
El sistema SHALL validar tipo MIME permitido, tamaño mayor a cero y tamaño máximo antes de iniciar cualquier transferencia hacia Firebase Storage, y MUST fallar de forma controlada cuando falten las variables de entorno en tiempo de ejecución sin incluir credenciales reales en el repositorio.

#### Scenario: Rechazo de archivo por tipo MIME no permitido o tamaño excedido
- **GIVEN** un archivo ejecutable o imagen enviada al perfil de convenio (que exige únicamente PDF), un archivo vacío (`0` bytes) o un archivo que supera el límite máximo configurado (`10 MB` por defecto)
- **WHEN** se intenta subir el archivo mediante el adaptador
- **THEN** el adaptador rechaza la operación inmediatamente con un error de validación tipado en español antes de llamar a Firebase Storage
- **AND** no realiza tráfico de red ni crea objetos parciales en el bucket.

#### Scenario: Configuración declarada en `.env.example` sin credenciales reales
- **GIVEN** el archivo `frontend/.env.example` del repositorio
- **WHEN** se intenta ejecutar una carga en un entorno donde las variables `NEXT_PUBLIC_FIREBASE_*` no están configuradas
- **THEN** `.env.example` documenta únicamente claves vacías o placeholders sin credenciales reales
- **AND** el adaptador falla con un error de configuración claro y recuperable sin provocar un cierre inesperado al cargar el resto de la aplicación.
