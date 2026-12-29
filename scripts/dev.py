"""Arranque integrado local. Solo 'up' ejecuta servicios o migraciones."""
import base64
from datetime import date
import json
import os
from pathlib import Path
import secrets
import shutil
import signal
import subprocess as sp
import sys
import time
import urllib.request

import dev_host
import dev_identity

ROOT = Path(__file__).resolve().parents[1]
STATE = ROOT / ".local/ascenso"
WEB = ROOT / "frontend"
COMPOSE = ["docker", "compose", "--profile", "*"]
INFRA = ["postgres", "postgres-prg", "postgres-pos", "postgres-aud", "rabbitmq", "keycloak", "mailpit"]
# Directorio, nombre .NET, contenedor de base de datos, comprobación de arranque.
APIS = {
    "plt": ("ms-plt", "Plataforma", "postgres", "/health"),
    "aud": ("ms-aud", "Auditoria", "postgres-aud", "/health"),
    "prg": ("ms-prg", "Programas", "postgres-prg", "/api/v1/programas?tamanoPagina=1"),
    "pos": ("ms-postulaciones", "Postulaciones", "postgres-pos", "/swagger/index.html"),
    "bec": ("ms-becas", "Becas", "postgres", "/health/ready"),
}
CLIENTS = {"prg": "Programas", "plt": "Plataforma", "pos": "Postulaciones", "bec": "Becas"}
CONTRACTS = {
    "Programas": "MovimientosPresupuesto CuentaInstitucional PoliticaPausa CalendarioAcademico "
                 "VinculoUniversidad PlanDesembolsos PlanRenovacion VentanaRenovacion "
                 "PeriodoSiguiente PresupuestoRenovacion LiberacionCupoOcupado",
    "Plataforma": "PeriodoPorId ConciliacionOtp",
}
FRONT = "http://localhost:3000"


def output(*cmd):
    return sp.check_output(cmd, encoding="utf-8").strip()


def project(code):
    folder, name, _, _ = APIS[code]
    return ROOT / "Apps/services" / folder / f"Ascenso.{name}.Api"


def settings(services):
    def port(service, target):
        return next(int(p["published"]) for p in services[service]["ports"] if int(p["target"]) == target)

    ports = {"bec": port("api", 8080), "plt": 5170, "web": 3000}
    for code in ("prg", "pos", "aud"):
        ports[code] = port("ms-" + code, 8080)
    all_ports = list(ports.values()) + [int(p["published"]) for s in INFRA for p in services[s]["ports"]]
    if shutil.which("java"):
        all_ports.append(9199)
    if len(all_ports) != len(set(all_ports)):
        raise ValueError("Hay puertos repetidos en la configuración local. Revisa .env.")
    urls = {k: f"http://localhost:{v}" for k, v in ports.items()}
    urls["mailpit"] = f"http://localhost:{port('mailpit', 8025)}"
    kc = f"http://localhost:{port('keycloak', 8080)}"
    issuer = kc + "/realms/ascenso"
    overlay = json.loads((project("bec").parent / "deploy/local/keycloak-overlay.json").read_text(encoding="utf-8-sig"))
    clients = overlay["clients"]
    rabbit = services["rabbitmq"]["environment"]
    user, password = rabbit["RABBITMQ_DEFAULT_USER"], rabbit["RABBITMQ_DEFAULT_PASS"]
    mq = str(port("rabbitmq", 5672))
    envs = {}
    for code, (_, name, db, _) in APIS.items():
        pg = services[db]["environment"]
        database = "ascenso_plataforma" if code == "plt" else pg["POSTGRES_DB"]
        connection = (f"Host=127.0.0.1;Port={port(db, 5432)};Database={database};"
                      f"Username={pg['POSTGRES_USER']};Password={pg['POSTGRES_PASSWORD']}")
        env = envs[code] = {
            "ASPNETCORE_ENVIRONMENT": "Development", "DOTNET_ENVIRONMENT": "Development",
            "ASPNETCORE_URLS": urls[code], "Cors__AllowedOrigins__0": FRONT,
            f"ConnectionStrings__{name}": connection, "Keycloak__Authority": issuer,
            "Keycloak__Issuer": issuer, "Keycloak__RequireHttpsMetadata": "false",
            "Keycloak__Audience": "ascenso-api", "Mensajeria__Habilitada": "true",
        }
        if code in ("prg", "bec"):
            env.update(RabbitMq__Host="127.0.0.1", RabbitMq__Port=mq,
                       RabbitMq__Username=user, RabbitMq__Password=password)
        else:
            prefix = "RabbitMq" if code == "aud" else "Mensajeria"
            env.update({prefix+"__Host": "127.0.0.1", prefix+"__Puerto": mq, prefix+"__Usuario": user,
                        prefix+("__Clave" if code == "aud" else "__Contrasena"): password})
        if code != "aud":
            client = f"ms-{code}-internal"
            env.update(Keycloak__ServiceToken__Authority=issuer, Keycloak__ServiceToken__ClientId=client,
                       Keycloak__ServiceToken__TokenEndpoint=issuer+"/protocol/openid-connect/token",
                       Keycloak__ServiceToken__ClientSecret=clients[client]["secret"])
        if code in ("plt", "pos", "bec"):
            for other, service in CLIENTS.items():
                if other == code:
                    continue
                prefix = ("Clientes" if code == "bec" else "ServiciosExternos") + "__" + service
                env[prefix + ("__BaseUrl" if code == "bec" else "__UrlBase")] = urls[other]
                env[prefix + "__UsaServiceToken"] = "true"
                if code == "plt":
                    env[prefix + "__Habilitado"] = "true"

    fecha = os.environ.get("FECHA_REVISION", "").strip()
    if fecha and date.fromisoformat(fecha).isoformat() != fecha:
        raise ValueError("Usa FECHA_REVISION=AAAA-MM-DD.")
    envs["pos"]["Desarrollo__FechaRevision"] = fecha
    envs["aud"]["Persistencia__MigrarAlIniciar"] = "true"
    envs["prg"].update(ServiciosExternos__PeriodoAcademico__UrlBase=urls["plt"],
                       ServiciosExternos__PeriodoAcademico__UsaServiceToken="true")
    envs["plt"].update(BaseDatos__MigrarAlIniciar="true", Hangfire__Habilitado="true",
                       KeycloakAdmin__Habilitado="true", KeycloakAdmin__UrlBase=kc,
                       KeycloakAdmin__ClientSecret=clients["ascenso-plt-admin"]["secret"],
                       Smtp__Habilitado="true", Smtp__Host="127.0.0.1", Smtp__Puerto=str(port("mailpit", 1025)),
                       Comunicaciones__UrlBaseFrontend=FRONT)
    for index, code in enumerate(("prg", "pos", "bec")):
        envs["plt"][f"Seguridad__ClientesInternosPermitidos__{index}"] = f"ms-{code}-internal"
    envs["bec"].update(Jwt__Authority=issuer, Jwt__Issuer=issuer)
    for service, flags in CONTRACTS.items():
        for flag in flags.split():
            envs["bec"][f"Clientes__{service}__{flag}ContratoConfirmado"] = "true"
    envs["web"] = dict(AUTH_URL=FRONT, AUTH_KEYCLOAK_ISSUER=issuer, AUTH_KEYCLOAK_ID="ascenso-web",
                       MS_PRG_API_URL=urls["prg"], MS_BECAS_API_URL=urls["bec"],
                       MS_POSTULACIONES_API_URL=urls["pos"], MS_PLT_API_URL=urls["plt"], MS_AUD_API_URL=urls["aud"],
                       NEXT_PUBLIC_MS_PLT_HUB_URL=urls["plt"]+"/hubs/consultas",
                       NEXT_PUBLIC_MS_AUD_HUB_URL=urls["aud"]+"/hubs/indicadores-direccion")
    dev_host.storage(envs, services, ROOT)
    return envs, urls, ports


def local_key(filename, variable, configured=None):
    path = STATE / filename
    preferred = os.environ.get(variable) or configured
    if path.exists():
        value = path.read_text(encoding="utf-8-sig").strip()
        if preferred and preferred != value:
            raise ValueError(f"{variable} difiere de la clave conservada en {path}. Revisa antes de continuar.")
    else:
        value = preferred or base64.b64encode(secrets.token_bytes(32)).decode()
    if variable.endswith("_CUENTAS_AES_KEY_B64") and len(base64.b64decode(value, validate=True)) != 32:
        raise ValueError(f"{variable} debe contener 32 bytes en Base64.")
    if not path.exists():
        with path.open("x") as file:
            file.write(value)
        if not preferred and variable.endswith("_CUENTAS_AES_KEY_B64"):
            print(f"Clave nueva para cuentas locales ({filename}). Las cuentas cifradas con otra clave requieren la original.")
    return value


def check_processes(processes):
    for code, child in processes.items():
        if child.poll() is not None:
            raise RuntimeError(f"{code} terminó. Revisa {STATE}/{code}.log")


def wait_http(pending, processes):
    deadline = time.monotonic() + 150
    while pending:
        check_processes(processes)
        for name, url in list(pending.items()):
            try:
                with urllib.request.urlopen(url, timeout=4) as response:
                    if response.status == 200:
                        print(f"  {name} disponible")
                        del pending[name]
            except (OSError, TimeoutError):
                pass
        if time.monotonic() > deadline and pending:
            raise RuntimeError(f"Sin respuesta de {pending}. Revisa los registros en {STATE}.")
        if pending:
            time.sleep(1)


def backup_once(services, folder=None):
    """Conserva una copia inicial de cada base existente antes de migrar."""
    folder = folder or STATE / "respaldo-inicial"
    folder.mkdir(exist_ok=True)
    for code, (_, _, service, _) in APIS.items():
        destination = folder / f"{code}.dump"
        if destination.exists():
            continue
        pg = services[service]["environment"]
        database = "ascenso_plataforma" if code == "plt" else pg["POSTGRES_DB"]
        execute = [*COMPOSE, "exec", "-T", service]
        user = pg["POSTGRES_USER"]
        databases = output(*execute, "psql", "-U", user, "-d", "postgres", "-Atc",
                           "SELECT datname FROM pg_database").splitlines()
        if database not in databases:
            continue
        temp = destination.with_suffix(".partial")
        with temp.open("wb") as dump:
            sp.run([*execute, "pg_dump", "-U", user, "-Fc", "-d", database], stdout=dump, check=True)
        temp.replace(destination)
        print("Respaldo inicial:", destination)


def infrastructure(code):
    return project(code).parent / f"Ascenso.{APIS[code][1]}.Infrastructure"


def check_ef():
    # dotnet resuelve herramientas según el directorio de la migración.
    for code in ("bec", "pos"):
        folder = infrastructure(code)
        manifest = folder.parent / ".config/dotnet-tools.json"
        if not manifest.is_file():
            raise RuntimeError(f"Falta el manifiesto local {manifest}")
        sp.run(["dotnet", "tool", "restore", "--tool-manifest", str(manifest)],
               cwd=folder, check=True)
        print(f"EF de {APIS[code][1]}")
        sp.run(["dotnet", "ef", "--version"], cwd=folder, check=True)


def start(envs, urls, ports, services):
    running = set(output(*COMPOSE, "ps", "--status", "running", "--services").splitlines())
    owned = [s for s in INFRA if s not in running]
    for code, port in ports.items():
        dev_host.check_port(code, port)
    for code in owned:
        for entry in services[code]["ports"]:
            dev_host.check_port(code, int(entry["published"]), entry.get("host_ip"))
    firebase = shutil.which("java") is not None
    if firebase:
        dev_host.executable("npx")
        dev_host.check_port("Firebase Storage", 9199, "127.0.0.1")
    else:
        print("Sin Java: archivos locales en Becas y Postulaciones. PDF de donantes y universidades no disponibles.")
        envs["bec"]["Storage__Provider"] = envs["pos"]["Almacenamiento__Proveedor"] = "Local"
    envs["bec"]["BECAS_CUENTAS_AES_KEY_B64"] = local_key("cuentas.key", "BECAS_CUENTAS_AES_KEY_B64")
    envs["prg"]["PROGRAMAS_CUENTAS_AES_KEY_B64"] = local_key(
        "cuentas-prg.key", "PROGRAMAS_CUENTAS_AES_KEY_B64",
        services["ms-prg"]["environment"].get("PROGRAMAS_CUENTAS_AES_KEY_B64"))
    os.environ.pop("BECAS_CUENTAS_AES_KEY_B64", None)
    os.environ.pop("PROGRAMAS_CUENTAS_AES_KEY_B64", None)
    auth = WEB / ".env.local"
    if not auth.exists() or not any(line.startswith("AUTH_SECRET=") and line.split("=", 1)[1].strip()
                                    for line in auth.read_text(encoding="utf-8-sig").splitlines()):
        envs["web"]["AUTH_SECRET"] = local_key("auth.key", "AUTH_SECRET")
    if not (WEB / ("node_modules/.bin/next.cmd" if dev_host.WINDOWS else "node_modules/.bin/next")).exists():
        sp.run([dev_host.executable("npm"), "ci"], cwd=WEB, check=True)
    for code in APIS:
        print("Compilando", code)
        sp.run(["dotnet", "build", "-c", "Release", "-p:RestoreLockedMode=true", "--verbosity", "quiet"],
               cwd=project(code), check=True)
    processes = {}
    firebase_ready = False

    def launch(code, cmd, cwd):
        with (STATE / f"{code}.log").open("a") as log:
            processes[code] = sp.Popen(cmd, cwd=cwd, env=os.environ | envs.get(code, {}), stdout=log,
                                       stderr=sp.STDOUT, **dev_host.process_options())

    try:
        sp.run([*COMPOSE, "up", "-d", "--no-recreate", "--wait", "--wait-timeout", "180", *INFRA], check=True)
        wait_http({"Keycloak": envs["web"]["AUTH_KEYCLOAK_ISSUER"]+"/.well-known/openid-configuration",
                   "Mailpit": urls["mailpit"]+"/readyz"}, processes)
        backup_once(services)
        fixture = project("bec").parent / "deploy/keycloak/ascenso-realm.json"
        dev_identity.prepare(envs["plt"], json.loads(fixture.read_text(encoding="utf-8")))
        if firebase:
            firebase_dir = STATE.parent / "firebase-emulator"
            web = envs["web"]
            launch("firebase", dev_host.firebase_command(firebase_dir, web["NEXT_PUBLIC_FIREBASE_PROJECT_ID"]), firebase_dir)
            bucket = web["NEXT_PUBLIC_FIREBASE_STORAGE_BUCKET"]
            wait_http({"Firebase": f"http://127.0.0.1:9199/v0/b/{bucket}/o"}, processes)
            firebase_ready = True
        fecha = envs["pos"]["Desarrollo__FechaRevision"]
        if fecha:
            folder = STATE / f"respaldo-revision-{time.time_ns()}"
            backup_once(services, folder)
            print(f"Evaluaciones y ranking en MS-POS desde {fecha} 09:00 (Caracas). Los demás relojes siguen en hora real.")
        # Las otras tres API aplican sus propias migraciones en Development.
        for code in ("bec", "pos"):
            name = APIS[code][1]
            sp.run(["dotnet", "ef", "database", "update", "--no-build", "-c", name+"DbContext",
                    "--configuration", "Release"], cwd=infrastructure(code), env=os.environ | envs[code], check=True)
        for code in APIS:
            path = project(code)
            launch(code, ["dotnet", f"bin/Release/net10.0/{path.name}.dll"], path)
        wait_http({code: urls[code]+spec[3] for code, spec in APIS.items()}, processes)
        launch("web", [dev_host.executable("npm"), "run", "dev", "--", "--hostname", "localhost", "--port", "3000"], WEB)
        wait_http({"frontend": FRONT+"/api/auth/providers"}, processes)
        print(f"Ascenso listo en {FRONT} · correo {urls['mailpit']} · Ctrl+C para detener")
        while True:
            check_processes(processes)
            time.sleep(2)
    finally:
        print("Deteniendo el entorno iniciado por este comando…")
        try:
            if dev_host.WINDOWS and firebase_ready and processes["firebase"].poll() is None:
                dev_host.export_firebase_windows(firebase_dir, web["NEXT_PUBLIC_FIREBASE_PROJECT_ID"])
        finally:
            try:
                dev_host.stop_children(processes)
            finally:
                if owned:
                    sp.run([*COMPOSE, "stop", *owned], check=True)


def main():
    os.chdir(ROOT)
    if sys.argv[1:] not in (["check"], ["up"]):
        raise SystemExit("Uso: python3 scripts/dev.py check|up")
    generate = [sys.executable, "scripts/generar-realm-local.py"]
    sp.run(generate if sys.argv[1] == "up" else generate + ["--check"], check=True)
    for cmd in (["dotnet", "--version"], [dev_host.executable("npm"), "--version"]):
        print(output(*cmd))
    check_ef()
    services = json.loads(output(*COMPOSE, "config", "--format", "json"))["services"]
    envs, urls, ports = settings(services)
    for code, url in urls.items():
        print(code, url)
    if sys.argv[1] == "check":
        if not shutil.which("java"):
            print("Sin Java se usará almacenamiento local. Los PDF de donantes y universidades requieren el emulador.")
        else:
            dev_host.executable("npx")
            print("Firebase Storage en 127.0.0.1:9199. Proveedor de las API:", envs["bec"]["Storage__Provider"])
        print("Configuración validada sin iniciar servicios.")
        return
    os.umask(0o077)
    STATE.mkdir(mode=0o700, parents=True, exist_ok=True)
    with (STATE / "dev.lock").open("a+b") as lock:
        lock.seek(0)
        dev_host.lock_instance(lock)
        def shutdown(signum, frame):
            raise KeyboardInterrupt

        signal.signal(signal.SIGTERM, shutdown)
        if hasattr(signal, "SIGHUP"):
            signal.signal(signal.SIGHUP, shutdown)
        start(envs, urls, ports, services)


if __name__ == "__main__":
    try:
        main()
    except KeyboardInterrupt:
        pass
    except (OSError, ValueError, RuntimeError, sp.SubprocessError) as error:
        raise SystemExit(str(error)) from None
