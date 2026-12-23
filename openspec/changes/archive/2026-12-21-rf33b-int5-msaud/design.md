# Design

## Context

`HU-33A` ya produce el reporte anonimizado. `HU-33B` lo convierte en un documento formal. MS-BEC genera PDF con `PdfSharpCore` y una fuente embebida.

## Goals / Non-Goals

**Goals:** PDF y Excel con sello y fecha de corte, archivo verificable y constancia inmutable.

**Non-Goals:** firma digital criptográfica del archivo; subirlo a Firebase Storage (se hará cuando exista un adaptador compartido; la constancia ya guarda la huella).

## Decisions

1. **PDFsharp 6 en lugar de PdfSharpCore.** Tiene la misma API (`XGraphics`, `XFont`), pero no depende de `SixLabors.ImageSharp` 1.0.4, que tiene vulnerabilidades conocidas. Así no hace falta silenciar las advertencias `NU1902` y `NU1903`. Se mantiene la fuente Liberation Sans embebida, como en MS-BEC.
2. **ClosedXML para Excel.** Las hojas quedan protegidas y no se usa `AdjustToContents`, que depende de las fuentes del sistema.
3. **Sello con código de verificación.** El identificador UUIDv7 de la constancia se imprime en el sello. La huella SHA-256 no puede ir dentro del propio archivo, así que se registra en la constancia y viaja en la cabecera `X-Hash-Sha256`.
4. **Permiso propio para exportar.** Exportar entrega un documento que sale de la Fundación, por eso se separa de la lectura en pantalla.
5. **Constancia append-only.** Reutiliza `audit.bloquear_modificacion_historial()`.

## Risks / Trade-offs

- **[Trade-off] El archivo no se guarda en el servidor** → se puede volver a generar con la misma fecha de corte, y la constancia permite verificar cualquier copia.
- **[Riesgo] Reportes muy grandes** → el PDF pagina automáticamente; el volumen por donante es acotado.
