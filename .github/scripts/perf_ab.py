#!/usr/bin/env python3
"""Compare interleaved parse or web-load rounds and publish the result.

Thresholds come from .github/perf-thresholds.json. Override one run with
PERF_WARN_RATIO, PERF_FAIL_RATIO, PERF_ROUNDS, PERF_PARSE_REPEATS, or
PERF_WARMUP_ROUNDS.

  perf_ab.py settings
  perf_ab.py parse --base-project <csproj> --head-project <csproj> --fixtures <dir>
  perf_ab.py compare --rounds-dir <dir> --title <text> --marker <html-comment>

A round file is JSON with numeric fields that end in "Ms". totalMs is the
gate: more than failRatio slower fails the process, more than warnRatio
slower is a warning. Other phases are printed and annotated the same way
and do not fail the job on their own.

On a pull request the script updates one comment (the marker is the identity).
Forks and runs without a token skip the comment and still enforce the gate.
The markdown is appended to GITHUB_STEP_SUMMARY when that variable is set.
"""

from __future__ import annotations

import argparse
import json
import os
import subprocess
import sys
import tempfile
import urllib.error
import urllib.request
from pathlib import Path
from typing import Iterable

PHASE_ORDER = [
    "bindMs",
    "decodeMs",
    "parseMs",
    "modelMs",
    "readMs",
    "stageMs",
    "publishMs",
    "paintMs",
    "totalMs",
]

PHASE_LABEL = {
    "bindMs": "bind",
    "decodeMs": "decode",
    "parseMs": "parse",
    "modelMs": "model",
    "readMs": "read",
    "stageMs": "stage",
    "publishMs": "publish",
    "paintMs": "paint",
    "totalMs": "total",
}


def repo_root() -> Path:
    return Path(__file__).resolve().parents[2]


def default_thresholds() -> Path:
    return repo_root() / ".github" / "perf-thresholds.json"


def load_settings(path: Path | None = None) -> dict:
    file = path or default_thresholds()
    with file.open(encoding="utf-8") as handle:
        data = json.load(handle)
    settings = {
        "warnRatio": float(os.environ.get("PERF_WARN_RATIO", data["warnRatio"])),
        "failRatio": float(os.environ.get("PERF_FAIL_RATIO", data["failRatio"])),
        "rounds": int(os.environ.get("PERF_ROUNDS", data["rounds"])),
        "parseRepeats": int(os.environ.get("PERF_PARSE_REPEATS", data["parseRepeats"])),
        "warmupRounds": int(os.environ.get("PERF_WARMUP_ROUNDS", data.get("warmupRounds", 1))),
        "source": str(file),
    }
    if settings["warnRatio"] < 0 or settings["failRatio"] < settings["warnRatio"]:
        raise SystemExit("failRatio must be >= warnRatio, and both must be >= 0.")
    if settings["rounds"] < 1 or settings["parseRepeats"] < 1 or settings["warmupRounds"] < 0:
        raise SystemExit("rounds and parseRepeats must be >= 1; warmupRounds must be >= 0.")
    return settings


def cmd_settings(args: argparse.Namespace) -> int:
    settings = load_settings(args.thresholds)
    # Shell-safe numbers only. Workflows eval this output.
    print(f"warn_ratio={settings['warnRatio']}")
    print(f"fail_ratio={settings['failRatio']}")
    print(f"rounds={settings['rounds']}")
    print(f"parse_repeats={settings['parseRepeats']}")
    print(f"warmup_rounds={settings['warmupRounds']}")
    return 0


def cmd_parse(args: argparse.Namespace) -> int:
    settings = load_settings(args.thresholds)
    rounds = args.rounds if args.rounds is not None else settings["rounds"]
    repeat = args.repeat if args.repeat is not None else settings["parseRepeats"]
    out = Path(args.out) if args.out else Path(tempfile.mkdtemp(prefix="parse-ab-"))
    out.mkdir(parents=True, exist_ok=True)
    print(f"Parse A/B rounds={rounds} repeat={repeat} out={out}", flush=True)
    for index in range(rounds):
        order = ("base", "head") if index % 2 == 0 else ("head", "base")
        for side in order:
            project = args.base_project if side == "base" else args.head_project
            destination = out / f"{side}-{index}.json"
            run_parse_bench(project, args.fixtures, repeat, destination)
    return compare_dir(
        out,
        title=args.title,
        marker=args.marker,
        gate="totalMs",
        settings=settings,
        extra=f"Repeats per round: {repeat}. Fixtures: `{args.fixtures}`.",
    )


def run_parse_bench(project: str, fixtures: str, repeat: int, destination: Path) -> None:
    command = [
        "dotnet",
        "run",
        "--project",
        project,
        "-c",
        "Release",
        "--no-build",
        "--",
        "--fixtures",
        fixtures,
        "--repeat",
        str(repeat),
        "--json",
        str(destination),
    ]
    print("+ " + " ".join(command), flush=True)
    env = os.environ.copy()
    env["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1"
    env["DOTNET_NOLOGO"] = "1"
    completed = subprocess.run(command, env=env, text=True, capture_output=True, timeout=300)
    if completed.stdout:
        print(completed.stdout, end="" if completed.stdout.endswith("\n") else "\n")
    if completed.returncode != 0:
        if completed.stderr:
            print(completed.stderr, file=sys.stderr, end="" if completed.stderr.endswith("\n") else "\n")
        raise SystemExit(f"Parse bench failed ({completed.returncode}): {project}")
    if not destination.is_file():
        raise SystemExit(f"Parse bench did not write {destination}")


def cmd_compare(args: argparse.Namespace) -> int:
    settings = load_settings(args.thresholds)
    return compare_dir(
        Path(args.rounds_dir),
        title=args.title,
        marker=args.marker,
        gate=args.gate,
        settings=settings,
        extra=args.note or "",
    )


def compare_dir(directory: Path, title: str, marker: str, gate: str, settings: dict, extra: str) -> int:
    base = load_side(directory, "base")
    head = load_side(directory, "head")
    if len(base) != len(head) or not base:
        raise SystemExit(f"Expected matching base-N.json and head-N.json in {directory}, found {len(base)} and {len(head)}.")
    phases = phase_names(base + head)
    if gate not in phases:
        raise SystemExit(f"Round JSON has no {gate}.")

    medians_base = {phase: median([sample[phase] for sample in base]) for phase in phases}
    medians_head = {phase: median([sample[phase] for sample in head]) for phase in phases}
    markdown, status = render(
        title=title,
        marker=marker,
        phases=phases,
        gate=gate,
        base=base,
        head=head,
        medians_base=medians_base,
        medians_head=medians_head,
        settings=settings,
        extra=extra,
    )
    print(markdown)
    summary = os.environ.get("GITHUB_STEP_SUMMARY")
    if summary:
        with open(summary, "a", encoding="utf-8") as handle:
            handle.write(markdown)
            if not markdown.endswith("\n"):
                handle.write("\n")
    publish_comment(marker, markdown)
    annotate(status, title, medians_base, medians_head, gate, settings)
    return 1 if status == "fail" else 0


def load_side(directory: Path, side: str) -> list[dict]:
    files = sorted(directory.glob(f"{side}-*.json"), key=lambda path: round_index(path))
    loaded = []
    for path in files:
        with path.open(encoding="utf-8") as handle:
            document = json.load(handle)
        sample = {"_round": round_index(path)}
        for key, value in document.items():
            if key.endswith("Ms"):
                sample[key] = float(value)
        if "totalMs" not in sample:
            raise SystemExit(f"{path} has no totalMs.")
        if sample["totalMs"] <= 0:
            raise SystemExit(f"{path} totalMs must be positive, got {sample['totalMs']}.")
        loaded.append(sample)
    return loaded


def round_index(path: Path) -> int:
    return int(path.stem.rsplit("-", 1)[1])


def phase_names(samples: Iterable[dict]) -> list[str]:
    present: set[str] = set()
    for sample in samples:
        present.update(key for key in sample if key.endswith("Ms"))
    ordered = [phase for phase in PHASE_ORDER if phase in present]
    ordered.extend(sorted(present - set(ordered)))
    return ordered


def median(values: list[float]) -> float:
    ordered = sorted(values)
    count = len(ordered)
    mid = count // 2
    if count % 2 == 1:
        return ordered[mid]
    return (ordered[mid - 1] + ordered[mid]) / 2


def delta(head: float, base: float) -> float | None:
    if base == 0:
        # Both sides rounded to zero (model build is often under 1 ms). That is no change.
        # A gate phase that is zero is rejected by the caller.
        return 0.0 if head == 0 else None
    return (head - base) / base


def render(
    title: str,
    marker: str,
    phases: list[str],
    gate: str,
    base: list[dict],
    head: list[dict],
    medians_base: dict[str, float],
    medians_head: dict[str, float],
    settings: dict,
    extra: str,
) -> tuple[str, str]:
    warn = settings["warnRatio"]
    fail = settings["failRatio"]
    gate_ratio = delta(medians_head[gate], medians_base[gate])
    if gate_ratio is None:
        raise SystemExit(f"{gate} base median was 0, so the ratio is undefined.")
    if gate_ratio > fail:
        status = "fail"
    elif gate_ratio > warn:
        status = "warn"
    else:
        status = "ok"

    lines = [
        marker,
        f"### {title}",
        "",
        f"Head `{os.environ.get('HEAD_SHA', 'head')}` against base `{os.environ.get('BASE_SHA', 'base')}`.",
        f"Rounds: {len(base)}, interleaved, median per phase. Warn above +{warn:.0%}, fail above +{fail:.0%} on `{PHASE_LABEL.get(gate, gate)}`.",
        "",
        "| Phase | Base median | Head median | Delta | Note |",
        "| --- | ---: | ---: | ---: | --- |",
    ]
    for phase in phases:
        ratio = delta(medians_head[phase], medians_base[phase])
        flag = ""
        if phase == gate and status == "fail":
            flag = "fail"
        elif phase == gate and status == "warn":
            flag = "warn"
        elif notable(medians_base[phase], ratio, fail):
            flag = "over fail"
        lines.append(
            f"| {PHASE_LABEL.get(phase, phase)} | {ms(medians_base[phase])} | {ms(medians_head[phase])} | {pct(ratio)} | {flag} |"
        )

    base_spread = spread([sample[gate] for sample in base])
    head_spread = spread([sample[gate] for sample in head])
    lines.extend(
        [
            "",
            f"Result: **{status}**. `{PHASE_LABEL.get(gate, gate)}` median changed by {pct(gate_ratio)}.",
            f"Within-side spread of `{PHASE_LABEL.get(gate, gate)}` (max-min)/median: base {base_spread:.1%}, head {head_spread:.1%}.",
        ]
    )
    if extra:
        lines.append(extra)
    lines.extend(["", "<details>", "<summary>Rounds</summary>", "", "| Round | Base total | Head total | Delta |", "| ---: | ---: | ---: | ---: |"])
    head_by_round = {sample["_round"]: sample for sample in head}
    for sample in base:
        index = sample["_round"]
        other = head_by_round[index]
        lines.append(
            f"| {index + 1} | {ms(sample['totalMs'])} | {ms(other['totalMs'])} | {pct(delta(other['totalMs'], sample['totalMs']))} |"
        )
    lines.extend(["", "</details>", ""])
    return "\n".join(lines), status


def notable(base_ms: float, ratio: float | None, threshold: float) -> bool:
    # A phase of a few milliseconds swings by more than the fail ratio from timer noise.
    # The table still shows it. Annotations start once the base median is large enough
    # that the ratio describes the work rather than the clock.
    return ratio is not None and base_ms >= 50 and ratio > threshold


def spread(values: list[float]) -> float:
    middle = median(values)
    if middle == 0:
        return 0
    return (max(values) - min(values)) / middle


def ms(value: float) -> str:
    if value >= 100:
        return f"{value:.0f} ms"
    if value >= 10:
        return f"{value:.1f} ms"
    return f"{value:.2f} ms"


def pct(ratio: float | None) -> str:
    if ratio is None:
        return "n/a"
    return f"{ratio:+.1%}"


def annotate(status: str, title: str, medians_base: dict, medians_head: dict, gate: str, settings: dict) -> None:
    gate_ratio = delta(medians_head[gate], medians_base[gate])
    if status == "fail":
        print(
            f"::error title={title}::{PHASE_LABEL.get(gate, gate)} median is {pct(gate_ratio)} "
            f"(fail above +{settings['failRatio']:.0%}).",
            flush=True,
        )
    elif status == "warn":
        print(
            f"::warning title={title}::{PHASE_LABEL.get(gate, gate)} median is {pct(gate_ratio)} "
            f"(warn above +{settings['warnRatio']:.0%}, fail above +{settings['failRatio']:.0%}).",
            flush=True,
        )
    for phase, base in medians_base.items():
        if phase == gate:
            continue
        ratio = delta(medians_head[phase], base)
        if notable(base, ratio, settings["failRatio"]):
            print(
                f"::warning title={title} {PHASE_LABEL.get(phase, phase)}::"
                f"{PHASE_LABEL.get(phase, phase)} median is {pct(ratio)}. The job fails only when total is slower than the fail ratio.",
                flush=True,
            )


def publish_comment(marker: str, body: str) -> None:
    if os.environ.get("IS_FORK", "").lower() == "true":
        print("Skipping PR comment (fork).")
        return
    token = os.environ.get("GITHUB_TOKEN") or os.environ.get("GH_TOKEN")
    repo = os.environ.get("GITHUB_REPOSITORY", "")
    pr = os.environ.get("PR_NUMBER", "")
    head = os.environ.get("HEAD_REPO", "")
    if not token or not repo or not pr:
        print("Skipping PR comment (no token or pull request number).")
        return
    if head and head != repo:
        print("Skipping PR comment (head repository is not this repository).")
        return
    try:
        comments = list_comments(repo, pr, token)
    except urllib.error.HTTPError as error:
        print(f"::warning title=PR comment::Could not list comments ({error.code}). The speed gate still applies.")
        return
    matches = [comment for comment in comments if marker in comment.get("body", "")]
    try:
        if not matches:
            post_comment(repo, pr, token, body)
            print("Posted PR comment.")
            return
        for comment in matches:
            patch_comment(repo, comment["id"], token, body)
        print(f"Updated {len(matches)} PR comment(s).")
    except urllib.error.HTTPError as error:
        detail = error.read().decode("utf-8", errors="replace")[:500]
        print(f"::warning title=PR comment::Could not update the comment ({error.code}). {detail}")


def list_comments(repo: str, pr: str, token: str) -> list[dict]:
    comments: list[dict] = []
    page = 1
    while True:
        payload = request_json(
            f"https://api.github.com/repos/{repo}/issues/{pr}/comments?per_page=100&page={page}",
            token,
        )
        if not payload:
            return comments
        comments.extend(payload)
        if len(payload) < 100:
            return comments
        page += 1


def post_comment(repo: str, pr: str, token: str, body: str) -> None:
    request_json(
        f"https://api.github.com/repos/{repo}/issues/{pr}/comments",
        token,
        {"body": body},
    )


def patch_comment(repo: str, comment_id: int, token: str, body: str) -> None:
    request_json(
        f"https://api.github.com/repos/{repo}/issues/comments/{comment_id}",
        token,
        {"body": body},
        method="PATCH",
    )


def request_json(url: str, token: str, payload: dict | None = None, method: str | None = None):
    data = None if payload is None else json.dumps(payload).encode("utf-8")
    request = urllib.request.Request(
        url,
        data=data,
        method=method or ("POST" if payload is not None else "GET"),
        headers={
            "Authorization": f"Bearer {token}",
            "Accept": "application/vnd.github+json",
            "User-Agent": "umaparser-perf-ab",
            "X-GitHub-Api-Version": "2022-11-28",
        },
    )
    if data is not None:
        request.add_header("Content-Type", "application/json")
    with urllib.request.urlopen(request, timeout=30) as response:
        raw = response.read()
    if not raw:
        return None
    return json.loads(raw.decode("utf-8"))


def build_parser() -> argparse.ArgumentParser:
    parser = argparse.ArgumentParser(description="Compare UmaParser parse and web-load timings.")
    parser.add_argument("--thresholds", type=Path, default=None)
    sub = parser.add_subparsers(dest="command", required=True)

    settings = sub.add_parser("settings", help="Print thresholds as shell assignments.")
    settings.set_defaults(func=cmd_settings)

    parse = sub.add_parser("parse", help="Interleave ParseBench runs and compare them.")
    parse.add_argument("--base-project", required=True)
    parse.add_argument("--head-project", required=True)
    parse.add_argument("--fixtures", required=True)
    parse.add_argument("--rounds", type=int, default=None)
    parse.add_argument("--repeat", type=int, default=None)
    parse.add_argument("--out", default=None)
    parse.add_argument("--title", default="Parse speed")
    parse.add_argument("--marker", default="<!-- umaparser-parse-perf -->")
    parse.set_defaults(func=cmd_parse)

    compare = sub.add_parser("compare", help="Compare round JSON files already on disk.")
    compare.add_argument("--rounds-dir", required=True)
    compare.add_argument("--title", required=True)
    compare.add_argument("--marker", required=True)
    compare.add_argument("--gate", default="totalMs")
    compare.add_argument("--note", default="")
    compare.set_defaults(func=cmd_compare)
    return parser


def main() -> int:
    parser = build_parser()
    args = parser.parse_args()
    return args.func(args)


if __name__ == "__main__":
    try:
        sys.exit(main())
    except subprocess.TimeoutExpired as error:
        print(f"Benchmark process timed out: {error}", file=sys.stderr)
        sys.exit(1)
