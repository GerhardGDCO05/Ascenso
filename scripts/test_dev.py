"""Pruebas del lanzador sin conexiones, procesos de aplicación ni bases reales."""
import json
from pathlib import Path
import tempfile
import unittest
from unittest.mock import patch

import dev


class DevTests(unittest.TestCase):
    def test_ef_se_verifica_desde_cada_proyecto_y_restaura_solo_al_arrancar(self):
        with patch.object(dev.sp, "run") as run:
            dev.check_ef(restore=False)
            self.assertEqual([c.kwargs["cwd"] for c in run.call_args_list],
                             [dev.infrastructure("bec"), dev.infrastructure("pos")])
            self.assertTrue(all(c.args[0] == ["dotnet", "ef", "--version"] for c in run.call_args_list))
            run.reset_mock()
            dev.check_ef(restore=True)
            restore, verify = run.call_args_list[-2:]
            self.assertEqual(restore.args[0][:3], ["dotnet", "tool", "restore"])
            self.assertEqual(restore.kwargs["cwd"], dev.infrastructure("pos"))
            self.assertEqual(verify.args[0], ["dotnet", "ef", "--version"])

    def setUp(self):
        self.services = json.loads(dev.output(*dev.COMPOSE, "config", "--format", "json"))["services"]
        self.envs, self.urls, self.ports = dev.settings(self.services)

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

    def test_ctrl_c_conserva_servicios_previos_y_volumenes(self):
        with (tempfile.TemporaryDirectory() as folder, patch.object(dev, "STATE", Path(folder)),
              patch.dict(dev.os.environ, {"BECAS_CUENTAS_AES_KEY_B64": "", "PROGRAMAS_CUENTAS_AES_KEY_B64": ""}),
              patch.object(dev, "output", return_value="postgres\nkeycloak"),
              patch.object(dev.socket, "socket"), patch.object(dev, "wait_http"),
              patch.object(dev.sp, "run") as run, patch.object(dev.sp, "Popen") as launch,
              patch.object(dev.os, "killpg"), patch.object(dev, "backup_once") as backup,
              patch.object(dev.time, "sleep", side_effect=KeyboardInterrupt)):
            launch.return_value.poll.return_value = None
            with self.assertRaises(KeyboardInterrupt):
                dev.start(self.envs, self.urls, self.ports, self.services)
            self.assertEqual(launch.call_count, 6)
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


if __name__ == "__main__":
    unittest.main()
