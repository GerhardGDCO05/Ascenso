import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import verify_coverage

NAMESPACE_PREFIX = "Ascenso.Becas"
POSTULACIONES_NAMESPACE_PREFIX = "Ascenso.Postulaciones"


class VerifyCoverageTests(unittest.TestCase):
    def test_threshold_accepts_exactly_80_percent_and_rejects_less(self):
        self.assertTrue(verify_coverage.CoverageMetric(covered=4, total=5).passes_threshold)
        self.assertFalse(verify_coverage.CoverageMetric(covered=3, total=4).passes_threshold)

    def test_classifies_production_layers_without_matching_test_namespaces(self):
        self.assertEqual(
            "Domain",
            verify_coverage.classify_layer(
                "Ascenso.Becas.Domain.Agregados.Beca",
                NAMESPACE_PREFIX,
            ),
        )
        self.assertEqual(
            "Infrastructure",
            verify_coverage.classify_layer(
                "Ascenso.Becas.Infrastructure.Adapters.Repositorio",
                NAMESPACE_PREFIX,
            ),
        )
        self.assertIsNone(
            verify_coverage.classify_layer(
                "Ascenso.Becas.Application.Tests.HandlerTests",
                NAMESPACE_PREFIX,
            )
        )
        self.assertEqual(
            "Domain",
            verify_coverage.classify_layer(
                "Ascenso.Postulaciones.Domain.Postulacion",
                POSTULACIONES_NAMESPACE_PREFIX,
            ),
        )
        self.assertIsNone(
            verify_coverage.classify_layer("Other.Namespace.Clase", NAMESPACE_PREFIX)
        )

    def test_combines_reports_deduplicates_lines_and_excludes_nonproduction_files(self):
        reports = [
            """<?xml version="1.0"?>
            <coverage>
              <packages><package>
                <classes>
                  <class name="Ascenso.Becas.Domain.Agregados.Beca"
                         filename="Apps/services/ms-becas/Ascenso.Becas.Domain/Beca.cs">
                    <lines><line number="10" hits="0" /></lines>
                  </class>
                  <class name="Ascenso.Becas.Application.CasosUso.Emitir"
                         filename="Apps/services/ms-becas/Ascenso.Becas.Application/Emitir.cs">
                    <lines><line number="20" hits="1" /></lines>
                  </class>
                  <class name="Ascenso.Becas.Infrastructure.Adapters.Repositorio"
                         filename="Apps/services/ms-becas/Ascenso.Becas.Infrastructure/Repositorio.cs">
                    <lines><line number="30" hits="0" /></lines>
                  </class>
                  <class name="Ascenso.Becas.Api.Controllers.BecasController"
                         filename="Apps/services/ms-becas/Ascenso.Becas.Api/BecasController.cs">
                    <lines><line number="40" hits="1" /></lines>
                  </class>
                  <class name="Ascenso.Becas.Infrastructure.Migrations.Inicial"
                         filename="Apps/services/ms-becas/Ascenso.Becas.Infrastructure/Migrations/Inicial.cs">
                    <lines><line number="50" hits="1" /></lines>
                  </class>
                  <class name="Ascenso.Becas.Domain.Generado"
                         filename="Apps/services/ms-becas/Ascenso.Becas.Domain/Generado.g.cs">
                    <lines><line number="60" hits="1" /></lines>
                  </class>
                </classes>
              </package></packages>
            </coverage>""",
            """<?xml version="1.0"?>
            <coverage>
              <packages><package>
                <classes>
                  <class name="Ascenso.Becas.Domain.Agregados.Beca"
                         filename="Apps/services/ms-becas/Ascenso.Becas.Domain/Beca.cs">
                    <lines><line number="10" hits="1" /></lines>
                  </class>
                  <class name="Ascenso.Becas.Application.Tests.HandlerTests"
                         filename="tests/HandlerTests.cs">
                    <lines><line number="70" hits="1" /></lines>
                  </class>
                </classes>
              </package></packages>
            </coverage>""",
        ]

        with tempfile.TemporaryDirectory() as directory:
            report_paths = []
            for index, report in enumerate(reports):
                report_path = Path(directory) / f"coverage-{index}.xml"
                report_path.write_text(report, encoding="utf-8")
                report_paths.append(str(report_path))

            lines = verify_coverage.read_reports(report_paths, NAMESPACE_PREFIX)

        metrics = verify_coverage.calculate_metrics(lines, "MS-BEC")
        self.assertEqual(
            (1, 1),
            (metrics["Domain"].covered, metrics["Domain"].total),
        )
        self.assertEqual(
            (1, 1),
            (metrics["Application"].covered, metrics["Application"].total),
        )
        self.assertEqual(
            (0, 1),
            (metrics["Infrastructure"].covered, metrics["Infrastructure"].total),
        )
        self.assertEqual(
            (1, 1),
            (metrics["Api"].covered, metrics["Api"].total),
        )
        self.assertEqual(
            (3, 4),
            (metrics["Global MS-BEC"].covered, metrics["Global MS-BEC"].total),
        )


if __name__ == "__main__":
    unittest.main()
