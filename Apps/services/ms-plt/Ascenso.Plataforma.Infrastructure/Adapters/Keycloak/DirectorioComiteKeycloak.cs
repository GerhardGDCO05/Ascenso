using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Plataforma.Application.Identidad.Servicios;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Identidad.Enums;
using Ascenso.Plataforma.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Plataforma.Infrastructure.Adapters.Keycloak;

internal sealed class DirectorioComiteKeycloak(HttpClient cliente, OpcionesKeycloakAdmin opciones, PlataformaDbContext db)
    : IDirectorioComite
{
    private sealed record Cuenta(Guid Id, bool Enabled, string Username, string? FirstName, string? LastName,
        string? Email, Dictionary<string, string[]>? Attributes);

    public async Task<IReadOnlyList<PersonaComiteDto>> ConsultarAsync(Guid programaId, string? documento, CancellationToken ct)
    {
        if (!opciones.Habilitado)
        {
            throw new DependenciaNoDisponibleException();
        }

        try
        {
            var token = await KeycloakAdminHttpHelper.ObtenerTokenAdminAsync(cliente, opciones, ct);
            var personas = new Dictionary<Guid, PersonaComiteDto>();
            await AgregarRolAsync("MIEMBRO_COMITE", true);
            await AgregarRolAsync("COORDINADOR_PROGRAMA", false);

            var sujetos = personas.Keys.Select(id => id.ToString()).ToArray();
            var locales = await db.Usuarios.AsNoTracking()
#pragma warning disable CA1304, CA1311 // PostgreSQL traduce ToLower() a lower() para los UUID almacenados como texto.
                .Where(u => u.KeycloakSubjectId != null && sujetos.Contains(u.KeycloakSubjectId.ToLower()))
#pragma warning restore CA1304, CA1311
                .Select(u => new
                {
                    u.KeycloakSubjectId,
                    u.Estado,
                    u.Persona.Nombres,
                    u.Persona.Apellidos,
                    Coincide = documento != null && u.Persona.NumeroDocumento == documento
                }).ToListAsync(ct);
            var visibles = string.IsNullOrEmpty(documento) ? personas : new Dictionary<Guid, PersonaComiteDto>();
            foreach (var local in locales)
            {
                var id = Guid.Parse(local.KeycloakSubjectId!);
                if (local.Estado != EstadoUsuario.Activo)
                {
                    visibles.Remove(id);
                }
                else if (string.IsNullOrEmpty(documento) || local.Coincide)
                {
                    visibles[id] = personas[id] with { Nombre = $"{local.Nombres} {local.Apellidos}".Trim() };
                }
            }

            return visibles.Values.OrderBy(p => p.Nombre).ToList();

            async Task AgregarRolAsync(string rol, bool evaluador)
            {
                const int tamano = 100;
                for (var inicio = 0; ; inicio += tamano)
                {
                    var ruta = $"admin/realms/{Uri.EscapeDataString(opciones.Realm)}/roles/{rol}/users?briefRepresentation=false&first={inicio}&max={tamano}";
                    using var peticion = KeycloakAdminHttpHelper.CrearPeticion(HttpMethod.Get, ruta, token);
                    using var respuesta = await cliente.SendAsync(peticion, ct);
                    KeycloakAdminHttpHelper.AsegurarRespuestaExitosa(respuesta, "consultar el directorio de comités");
                    var pagina = await respuesta.Content.ReadFromJsonAsync<Cuenta[]>(ct)
                        ?? throw new DependenciaNoDisponibleException();
                    foreach (var cuenta in pagina)
                    {
                        if (!cuenta.Enabled || cuenta.Id == Guid.Empty || string.IsNullOrWhiteSpace(cuenta.Username)
                            || cuenta.Attributes?.TryGetValue("programa_ids", out var programas) != true
                            || programas is null || !programas.Any(p => Guid.TryParse(p, out var id) && id == programaId))
                        {
                            continue;
                        }

                        var nombre = $"{cuenta.FirstName} {cuenta.LastName}".Trim();
                        personas.TryAdd(cuenta.Id, new PersonaComiteDto(cuenta.Id,
                            nombre.Length == 0 ? cuenta.Username : nombre, cuenta.Username, cuenta.Email, evaluador));
                    }

                    if (pagina.Length < tamano)
                    {
                        return;
                    }
                }
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException || (ex is OperationCanceledException && !ct.IsCancellationRequested))
        {
            throw new DependenciaNoDisponibleException();
        }
    }
}
