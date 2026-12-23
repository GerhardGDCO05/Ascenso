# Tasks

## 1. Dominio y aplicación

- [x] 1.1 Implementar los objetos de valor, `ConsolidadorPaqueteAuditoria` y `ExportacionAuditoriaExterna`, verificando los totales, el neto por beca, las sumas que no cuadran, el segundo factor y la plantilla inactiva.
- [x] 1.2 Implementar `GenerarPaqueteAuditoriaCommand` y `ObtenerPaqueteAuditoriaQuery`, verificando la huella, que sin segundo factor no se leen datos y que con sumas que no cuadran no se registra nada.

## 2. Infraestructura

- [x] 2.1 Implementar `GeneradorPaqueteAuditoria`, verificando el contenido según la plantilla, las sumas releídas, las huellas del manifiesto, el PDF y el Excel protegido.
- [x] 2.2 Implementar `PaqueteAuditoriaLectura` y la migración `PaquetesAuditoriaExterna`, verificando contra PostgreSQL 17 los filtros por programa y universidad y el rechazo de `UPDATE`.
- [x] 2.3 Extraer `LienzoPdf` y registrar en él la fuente embebida, verificando que el PDF del paquete se genera sin haber usado antes el generador de `HU-33B`.

## 3. API, verificación y cierre

- [x] 3.1 Exponer el paquete y la constancia, verificando `200`, `401 SEGUNDO_FACTOR_REQUERIDO` y `404`.
- [x] 3.2 Ejecutar build Release con `--warnaserror`, `dotnet format --verify-no-changes` y `dotnet test` dos veces, con el 100 % en verde.
- [x] 3.3 Validar con `openspec validate --strict`, crear la bitácora y marcar `HU-36B` y `RF-36` en los roadmaps.
