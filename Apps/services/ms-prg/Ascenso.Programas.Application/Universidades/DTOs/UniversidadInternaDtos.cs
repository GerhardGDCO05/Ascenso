namespace Ascenso.Programas.Application.Universidades.DTOs;

public sealed record CarreraInternaCatalogoDto(
    Guid Id,
    string Nombre,
    bool Activa);

public sealed record UniversidadInternaCatalogoDto(
    Guid Id,
    string Nombre,
    string Estado,
    bool TieneConvenioVigente,
    IReadOnlyList<CarreraInternaCatalogoDto> Carreras);
