#!/usr/bin/env python3
import argparse
import glob
import os
import posixpath
import sys
import xml.etree.ElementTree as ET
from dataclasses import dataclass
from pathlib import Path
from typing import Iterable


LAYERS = ("Domain", "Application", "Infrastructure", "Api")
REQUIRED_COVERAGE = 80.0
EXCLUDED_NAMESPACE_SEGMENTS = {
    "Tests",
    "UnitTests",
    "IntegrationTests",
    "ArchitectureTests",
}
EXCLUDED_SOURCE_SEGMENTS = {
    "bin",
    "obj",
    "tests",
    "migrations",
    "migraciones",
}
GENERATED_SUFFIXES = (
    ".g.cs",
    ".generated.cs",
    ".designer.cs",
)
LINE_KEY = tuple[str, str, str]


@dataclass(frozen=True)
class CoverageMetric:
    covered: int
    total: int

    @property
    def percentage(self) -> float:
        return self.covered / self.total * 100 if self.total else 0.0

    @property
    def passes_threshold(self) -> bool:
        return self.total > 0 and self.covered / self.total >= REQUIRED_COVERAGE / 100


def classify_layer(class_name: str, namespace_prefix: str) -> str | None:
    for layer in LAYERS:
        namespace = f"{namespace_prefix}.{layer}"
        if class_name == namespace:
            return layer
        if not class_name.startswith(f"{namespace}."):
            continue

        first_segment = class_name[len(namespace) + 1 :].split(".", 1)[0]
        if first_segment in EXCLUDED_NAMESPACE_SEGMENTS:
            return None
        return layer
    return None


def normalize_source(source: str) -> str:
    normalized = posixpath.normpath(source.replace("\\", "/"))
    segments = normalized.split("/")
    for index in range(len(segments) - 2):
        if segments[index : index + 2] == ["Apps", "services"]:
            return "/".join(segments[index + 3 :])
    return normalized


def is_excluded_source(source: str) -> bool:
    normalized = source.replace("\\", "/")
    segments = {segment.casefold() for segment in normalized.split("/")}
    if segments & EXCLUDED_SOURCE_SEGMENTS:
        return True

    filename = posixpath.basename(normalized).casefold()
    return filename.endswith(GENERATED_SUFFIXES)


def read_reports(
    reports: Iterable[str],
    namespace_prefix: str,
) -> dict[LINE_KEY, bool]:
    coverage: dict[LINE_KEY, bool] = {}
    for report in reports:
        root = ET.parse(report).getroot()
        for class_element in root.findall(".//class"):
            layer = classify_layer(
                class_element.get("name", ""),
                namespace_prefix,
            )
            source = class_element.get("filename", "")
            if layer is None or not source or is_excluded_source(source):
                continue

            normalized_source = normalize_source(source)
            for line in class_element.findall("./lines/line"):
                number = line.get("number")
                hits = line.get("hits")
                if number is None or hits is None:
                    raise ValueError(f"Invalid line entry in coverage report: {report}")

                key = (layer, normalized_source, number)
                covered = int(hits) > 0
                coverage[key] = coverage.get(key, False) or covered
    return coverage


def calculate_metrics(
    lines: dict[LINE_KEY, bool],
    component_name: str,
) -> dict[str, CoverageMetric]:
    metrics: dict[str, CoverageMetric] = {}
    for layer in LAYERS:
        layer_lines = [
            covered for (line_layer, _, _), covered in lines.items()
            if line_layer == layer
        ]
        metrics[layer] = CoverageMetric(
            covered=sum(layer_lines),
            total=len(layer_lines),
        )

    metrics[f"Global {component_name}"] = CoverageMetric(
        covered=sum(lines.values()),
        total=len(lines),
    )
    return metrics


def render_summary(
    metrics: dict[str, CoverageMetric],
    component_name: str,
) -> str:
    rows = [
        f"## Cobertura de {component_name}",
        "",
        f"Umbral requerido por capa: **al menos {REQUIRED_COVERAGE:.0f}%**.",
        "",
        "| Capa | Líneas cubiertas / totales | Cobertura | Resultado |",
        "| --- | ---: | ---: | --- |",
    ]
    for layer, metric in metrics.items():
        result = "Cumple" if metric.passes_threshold else "No cumple"
        rows.append(
            f"| {layer} | {metric.covered}/{metric.total} | "
            f"{metric.percentage:.2f}% | {result} |"
        )
    rows.append("")
    return "\n".join(rows)


def main() -> int:
    parser = argparse.ArgumentParser(description="Verify .NET coverage by layer.")
    parser.add_argument("test_results_directory")
    parser.add_argument("--namespace-prefix", required=True)
    parser.add_argument("--component-name", required=True)
    parser.add_argument("--summary-file", type=Path)
    arguments = parser.parse_args()

    results_directory = arguments.test_results_directory.rstrip("/")
    reports = glob.glob(
        f"{results_directory}/**/coverage.cobertura.xml",
        recursive=True,
    )
    if not reports:
        print("No Cobertura reports were found.", file=sys.stderr)
        return 1

    try:
        metrics = calculate_metrics(
            read_reports(reports, arguments.namespace_prefix),
            arguments.component_name,
        )
    except (ET.ParseError, OSError, ValueError) as error:
        print(f"Could not read coverage reports: {error}", file=sys.stderr)
        return 1

    summary = render_summary(metrics, arguments.component_name)
    print(summary)

    if arguments.summary_file:
        arguments.summary_file.parent.mkdir(parents=True, exist_ok=True)
        arguments.summary_file.write_text(summary, encoding="utf-8")

    github_summary = os.environ.get("GITHUB_STEP_SUMMARY")
    if github_summary:
        with open(github_summary, "a", encoding="utf-8") as summary_stream:
            summary_stream.write(summary)

    empty_layers = [
        layer for layer in LAYERS
        if metrics[layer].total == 0
    ]
    if empty_layers:
        print(
            "No measurable coverage lines found for: "
            + ", ".join(empty_layers),
            file=sys.stderr,
        )
        return 1

    failing_layers = [
        layer for layer in LAYERS
        if not metrics[layer].passes_threshold
    ]
    if failing_layers:
        print(
            f"Coverage below {REQUIRED_COVERAGE:.0f}% for: "
            + ", ".join(failing_layers),
            file=sys.stderr,
        )
        return 1

    return 0


if __name__ == "__main__":
    raise SystemExit(main())
