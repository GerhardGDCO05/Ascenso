namespace Ascenso.Becas.Application.Excepciones;

/// <summary>
/// Se produce cuando no se puede reservar cupo o presupuesto, o cuando el
/// convenio del programa no está vigente. Expone un código de error estable.
/// </summary>
public sealed class ReservaPresupuestoRechazadaException : AplicacionException
{
    public const string CodigoSinCupoOPresupuesto = "SIN_CUPO_O_PRESUPUESTO";
    public const string CodigoConvenioVencido = "CONVENIO_VENCIDO";

    public ReservaPresupuestoRechazadaException(
        string codigo,
        string mensaje,
        int estadoHttp = 409)
        : base(codigo, estadoHttp, mensaje)
    {
    }

    public static ReservaPresupuestoRechazadaException PorFaltaDeCupoOPresupuesto()
        => new(
            CodigoSinCupoOPresupuesto,
            "El programa no tiene cupo o presupuesto disponible para la oferta.",
            409);

    public static ReservaPresupuestoRechazadaException PorConvenioVencido()
        => new(
            CodigoConvenioVencido,
            "El convenio con la universidad no está vigente para emitir la oferta.",
            422);
}
