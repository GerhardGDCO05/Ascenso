using Ascenso.Programas.Application.Convocatorias.Abstracciones;
using Ascenso.Programas.Application.Programas.Abstracciones;
using Ascenso.Programas.Application.Programas.DTOs;
using Ascenso.Programas.Domain.Enums;
using Ascenso.Programas.Domain.Excepciones;

namespace Ascenso.Programas.Application.Programas.Consultas.ObtenerCuentaInstitucionalInterna;

public sealed class ObtenerCuentaInstitucionalInternaQueryHandler(
    IProgramaInternoReader programas, IMatriculaInstitucionalReader matriculas, IRelojConvocatorias reloj)
{
    public async Task<CuentaInstitucionalInternaDto> HandleAsync(
        ObtenerCuentaInstitucionalInternaQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        var (programaId, periodoId, costoId) = query;
        if (programaId == Guid.Empty || periodoId == Guid.Empty || costoId == Guid.Empty)
        {
            throw new ArgumentException("El programa, el período y la matrícula son obligatorios.", nameof(query));
        }

        var datos = await programas.ObtenerDatosPlanDesembolsosAsync(programaId, periodoId, cancellationToken)
            ?? throw new ProgramaBecaNoEncontradoException(programaId);
        if (datos.Programa.Estado != EstadoProgramaBeca.Activo)
        {
            throw new ProgramaBecaInactivoException(programaId, datos.Programa.Estado);
        }

        var plan = datos.Plan;
        if (plan is null || !plan.Activo || plan.Cuotas.Count == 0
            || plan.ProgramaBecaId != programaId || plan.PeriodoAcademicoId != periodoId
            || plan.Destinatario != DestinatarioPago.Institucion
            || (plan.CostoMatriculaReferenciaId.HasValue && plan.CostoMatriculaReferenciaId != costoId))
        {
            throw new CuentaInstitucionalNoDisponibleException();
        }

        var carreraId = await matriculas.ObtenerCarreraAsync(costoId, cancellationToken)
            ?? throw new CuentaInstitucionalNoDisponibleException();
        var condiciones = await programas.ObtenerDatosCondicionesAsync(programaId, carreraId, periodoId, cancellationToken)
            ?? throw new CuentaInstitucionalNoDisponibleException();
        var (programa, universidad, carrera, costo) = condiciones;
        var ahora = reloj.Ahora;
        if (programa.Id != programaId || programa.Estado != EstadoProgramaBeca.Activo
            || carrera is null || !carrera.Activa || carrera.Id != carreraId
            || costo is null || costo.Id != costoId || costo.CarreraElegibleId != carreraId
            || costo.Estado != EstadoVersionCosto.Vigente
            || !Guid.TryParse(costo.PeriodoAcademicoId, out var periodo) || periodo != periodoId
            || costo.FechaVigenciaDesde > ahora || costo.FechaVigenciaHasta <= ahora
            || universidad is null || universidad.Id != carrera.UniversidadAliadaId
            || universidad.Estado != EstadoUniversidad.Activa
            || !universidad.TieneConvenioVigente(DateOnly.FromDateTime(ahora.UtcDateTime))
            || programa.CriteriosElegibilidad is not { } criterios
            || !criterios.UniversidadesElegiblesIds.Contains(universidad.Id)
            || !criterios.CarrerasElegiblesIds.Contains(carreraId)
            || universidad.CuentaBancariaInstitucional is not { } cuenta
            || !EsFormatoCompatible(cuenta.NumeroCuentaCifrado))
        {
            throw new CuentaInstitucionalNoDisponibleException();
        }

        return new CuentaInstitucionalInternaDto(programaId, periodoId, costoId, universidad.Id, true,
            cuenta.NumeroCuentaCifrado);
    }

    // El proveedor transporta el sobre existente. No cifra de nuevo ni comparte claves.
    private static bool EsFormatoCompatible(string valor)
    {
        if (string.IsNullOrWhiteSpace(valor) || valor.Any(char.IsWhiteSpace))
        {
            return false;
        }

        var partes = valor.Split(':');
        if (partes.Length != 4 || partes[0] != "v1")
        {
            return false;
        }

        try
        {
            return Convert.FromBase64String(partes[1]).Length == 12
                && Convert.FromBase64String(partes[2]).Length == 16
                && Convert.FromBase64String(partes[3]).Length > 0;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
