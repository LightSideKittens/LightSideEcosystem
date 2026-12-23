#!/usr/bin/env python3
"""Render a GitHub Step Summary from a MoveIt benchmark result document.

Reads the `motionBenchmarks` section written by the shared benchmark runner and prints one table per
measured dimension: main-thread work per frame and workload, and creation cost per engine. Every engine in
the run gets a column, so adding an adapter needs no change here.
"""

import argparse
import json
import sys


def series(node):
    """Median of a serialized sample series, or None when the series carries no samples."""
    if not isinstance(node, dict):
        return None
    value = node.get("median")
    return value if isinstance(value, (int, float)) else None


def fmt(value, unit=""):
    if value is None:
        return "n/a"
    if abs(value) >= 1000:
        return f"{value:,.0f}{unit}"
    return f"{value:.3f}{unit}"


def allocation(value):
    if not isinstance(value, (int, float)):
        return "n/a"
    return f"{value:.2f} B" if value < 10 else f"{value:,.0f} B"


def frame_allocation(node):
    """Mean bytes a measured frame allocated, or None where the player publishes no allocation counter."""
    allocated = (node.get("metrics") or {}).get("allocatedBytes") or {}
    return allocated["total"] / allocated["n"] if allocated.get("n") else None


def status_icon(status):
    return {"measured": "✅", "failed": "❌", "unsupported": "➖"}.get(status, "❔")


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    parser = argparse.ArgumentParser()
    parser.add_argument("results", help="benchmarkResults.json")
    args = parser.parse_args()

    with open(args.results, encoding="utf-8") as f:
        data = json.load(f)

    motion = data.get("motionBenchmarks") or {}
    engines = motion.get("engines") or {}
    if not engines:
        print("## MoveIt Benchmark\n\nNo motion results in this run.")
        return 0

    meta = data.get("meta", {})
    info = data.get("systemInfo", {})
    names = list(engines.keys())

    print("## MoveIt Benchmark\n")
    print(f"`{meta.get('commit', 'unknown')[:12]}` on `{meta.get('branch', 'unknown')}` "
          f"({meta.get('source', 'unknown')}{', dirty' if meta.get('dirty') else ''})  ")
    print(f"{info.get('operatingSystem', 'unknown os')} · {info.get('processorType', 'unknown cpu')} · "
          f"{info.get('graphicsDeviceName', 'unknown gpu')}\n")

    print("### Engines\n")
    print("| Engine | Cells | Version | Integration |")
    print("|---|---|---|---|")
    order = motion["config"]["workloadOrder"]
    problems = []

    def cell(name, workload):
        engine = engines[name]
        return (engine.get("creation") if workload == "creation" else engine["workloads"].get(workload)) or {}

    for name in names:
        md = engines[name]["metadata"]
        counts = {}
        for workload in order:
            node = cell(name, workload)
            status = node.get("status", "not run")
            counts[status] = counts.get(status, 0) + 1
            if status != "measured":
                problems.append(f"- {status_icon(status)} {name}, {workload}: {status}"
                                + (f" — {node['reason']}" if node.get("reason") else ""))
        status = ", ".join(f"{status_icon(status)} {count} {status}" for status, count in counts.items())
        print(f"| {name} | {status} | {md.get('engineVersion', 'n/a')} | {md.get('integration', 'n/a')} |")
    if problems:
        print("\n" + "\n".join(problems))

    workloads = [workload for workload in order if workload != "creation"]
    if workloads:
        print("\n### Main-thread work per frame, median ms (rendering and display waits excluded)\n")
        print("| Workload | " + " | ".join(names) + " |")
        print("|---" * (len(names) + 1) + "|")
        for workload in workloads:
            cells = []
            for name in names:
                node = cell(name, workload)
                if node.get("status") != "measured":
                    cells.append(status_icon(node.get("status")))
                    continue
                mark = "" if node["warmup"]["settled"] else " ⚠️"
                cells.append(fmt(series(node["metrics"]["updateMs"])) + mark)
            print(f"| {workload} | " + " | ".join(cells) + " |")

        if any(not cell(name, workload).get("warmup", {}).get("settled", True) for name in names for workload in workloads):
            print("\n⚠️ The warmup ended before the frame's work settled.")

        if any(frame_allocation(cell(name, workload)) is not None for name in names for workload in workloads):
            print("\n### Managed allocation per frame, average\n")
            print("| Workload | " + " | ".join(names) + " |")
            print("|---" * (len(names) + 1) + "|")
            for workload in workloads:
                cells = [allocation(frame_allocation(cell(name, workload))) for name in names]
                print(f"| {workload} | " + " | ".join(cells) + " |")

    print("\n### Creation\n")
    print("| Pass | Metric | " + " | ".join(names) + " |")
    print("|---" * (len(names) + 2) + "|")
    for pass_name, label in (("firstBatch", "first batch"), ("warmRecycled", "warm recycled")):
        cells = []
        for name in names:
            node = (cell(name, "creation").get(pass_name) or {}).get("timePerCreation")
            cells.append(fmt(series(node), " µs"))
        print(f"| {label} | time / motion | " + " | ".join(cells) + " |")
        cells = []
        for name in names:
            node = (cell(name, "creation").get(pass_name) or {}).get("gcBytesPerCreation")
            cells.append(allocation(series(node)))
        print(f"| {label} | GC bytes / motion | " + " | ".join(cells) + " |")

    def teardown(name):
        creation = cell(name, "creation")
        stop = series(creation.get("stopCalls"))
        deferred = series(creation.get("deferredTeardown"))
        return stop, deferred, stop + deferred if stop is not None and deferred is not None else None

    parts = {name: teardown(name) for name in names}
    if any(part[0] is not None for part in parts.values()):
        print("\n### Teardown of a warm batch, µs per motion\n")
        print("Stop calls are timed directly; deferred cleanup is the engine's update in the next frame "
              "beyond an idle frame.\n")
        print("| Part | " + " | ".join(names) + " |")
        print("|---" * (len(names) + 1) + "|")
        for index, label in enumerate(("stop calls", "deferred cleanup", "total")):
            print(f"| {label} | " + " | ".join(fmt(parts[name][index]) for name in names) + " |")

    errors = data.get("errors") or []
    if errors:
        print("\n### Errors\n")
        for error in errors:
            print(f"- {error}")

    return 0


if __name__ == "__main__":
    sys.exit(main())
