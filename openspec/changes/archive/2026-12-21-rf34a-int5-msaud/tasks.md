# Tasks

## 1. Dominio

- [x] 1.1 Implementar `HechoReporteInstitucional` y `TipoHechoReporte`, verificando datos obligatorios por tipo, montos positivos, moneda ISO 4217 y códigos en ambos sentidos.

## 2. Aplicación

- [x] 2.1 Implementar `RegistrarHechoReporteCommandHandler` idempotente, verificando el hecho nuevo, el duplicado y el rechazo sin abrir transacción.
- [x] 2.2 Implementar `ObtenerPanelInstitucionalQuery` y el balance presupuestario, verificando la delegación de filtros, la fecha de corte, el saldo y el porcentaje.

## 3. Infraestructura

- [x] 3.1 Crear la migración `ReporteInstitucional` con triggers y la lectura del panel, verificando contra PostgreSQL 17 los indicadores, los filtros por universidad y carrera, y el rechazo de `UPDATE`.
- [x] 3.2 Implementar `HechoReportableConsumidor`, verificando con el arnés de MassTransit la proyección única y la cola de error para tipos desconocidos.

## 4. API

- [x] 4.1 Exponer `GET /api/v1/reportes/institucional` con el permiso `reportes:leer_institucional`, verificando `401`, `403` y `200` con filtros.

## 5. Verificación y cierre

- [x] 5.1 Ejecutar build Release con `--warnaserror`, `dotnet format --verify-no-changes` y `dotnet test`, con el 100 % en verde.
- [x] 5.2 Documentar `HechoReportable` en `docs/contratos/ms-aud/eventos.md` y el permiso en el estándar.
- [x] 5.3 Validar con `openspec validate --strict`, crear la bitácora y marcar `HU-34A` en los roadmaps.
