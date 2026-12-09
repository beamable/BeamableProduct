#!/usr/bin/env python3
"""Turns the result files of run-dotnet.sh and run-unity.sh into Markdown tables.
   aggregate.py <work dir>
"""
import glob, json, os, statistics, sys

work = sys.argv[1]
VARIANTS = ["main", "package", "perf"]
ORDER = ["Parse_Small", "Parse_Medium", "Parse_Large", "Parse_Large_Pretty", "Parse_Large_Bytes", "Parse_LongStrings",
         "Parse_Numbers", "WriteTree_Large", "WriteTree_Numbers", "WriteTree_LongStrings", "ReadObject_Small",
         "ReadObject_Large", "WriteObject_Small", "WriteObject_Large", "FromJson_Small", "FromJson_Medium",
         "FromJson_Large", "ToJson_Small", "ToJson_Medium", "ToJson_Large"]


def name(shown):
    # BenchmarkDotNet shortens a long parameter value to "Write(...)rings [21]".
    if "(...)" not in shown: return shown
    head, rest = shown.split("(...)")
    tail, length = rest.split(" [")
    return next(s for s in ORDER if s.startswith(head) and s.endswith(tail) and len(s) == int(length[:-1]))


def time(ns):
    if ns is None: return "n/a"
    if ns >= 1e6: return f"{ns / 1e6:.2f} ms"
    if ns >= 1e3: return f"{ns / 1e3:.2f} μs"
    return f"{ns:.0f} ns"


def size(b):
    if b is None: return "n/a"
    if b >= 1024 * 1024: return f"{b / 1024 / 1024:.2f} MB"
    if b >= 1024: return f"{b / 1024:.1f} KB"
    return f"{b:.0f} B"


def ratio(new, old):
    if new is None or old is None or old == 0: return "n/a"
    return f"{(new / old - 1) * 100:+.0f}%"


def table(title, data):
    # data[variant][scenario] = (ns, bytes)
    print(f"### {title}\n")
    print("| Scenario | main | package | perf | perf vs main | perf vs package | main | package | perf | perf vs main |")
    print("|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|")
    for s in ORDER:
        t = [data.get(v, {}).get(s, (None, None))[0] for v in VARIANTS]
        m = [data.get(v, {}).get(s, (None, None))[1] for v in VARIANTS]
        if all(x is None for x in t): continue
        print(f"| `{s}` | {time(t[0])} | {time(t[1])} | {time(t[2])} | {ratio(t[2], t[0])} | {ratio(t[2], t[1])} "
              f"| {size(m[0])} | {size(m[1])} | {size(m[2])} | {ratio(m[2], m[0])} |")
    print()


for tfm in ["net8.0", "net10.0"]:
    data = {}
    host = None
    for v in VARIANTS:
        files = glob.glob(os.path.join(work, f"results-{tfm}-{v}", "results", "*full.json"))
        if not files: continue
        d = json.load(open(files[0]))
        host = d["HostEnvironmentInfo"]
        data[v] = {name(b["Parameters"].split("=")[1]): (b["Statistics"]["Mean"], b["Memory"]["BytesAllocatedPerOperation"])
                   for b in d["Benchmarks"] if b.get("Statistics")}
    if data:
        table(f".NET ({host['RuntimeVersion']}, {host['ProcessorName']}): time, then allocated per call", data)

import re


def unity(editor, variant):
    """the median over the launches; allocations from the thread counter when it counts, else from heap growth"""
    runs = {}
    head = {}
    for f in sorted(glob.glob(os.path.join(work, f"unity-{editor}-{variant}-*.tsv"))):
        if not re.fullmatch(rf"unity-{re.escape(editor)}-{re.escape(variant)}-\d+\.tsv", os.path.basename(f)): continue
        for line in open(f):
            p = line.rstrip("\n").split("\t")
            if line.startswith("#"):
                if len(p) == 2: head[p[0][2:]] = p[1]
                continue
            if len(p) < 5 or p[1] == "unsupported": continue
            runs.setdefault(p[0], []).append((float(p[1]), int(p[3]), int(p[4])))
    return head, {s: (statistics.median(r[0] for r in rs), statistics.median((r[1] if r[1] > 0 else r[2]) for r in rs))
                  for s, rs in runs.items()}


editors = sorted({re.match(r"unity-(.+?)-(main|package|perf)", os.path.basename(f)).group(1)
                  for f in glob.glob(os.path.join(work, "unity-*-*-*.tsv"))})
for editor in editors:
    data = {}
    head = {}
    for v in VARIANTS:
        h, data[v] = unity(editor, v)
        head.update(h)
    table(f"Unity {head.get('unity', editor)} player ({head.get('platform')}, {head.get('runtime', 'Mono')}, debug={head.get('debug')}, {head.get('cpu')}): time, then allocated per call", data)
    _, portable = unity(editor, "perf-portable")
    if portable:
        print(f"### Unity {head.get('unity', editor)}: perf with the portable code against perf with the `Modern` folder\n")
        print("| Scenario | main | perf, portable code | perf, with `Modern` | portable vs main | `Modern` vs portable |")
        print("|---|---:|---:|---:|---:|---:|")
        for s in ORDER:
            m, po, mo = data["main"].get(s, (None,))[0], portable.get(s, (None,))[0], data["perf"].get(s, (None,))[0]
            print(f"| `{s}` | {time(m)} | {time(po)} | {time(mo)} | {ratio(po, m)} | {ratio(mo, po)} |")
        print()
