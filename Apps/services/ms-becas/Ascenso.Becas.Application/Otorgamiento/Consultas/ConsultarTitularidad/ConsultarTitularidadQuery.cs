using Ascenso.Becas.Application.Despacho;
using Ascenso.Becas.Application.Otorgamiento.Puertos;

namespace Ascenso.Becas.Application.Otorgamiento.Consultas.ConsultarTitularidad;

public sealed record TitularidadBecaDto(bool Existe, bool EsTitular, Guid ProgramaId);

public sealed record ConsultarTitularidadQuery(Guid BecaId, Guid? PostulanteId) : IQuery<TitularidadBecaDto>;

public sealed class ConsultarTitularidadHandler(IConsultasBeca consultas)
    : IQueryHandler<ConsultarTitularidadQuery, TitularidadBecaDto>
{
    public async Task<TitularidadBecaDto> HandleAsync(ConsultarTitularidadQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        var beca = await consultas.ObtenerRecursoBecaAsync(query.BecaId, cancellationToken);
        if (beca is null)
            return new(false, false, Guid.Empty);

        // El sub de Keycloak y el identificador académico son identidades distintas.
        var titular = query.PostulanteId is Guid id && id != Guid.Empty && id == beca.PostulanteEstudianteId;
        return new(true, titular, titular ? beca.ProgramaBecaId : Guid.Empty);
    }
}
