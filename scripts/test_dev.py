"""Pruebas del lanzador sin conexiones, procesos de aplicación ni bases reales."""
import json
from pathlib import Path
import tempfile
import unittest
from unittest.mock import MagicMock, Mock, patch
import io
import socket
import sys

import dev


class DevTests(unittest.TestCase):
    def test_ef_restaura_y_verifica_ambos_manifiestos(self):
        with patch.object(dev.sp, "run") as run:
            dev.check_ef()
            self.assertEqual(run.call_count, 4)
            for index, code in enumerate(("bec", "pos")):
                restore, verify = run.call_args_list[index*2:index*2+2]
                folder = dev.infrastructure(code)
                self.assertEqual(restore.args[0], ["dotnet", "tool", "restore", "--tool-manifest",
                    str(folder.parent / ".config/dotnet-tools.json")])
                self.assertEqual(restore.kwargs["cwd"], folder)
                self.assertEqual(verify.kwargs["cwd"], folder)
                self.assertEqual(verify.args[0], ["dotnet", "ef", "--version"])

    def setUp(self):
        self.services = json.loads(dev.output(*dev.COMPOSE, "config", "--format", "json"))["services"]
        self.envs, self.urls, self.ports = dev.settings(self.services)

    def test_fecha_revision_es_opcional_y_exclusiva_de_pos(self):
        with patch.dict(dev.os.environ, {"FECHA_REVISION": "2027-01-01"}):
            envs, _, _ = dev.settings(self.services)
            self.assertEqual(envs["pos"]["Desarrollo__FechaRevision"], "2027-01-01")
            self.assertTrue(all("Desarrollo__FechaRevision" not in env for k, env in envs.items() if k != "pos"))
        with patch.dict(dev.os.environ, {"FECHA_REVISION": "2027-02-30"}):
            with self.assertRaises(ValueError):
                dev.settings(self.services)

    def test_conexiones_reales(self):
        for code, service in dev.CLIENTS.items():
            if code != "bec":
                self.assertEqual(self.envs["bec"][f"Clientes__{service}__BaseUrl"], self.urls[code])
                self.assertEqual(self.envs["bec"][f"Clientes__{service}__UsaServiceToken"], "true")
        self.assertEqual(self.envs["prg"]["ServiciosExternos__PeriodoAcademico__UrlBase"], self.urls["plt"])
        self.assertEqual(self.envs["prg"]["ServiciosExternos__PeriodoAcademico__UsaServiceToken"], "true")
        for code, key in (("bec", "BECAS"), ("pos", "POSTULACIONES"), ("prg", "PRG"),
                          ("aud", "AUD"), ("plt", "PLT")):
            self.assertEqual(self.envs["web"][f"MS_{key}_API_URL"], self.urls[code])

    def test_rechaza_puertos_duplicados(self):
        self.services["ms-aud"]["ports"][0]["published"] = str(self.ports["pos"])
        with self.assertRaises(ValueError):
            dev.settings(self.services)

    def test_detecta_puerto_reservado_para_firebase(self):
        self.services["ms-aud"]["ports"][0]["published"] = "9199"
        with patch.object(dev.shutil, "which", return_value="java"), self.assertRaises(ValueError):
            dev.settings(self.services)

    def test_ctrl_c_conserva_servicios_previos_y_volumenes(self):
        with (tempfile.TemporaryDirectory() as folder, patch.object(dev, "STATE", Path(folder)),
              patch.dict(dev.os.environ, {"BECAS_CUENTAS_AES_KEY_B64": "", "PROGRAMAS_CUENTAS_AES_KEY_B64": ""}),
              patch.object(dev, "output", return_value="postgres\nkeycloak"),
              patch.object(dev.dev_identity, "prepare"), patch.object(dev.dev_host, "check_port") as check,
              patch.object(dev.dev_host, "firebase_command", return_value=["npx"]),
              patch.object(dev.dev_host, "export_firebase_windows"),
              patch.object(dev.shutil, "which", side_effect=lambda name: name),
              patch.object(dev, "wait_http"),
              patch.object(dev.sp, "run") as run, patch.object(dev.sp, "Popen") as launch,
              patch.object(dev.dev_host, "stop_children"), patch.object(dev, "backup_once") as backup,
              patch.object(dev.time, "sleep", side_effect=KeyboardInterrupt)):
            launch.return_value.poll.return_value = None
            with self.assertRaises(KeyboardInterrupt):
                dev.start(self.envs, self.urls, self.ports, self.services)
            self.assertEqual(launch.call_count, 7)
            self.assertTrue({"postgres-aud", "rabbitmq", "Firebase Storage", "web", "plt"}
                            <= {c.args[0] for c in check.call_args_list})
            self.assertFalse({"postgres", "keycloak"} & {c.args[0] for c in check.call_args_list})
            backup.assert_called_once()
            commands = [call.args[0] for call in run.call_args_list]
            up = next(cmd for cmd in commands if "up" in cmd)
            self.assertIn("--no-recreate", up)
            self.assertNotIn("dev-stubs", up)
            self.assertIn("stop", commands[-1])
            self.assertNotIn("postgres", commands[-1])
            self.assertNotIn("keycloak", commands[-1])
            self.assertFalse(any("down" in cmd for cmd in commands))
            self.assertEqual(dev.local_key("cuentas.key", "BECAS_CUENTAS_AES_KEY_B64"),
                             self.envs["bec"]["BECAS_CUENTAS_AES_KEY_B64"])
            self.assertEqual(dev.local_key("cuentas-prg.key", "PROGRAMAS_CUENTAS_AES_KEY_B64"),
                             self.envs["prg"]["PROGRAMAS_CUENTAS_AES_KEY_B64"])

    def test_puerto_infra_ocupado_impide_compilacion(self):
        def comprobar(nombre, *args):
            if nombre == "mailpit":
                raise RuntimeError("ocupado")
        with (patch.object(dev, "output", return_value=""),
              patch.object(dev.dev_host, "check_port", side_effect=comprobar),
              patch.object(dev.sp, "run") as run):
            with self.assertRaisesRegex(RuntimeError, "ocupado"):
                dev.start(self.envs, self.urls, self.ports, self.services)
            run.assert_not_called()

    def test_proveedor_para_instalacion_nueva_o_con_documentos_previos(self):
        with tempfile.TemporaryDirectory() as folder, patch.dict(dev.os.environ, {}, clear=True):
            root = Path(folder)
            dev.dev_host.storage(self.envs, self.services, root)
            self.assertEqual(self.envs["pos"]["Almacenamiento__Proveedor"], "Firebase")
            self.assertEqual(self.envs["bec"]["Storage__Provider"], "Firebase")
            self.assertEqual(self.envs["web"]["NEXT_PUBLIC_FIREBASE_STORAGE_EMULATOR_HOST"], "127.0.0.1:9199")
            self.assertEqual(self.envs["pos"]["Almacenamiento__Firebase__Bucket"],
                             self.envs["bec"]["Storage__Firebase__Bucket"])
            archivo = root / "Apps/services/ms-becas/Ascenso.Becas.Api/almacenamiento/carta.pdf"
            archivo.parent.mkdir(parents=True)
            archivo.touch()
            dev.dev_host.storage(self.envs, self.services, root)
            self.assertEqual(self.envs["bec"]["Storage__Provider"], "Local")
            dev.os.environ["STORAGE_PROVIDER"] = "Firebase"
            dev.dev_host.storage(self.envs, self.services, root)
            self.assertEqual(self.envs["pos"]["Almacenamiento__Proveedor"], "Firebase")
            dev.os.environ["STORAGE_PROVIDER"] = "Local"
            dev.dev_host.storage(self.envs, self.services, root)
            self.assertEqual(self.envs["bec"]["Storage__Provider"], "Local")


class HostTests(unittest.TestCase):
    def test_claves_aisladas_persistentes_y_validadas(self):
        with (tempfile.TemporaryDirectory() as folder, patch.object(dev, "STATE", Path(folder)),
              patch.dict(dev.os.environ, {}, clear=True)):
            clave = dev.local_key("cuentas-prg.key", "PROGRAMAS_CUENTAS_AES_KEY_B64")
            self.assertNotEqual(clave, dev.local_key("cuentas.key", "BECAS_CUENTAS_AES_KEY_B64"))
            self.assertEqual(clave, dev.local_key("cuentas-prg.key", "PROGRAMAS_CUENTAS_AES_KEY_B64"))
            dev.os.environ["PROGRAMAS_CUENTAS_AES_KEY_B64"] = "AQID"
            with self.assertRaises(ValueError):
                dev.local_key("cuentas-prg.key", "PROGRAMAS_CUENTAS_AES_KEY_B64")
            with self.assertRaises(ValueError):
                dev.local_key("invalida.key", "PROGRAMAS_CUENTAS_AES_KEY_B64")
            self.assertFalse((Path(folder) / "invalida.key").exists())

    def test_reimporta_exportacion_anterior_sin_sobrescribirla(self):
        with (tempfile.TemporaryDirectory() as folder, patch.object(dev.dev_host, "WINDOWS", False),
              patch.object(dev.dev_host, "executable", return_value="npx")):
            root = Path(folder)
            cmd = dev.dev_host.firebase_command(root, "demo-ascenso")
            self.assertNotIn("--import", cmd)
            export = Path(cmd[cmd.index("--export-on-exit")+1])
            export.mkdir()
            anterior = root / "datos-9999999999999999999"
            anterior.mkdir()
            (anterior / "firebase-export-metadata.json").touch()
            dev.os.utime(anterior / "firebase-export-metadata.json", (1000, 1000))
            (export / "firebase-export-metadata.json").touch()
            cmd = dev.dev_host.firebase_command(root, "demo-ascenso")
            self.assertEqual(cmd[cmd.index("--import")+1], str(export))
            self.assertNotEqual(cmd[cmd.index("--export-on-exit")+1], str(export))
            self.assertTrue((root / "ascenso.rules").read_bytes().startswith(b"rules_version"))

    def test_windows_exporta_antes_de_enviar_ctrl_break(self):
        with (tempfile.TemporaryDirectory() as folder, patch.object(dev.dev_host, "WINDOWS", True),
              patch.object(dev.dev_host, "executable", return_value="npx.cmd"),
              patch.object(dev.sp, "run") as run):
            root = Path(folder)
            self.assertNotIn("--export-on-exit", dev.dev_host.firebase_command(root, "demo-ascenso"))
            with self.assertRaisesRegex(RuntimeError, "exportación"):
                dev.dev_host.export_firebase_windows(root, "demo-ascenso")
            self.assertIn("emulators:export", run.call_args.args[0])

    def test_windows_usa_bloqueo_y_grupo_de_procesos_nativos(self):
        win = Mock()
        child = Mock(pid=5421)
        child.poll.return_value = None
        child.wait.side_effect = [dev.sp.TimeoutExpired("dotnet", 20), 0]
        with (patch.object(dev.dev_host, "WINDOWS", True), patch.dict(sys.modules, msvcrt=win),
              patch.object(dev.sp, "CREATE_NEW_PROCESS_GROUP", 512, create=True),
              patch.object(dev.signal, "CTRL_BREAK_EVENT", 1, create=True),
              patch.object(dev.sp, "run") as run, patch.object(dev.shutil, "which", return_value="npm.cmd") as which):
            dev.dev_host.lock_instance(Mock(fileno=lambda: 123))
            win.locking.assert_called_once_with(123, win.LK_NBLCK, 1)
            self.assertEqual(dev.dev_host.process_options(), {"creationflags": 512})
            dev.dev_host.executable("npm")
            which.assert_called_once_with("npm.cmd")
            dev.dev_host.stop_children({"web": child})
            child.send_signal.assert_called_once_with(1)
            run.assert_called_once_with(["taskkill", "/PID", "5421", "/T", "/F"], check=False)

    def test_puerto_ipv6_ocupado(self):
        v4, v6 = Mock(), Mock()
        v6.bind.side_effect = OSError(98, "ocupado")
        with patch.object(socket, "socket", side_effect=[MagicMock(__enter__=Mock(return_value=s))
                                                          for s in (v4, v6)]):
            with self.assertRaisesRegex(RuntimeError, "no disponible"):
                dev.dev_host.check_port("web", 3000)
        v4.listen.assert_called_once_with(1)
        v6.bind.assert_called_once_with(("::", 3000))

    def test_no_acepta_puerto_que_permite_bind_pero_no_listen(self):
        sock = Mock()
        sock.listen.side_effect = OSError(98, "ocupado")
        with patch.object(socket, "socket", return_value=MagicMock(__enter__=Mock(return_value=sock))):
            with self.assertRaisesRegex(RuntimeError, "no disponible"):
                dev.dev_host.check_port("web", 3000, "127.0.0.1")

    def test_realm_solo_agrega_mapper_faltante_y_omite_usuarios_inactivos(self):
        fixture = json.loads((dev.project("bec").parent / "deploy/keycloak/ascenso-realm.json").read_text(encoding="utf-8"))
        web = next(c for c in fixture["clients"] if c["clientId"] == "ascenso-web")
        mapper = next(m for m in web["protocolMappers"] if m["name"] == "email")
        fixture["users"] = fixture["users"][:2]
        usuario = dict(fixture["users"][0], id="53253a5c-51cf-4af7-88ec-c9103291040a")
        env = {"KeycloakAdmin__UrlBase": "http://localhost:8080", "KeycloakAdmin__ClientSecret": "fixture"}
        respuestas = [{"access_token": "test"}, [{"id": "web"}], [mapper], None, [usuario],
                      [{"name": usuario["realmRoles"][0]}], [{"enabled": False}]]
        with patch.object(dev.urllib.request, "urlopen", side_effect=[
                io.BytesIO(json.dumps(r).encode()) for r in respuestas]) as abrir:
            dev.dev_identity.prepare(env, fixture)
            cuentas = json.loads(env["Desarrollo__UsuariosLocales"])
            self.assertEqual([u["Id"] for u in cuentas], [usuario["id"]])
            escrituras = [c.args[0] for c in abrir.call_args_list[1:] if c.args[0].data]
            self.assertEqual([json.loads(req.data)["name"] for req in escrituras], ["preferred_username"])


if __name__ == "__main__":
    unittest.main()
