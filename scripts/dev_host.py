"""Recursos de desarrollo locales, sin depender de una shell POSIX."""
import errno
import json
import os
import re
import shutil
import signal
import socket
import subprocess as sp
import time

WINDOWS = os.name == "nt"
FIREBASE_TOOLS = "firebase-tools@14.12.0"


def lock_instance(file):
    if WINDOWS:
        import msvcrt
        msvcrt.locking(file.fileno(), msvcrt.LK_NBLCK, 1)
    else:
        import fcntl
        fcntl.flock(file, fcntl.LOCK_EX | fcntl.LOCK_NB)


def executable(name):
    path = shutil.which(name + ".cmd" if WINDOWS and name in ("npm", "npx") else name)
    if not path:
        raise RuntimeError(f"No se encontró {name} en PATH.")
    return path


def process_options():
    return {"creationflags": sp.CREATE_NEW_PROCESS_GROUP} if WINDOWS else {"start_new_session": True}


def stop_children(processes):
    for code, child in reversed(list(processes.items())):
        try:
            if WINDOWS:
                if child.poll() is None:
                    child.send_signal(signal.CTRL_BREAK_EVENT)
            else:
                os.killpg(child.pid, signal.SIGINT if code == "firebase" else signal.SIGTERM)
        except OSError:
            pass
    for code, child in processes.items():
        try:
            child.wait(timeout=60 if code == "firebase" else 20)
        except sp.TimeoutExpired:
            if WINDOWS:
                sp.run(["taskkill", "/PID", str(child.pid), "/T", "/F"], check=False)
            else:
                os.killpg(child.pid, signal.SIGKILL)
            child.wait(timeout=10)


def check_port(code, port, binding=None):
    hosts = [binding] if binding and binding not in ("0.0.0.0", "::") else ["0.0.0.0", "::"]
    for host in hosts:
        family = socket.AF_INET6 if ":" in host else socket.AF_INET
        try:
            with socket.socket(family, socket.SOCK_STREAM) as sock:
                if family == socket.AF_INET6:
                    sock.setsockopt(socket.IPPROTO_IPV6, socket.IPV6_V6ONLY, 1)
                if WINDOWS:
                    sock.setsockopt(socket.SOL_SOCKET, socket.SO_EXCLUSIVEADDRUSE, 1)
                else:
                    # TCP puede conservar conexiones en TIME_WAIT tras Ctrl+C. Probar también
                    # listen impide confundir un puerto compartible con uno libre para servir.
                    sock.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1)
                sock.bind((host, port))
                sock.listen(1)
        except OSError as error:
            if family == socket.AF_INET6 and error.errno in (errno.EAFNOSUPPORT, errno.EADDRNOTAVAIL):
                continue
            raise RuntimeError(f"Puerto {host}:{port} no disponible ({code}). No se detuvo ningún proceso.") from error


def storage(envs, services, root):
    api = services["api"]["environment"]
    project = os.getenv("NEXT_PUBLIC_FIREBASE_PROJECT_ID") or "ascenso-dev-6def3"
    bucket = api.get("Storage__Firebase__Bucket") or os.getenv("NEXT_PUBLIC_FIREBASE_STORAGE_BUCKET") or project+".firebasestorage.app"
    # Compose usa Local como valor implícito. Respetar la selección explícita del usuario.
    provider = os.getenv("STORAGE_PROVIDER") or api.get("Storage__Provider") or "Local"
    env_file = root / ".env"
    explicit = os.getenv("STORAGE_PROVIDER") or (env_file.is_file() and re.search(
        r"(?m)^\s*(?:export\s+)?STORAGE_PROVIDER\s*=", env_file.read_text(encoding="utf-8-sig")))
    if not explicit:
        # Un cambio implícito de proveedor dejaría sin lectura las cartas y solicitudes anteriores.
        carpetas = ("ms-becas/Ascenso.Becas.Api/almacenamiento",
                    "ms-postulaciones/Ascenso.Postulaciones.Api/almacenamiento-postulaciones")
        anteriores = any(p.is_file() for ruta in carpetas for p in (root/"Apps/services"/ruta).rglob("*"))
        provider = "Local" if anteriores else "Firebase"
        if anteriores:
            print("Se conserva el almacenamiento local de las API porque existen archivos anteriores.")
    if not re.fullmatch(r"[a-z][a-z0-9-]{0,61}[a-z0-9]", project) or not re.fullmatch(r"[A-Za-z0-9_.-]+", bucket):
        raise ValueError("Proyecto o bucket de Firebase inválido.")
    if provider.lower() not in ("local", "firebase"):
        raise ValueError("STORAGE_PROVIDER debe ser Local o Firebase.")
    host = "127.0.0.1:9199"
    envs["web"].update(NEXT_PUBLIC_FIREBASE_PROJECT_ID=project,
        NEXT_PUBLIC_FIREBASE_API_KEY=os.getenv("NEXT_PUBLIC_FIREBASE_API_KEY") or "local-only",
        NEXT_PUBLIC_FIREBASE_APP_ID=os.getenv("NEXT_PUBLIC_FIREBASE_APP_ID") or "1:123456789:web:ascenso",
        NEXT_PUBLIC_FIREBASE_AUTH_DOMAIN=project+".firebaseapp.com",
        NEXT_PUBLIC_FIREBASE_STORAGE_BUCKET=bucket, NEXT_PUBLIC_FIREBASE_STORAGE_EMULATOR_HOST=host)
    for code, prefix, key in (("bec", "Storage", "Provider"), ("pos", "Almacenamiento", "Proveedor")):
        envs[code][prefix+"__"+key] = provider
        for field, value in (("Bucket", bucket), ("EmulatorHost", host), ("EmulatorPublicHost", host)):
            envs[code][prefix+"__Firebase__"+field] = value


def firebase_command(folder, project):
    folder.mkdir(parents=True, exist_ok=True)
    config = {"storage": {"rules": "ascenso.rules"}, "emulators": {
        "storage": {"host": "127.0.0.1", "port": 9199}, "ui": {"enabled": False}}}
    (folder/"ascenso.json").write_text(json.dumps(config), encoding="utf-8")
    (folder/"ascenso.rules").write_text("""rules_version = '2';
service firebase.storage {
  match /b/{bucket}/o {
    match /{allPaths=**} {
      allow read: if true;
      allow write: if request.resource == null || (request.resource.size < 10 * 1024 * 1024
                     && request.resource.contentType == 'application/pdf');
    }
  }
}
""", encoding="utf-8")
    # En POSIX el nombre se reserva al arrancar, pero la exportación ocurre al cerrar.
    metadata = max(folder.glob("datos-*/firebase-export-metadata.json"),
                   key=lambda p: (p.stat().st_mtime_ns, p.parent.name), default=None)
    command = [executable("npx"), "--yes", FIREBASE_TOOLS, "emulators:start",
               "--config", "ascenso.json", "--only", "storage", "--project", project]
    if not WINDOWS:
        command.extend(["--export-on-exit", str(folder / f"datos-{time.time_ns()}")])
    if metadata is not None:
        command.extend(["--import", metadata.parent.name if WINDOWS else str(metadata.parent)])
    return command


def export_firebase_windows(folder, project):
    # Firebase CLI no procesa CTRL_BREAK_EVENT como SIGINT en Windows.
    destino = f"datos-{time.time_ns()}"
    sp.run([executable("npx"), "--yes", FIREBASE_TOOLS, "emulators:export", destino,
            "--config", "ascenso.json", "--only", "storage", "--project", project],
           cwd=folder, check=True, timeout=90)
    if not (folder / destino / "firebase-export-metadata.json").is_file():
        raise RuntimeError("No se pudo comprobar la exportación de Firebase Storage.")
