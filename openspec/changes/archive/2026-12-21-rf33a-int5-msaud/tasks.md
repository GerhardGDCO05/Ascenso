# Tasks

## 1. Dominio

- [x] 1.1 Ampliar `HechoReporteInstitucional` con donante, rango y promedio, verificando los datos obligatorios por tipo, la escala de 0 a 20 y el rechazo de un rango con monto.
- [x] 1.2 Implementar `ConsentimientoDatosBecario`, verificando el alcance obligatorio, la revocación solo por el titular y el rechazo de una segunda revocación.
- [x] 1.3 Implementar `GeneradorReporteImpacto`, verificando la consolidación, la agrupación en `OTROS`, el promedio oculto y los casos solo con consentimiento.

## 2. Aplicación

- [x] 2.1 Implementar otorgar, revocar y listar consentimientos, verificando beca ajena, duplicado y no encontrado.
- [x] 2.2 Implementar `ObtenerReporteImpactoDonanteQuery`, verificando los consentimientos del donante y la fecha de corte.

## 3. Infraestructura

- [x] 3.1 Crear la migración `ImpactoDonante` con el trigger de protección, verificando contra PostgreSQL 17 el reporte, el índice único y el rechazo de `UPDATE` y `DELETE`.
- [x] 3.2 Ampliar `HechoReportable` y su consumidor, verificando con el arnés de MassTransit la proyección de los campos nuevos.

## 4. API

- [x] 4.1 Exponer el reporte y los consentimientos con PBAC, verificando `403`, `200`, `201`, `204` y `409`.

## 5. Verificación y cierre

- [x] 5.1 Ejecutar build Release con `--warnaserror`, `dotnet format --verify-no-changes` y `dotnet test`, con el 100 % en verde.
- [x] 5.2 Documentar el contrato y los permisos.
- [x] 5.3 Validar con `openspec validate --strict`, crear la bitácora y marcar `HU-33A` en los roadmaps.
