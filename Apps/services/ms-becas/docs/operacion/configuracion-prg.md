# Configuración de MS-PRG requerida por MS-BEC

Este procedimiento atiende una emisión bloqueada porque MS-PRG no devuelve la
configuración oficial. Conforme a DEC-08, MS-BEC consulta por REST
`GET /internal/v1/programas/{id}/condiciones?carreraId=&periodoId=` y no
mantiene tablas espejo de programa, arancel o convenio.

## Señal observable

El medidor `Ascenso.Becas` expone el contador
`becas.configuracion_faltante{recurso="programa|costo_matricula|convenio"}`.
El exportador Prometheus lo normaliza como `becas_configuracion_faltante_total`.
`programa` indica una respuesta ausente o una configuración de programa
incompleta; `costo_matricula` y `convenio` indican datos inválidos de esos
componentes. Un fallo de red o un timeout se informa como dependencia no
disponible y no se resuelve repitiendo eventos.

La alerta puede usar la siguiente regla. Es una advertencia porque la emisión
se bloquea antes de reservar presupuesto o crear la beca:

```yaml
groups:
  - name: ms-bec-configuracion
    rules:
      - alert: BecasConfiguracionPrgFaltante
        expr: |
          sum by (recurso) (
            increase(becas_configuracion_faltante_total{
              recurso=~"programa|costo_matricula|convenio"
            }[10m])
          ) > 0
        for: 5m
        labels:
          severity: warning
          servicio: ms-bec
        annotations:
          summary: MS-BEC bloqueó emisiones por configuración faltante de MS-PRG
          description: Revisar la respuesta REST oficial y el correlationId.
```

## Diagnóstico

1. Obtener el `correlationId`, `programaBecaId`, `carreraId`,
   `periodoAcademicoId` y `universidadAliadaId` de la operación rechazada.
2. Consultar la ruta interna de MS-PRG con un token de servicio y la misma
   correlación. Revisar que la respuesta incluya `codigo`, `nombre`,
   `duracionPeriodos`, `permiteAcumulacion`, `requiereCompromisoFirmado`,
   `estado`, `politicaCobertura`, `condicionesPermanencia`, `costoMatricula`
   y `convenio`, además de identificadores coherentes con la postulación.
3. Verificar programa activo/configurado, costo positivo y vigente para el
   periodo, convenio vigente para la universidad, duración mayor que cero y
   política de cobertura válida. El contrato esperado está en
   `docs/contratos/ms-bec/identidad-integraciones.md`.
4. Distinguir la causa: configuración inexistente o incompleta produce
   `422 CONFIGURACION_PROGRAMA_NO_DISPONIBLE`; convenio vencido produce
   `422 CONVENIO_VENCIDO`; timeout, respuesta malformada o identificadores
   incompatibles producen `503 DEPENDENCIA_NO_DISPONIBLE`.
5. Si MS-PRG responde correctamente pero MS-BEC falla, comparar la respuesta
   con el contrato y revisar los logs de ambas solicitudes con el mismo
   `correlationId`. No insertar datos en la base de MS-BEC.

## Recuperación

Solicitar al equipo de MS-PRG que corrija el dato de origen o restablezca el
endpoint. Reintentar la emisión con su misma `Idempotency-Key` después de
comprobar si ya existe una intención de emisión, una reserva o una oferta para
esa postulación; el job de reconciliación debe poder terminar la intención
existente. Registrar el código remoto, el `correlationId` y el resultado del
reintento. La reemisión de eventos de catálogo no repara este flujo.

La ruta y su esquema aún requieren aceptación por MS-PRG. Su API actual no
expone el contrato interno del DDD; los stubs locales solo verifican MS-BEC.
