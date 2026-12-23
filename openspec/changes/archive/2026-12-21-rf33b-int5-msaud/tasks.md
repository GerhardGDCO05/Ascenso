# Tasks

## 1. Dominio y aplicación

- [x] 1.1 Implementar `FormatoExportacion` y `ExportacionReporteImpacto`, verificando los códigos de formato, el sello y la validación de la huella.
- [x] 1.2 Implementar `ExportarReporteImpactoCommand` y `ObtenerExportacionQuery`, verificando la huella, el nombre del archivo, el sello enviado al generador y el `404`.

## 2. Infraestructura

- [x] 2.1 Implementar `GeneradorDocumentoImpacto`, verificando un PDF válido con varias páginas y un Excel con sello, fecha de corte, perfil anonimizado y hojas protegidas.
- [x] 2.2 Crear la migración `ExportacionImpacto` con triggers, verificando contra PostgreSQL 17 el rechazo de `UPDATE`.

## 3. API

- [x] 3.1 Exponer la exportación y la constancia, verificando `400`, `403`, `404` y que la huella de la cabecera coincide con el archivo y con la constancia.

## 4. Verificación y cierre

- [x] 4.1 Ejecutar build Release con `--warnaserror`, `dotnet format --verify-no-changes` y `dotnet test`, con el 100 % en verde.
- [x] 4.2 Declarar el permiso en el estándar, validar con `openspec validate --strict`, crear la bitácora y marcar `HU-33B` y `RF-33` en los roadmaps.
