"""Sincronización aditiva de identidades del fixture en el Keycloak de Compose."""
import json
import urllib.parse
import urllib.request
from uuid import UUID


def prepare(env, fixture):
    base = env["KeycloakAdmin__UrlBase"]
    if not base.startswith("http://localhost:") or not base.removeprefix("http://localhost:").isdigit():
        raise ValueError("La semilla solo admite el Keycloak local.")
    data = urllib.parse.urlencode(dict(client_id="ascenso-plt-admin", grant_type="client_credentials",
        client_secret=env["KeycloakAdmin__ClientSecret"])).encode()
    with urllib.request.urlopen(base+"/realms/ascenso/protocol/openid-connect/token", data, timeout=10) as res:
        token = json.load(res)["access_token"]

    def admin(path, body=None):
        request = urllib.request.Request(base+"/admin/realms/ascenso/"+path,
            None if body is None else json.dumps(body).encode(),
            headers={"Authorization": "Bearer "+token, "Content-Type": "application/json"})
        with urllib.request.urlopen(request, timeout=10) as res:
            return json.load(res) if body is None else None

    client, = admin("clients?clientId=ascenso-web")
    path = f"clients/{client['id']}/protocol-mappers/models"
    existing = {m["config"].get("claim.name"): m for m in admin(path)}
    web = next(c for c in fixture["clients"] if c["clientId"] == "ascenso-web")
    for mapper in web["protocolMappers"]:
        if mapper["name"] in ("email", "preferred_username"):
            current = existing.get(mapper["name"])
            if not current:
                admin(path, mapper)
            elif (current["config"].get("access.token.claim") != "true" or
                  current["config"].get("user.attribute") != mapper["config"]["user.attribute"]):
                raise RuntimeError("Mapper local incompatible: "+mapper["name"]+". Revisa el realm sin borrarlo.")
    users = []
    for user in fixture["users"]:
        name = user["username"]
        if not name.endswith(".local"):
            continue
        result = admin("users?exact=true&username="+urllib.parse.quote(name))
        if len(result) != 1 or not result[0]["enabled"] or result[0].get("email") != user.get("email"):
            print(f"Se omite {name}: identidad local ausente, modificada o inactiva.")
            continue
        person = result[0]
        roles = user.get("realmRoles", [])
        if not roles:
            continue  # lector de convocatorias sin rol, no inventar permisos
        actual = admin(f"users/{person['id']}/role-mappings/realm")
        if roles[0] not in {r["name"] for r in actual}:
            print(f"Se omite {name}: su rol ya no coincide.")
            continue
        users.append(dict(Id=str(UUID(person["id"])), Email=person["email"],
            Nombre=person.get("firstName") or name, Apellido=person.get("lastName") or "Local",
            Rol=roles[0], Programas=person.get("attributes", {}).get("programa_ids", [])))
    env["Desarrollo__UsuariosLocales"] = json.dumps(users)
