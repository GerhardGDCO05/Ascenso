namespace Ascenso.Programas.Domain.Excepciones;

public sealed class PlanDesembolsosInvalidoException : DomainException
{
    public const string CodigoError = "PLAN_DESEMBOLSOS_INVALIDO";

    public PlanDesembolsosInvalidoException(string detalle)
        : base(CodigoError, 400, detalle)
    {
    }
}
