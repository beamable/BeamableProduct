#!/usr/bin/env python3
"""Turns the result files of run-dotnet.sh and run-unity.sh into Markdown tables.
   aggregate.py <work dir>
"""
import glob, json, os, re, statistics, sys

work = sys.argv[1]
VARIANTS = ["main", "package", "perf"]
# "single": perf, and the replayed microservice reads only the envelope of a message. Only the
# microservice scenarios and the load runs have it.
LABEL = {"main": "main", "package": "package", "perf": "perf", "single": "perf + lean requester"}
ORDER = ["Parse_Small", "Parse_Medium", "Parse_Large", "Parse_Large_Pretty", "Parse_Large_Bytes", "Parse_LongStrings",
         "Parse_Numbers", "WriteTree_Large", "WriteTree_Numbers", "WriteTree_LongStrings", "ReadObject_Small",
         "ReadObject_Large", "WriteObject_Small", "WriteObject_Large", "FromJson_Small", "FromJson_Medium",
         "FromJson_Large", "ToJson_Small", "ToJson_Medium", "ToJson_Large",
         "ContentManifestSmall_Parse", "ContentManifestSmall_Read", "ContentManifestLarge_Parse",
         "ContentManifestLarge_Read", "ContentEntries250_Parse", "ContentEntries250_Read",
         "Svc_Request_Typical", "Svc_SJOnly_Typical", "Svc_Request_Heavy", "Svc_SJOnly_Heavy", "Svc_Inbound",
         "Svc_InventoryGet", "Svc_InventoryPut", "Svc_Stats", "Svc_Response"]


def name(shown):
    # BenchmarkDotNet shortens a long parameter value to "Write(...)rings [21]".
    if "(...)" not in shown: return shown
    head, rest = shown.split("(...)")
    tail, length = rest.split(" [")
    found = [s for s in ORDER if s.startswith(head) and s.endswith(tail) and len(s) == int(length[:-1])]
    # two names can shorten to the same text; then the result cannot be told apart and is left out.
    return found[0] if len(found) == 1 else shown


def full(benchmark):
    # the full name of the scenario is only in FullName: ...Run(Scenario: "Parse_Small")
    found = re.search(r'Scenario: "([^"]+)"', benchmark.get("FullName", ""))
    return found.group(1) if found else name(benchmark["Parameters"].split("=")[1])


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
    vs = [v for v in VARIANTS + ["single"] if data.get(v)]
    last = vs[-1]
    print(f"### {title}\n")
    names = " | ".join(LABEL[v] for v in vs)
    print(f"| Scenario | {names} | {LABEL[last]} vs main | perf vs package | {names} | {LABEL[last]} vs main |")
    print("|---|" + "---:|" * (2 * len(vs) + 3))
    for s in ORDER:
        t = {v: data.get(v, {}).get(s, (None, None))[0] for v in vs}
        m = {v: data.get(v, {}).get(s, (None, None))[1] for v in vs}
        if all(x is None for x in t.values()): continue
        print(f"| `{s}` | " + " | ".join(time(t[v]) for v in vs) + f" | {ratio(t[last], t.get('main'))} | {ratio(t.get('perf'), t.get('package'))} | "
              + " | ".join(size(m[v]) for v in vs) + f" | {ratio(m[last], m.get('main'))} |")
    print()


for tfm in ["net8.0", "net10.0"]:
    data = {}
    host = None
    for v in VARIANTS + ["single"]:
        files = glob.glob(os.path.join(work, f"results-{tfm}-{v}", "results", "*full.json"))
        if not files: continue
        d = json.load(open(files[0]))
        host = d["HostEnvironmentInfo"]
        data[v] = {full(b): (b["Statistics"]["Mean"], b["Memory"]["BytesAllocatedPerOperation"])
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


def load(tfm):
    """load-<tfm>-<variant>.tsv from run-load.sh: the median over the repeats of each configuration"""
    out = {}
    for v in VARIANTS + ["single"]:
        path = os.path.join(work, f"load-{tfm}-{v}.tsv")
        if not os.path.exists(path): continue
        rows = [l.rstrip("\n").split("\t") for l in open(path)]
        head = rows[0]
        runs = {}
        for r in rows[1:]:
            d = dict(zip(head, r))
            runs.setdefault((d["size"], int(d["targetRate"]), d["gc"]), []).append(d)
        for key, ds in runs.items():
            med = lambda c: statistics.median(float(d[c]) for d in ds) if ds[0][c] != "" else None
            out.setdefault(key, {})[v] = {c: med(c) for c in head if c not in ("size", "gc", "runtime")}
            out[key][v]["runtime"] = ds[0]["runtime"]
            out[key][v]["repeats"] = len(ds)
    return out


def ms(us):
    return "n/a" if us is None else f"{us / 1000:.1f} ms"


for tfm in ["net8.0", "net10.0"]:
    data = load(tfm)
    if not data: continue
    vs = [v for v in VARIANTS + ["single"] if any(v in d for d in data.values())]
    any_run = next(iter(next(iter(data.values())).values()))
    keys = sorted(data, key=lambda k: (k[0] != "Typical", k[2], k[1]))
    get = lambda k, v, c: data[k].get(v, {}).get(c)
    per = lambda k, v, c: get(k, v, c) * 1000 / get(k, v, "requests") if get(k, v, "requests") else None
    names = " | ".join(LABEL[v] for v in vs)
    cols = "---:|" * len(vs)
    where = lambda k: f"| {k[0]} | {k[1]}/s | {k[2]} |"
    print(f"### Load, {any_run['runtime']}, {int(any_run['processors'])} processors, median of {any_run['repeats']} runs\n")
    print("At a fixed rate, with 5 ms of waiting after each of the three backend calls (15 ms in every request). Median latency:\n")
    print(f"| Request | Rate | GC | {names} |\n|---|---:|---|{cols}")
    for k in keys:
        if k[1]: print(where(k) + " " + " | ".join(ms(get(k, v, "p50us")) for v in vs) + " |")
    print(f"\n99th percentile of latency:\n\n| Request | Rate | GC | {names} |\n|---|---:|---|{cols}")
    for k in keys:
        if k[1]: print(where(k) + " " + " | ".join(ms(get(k, v, "p99us")) for v in vs) + " |")
    print(f"\nAllocated per request:\n\n| Request | Rate | GC | {names} | {LABEL[vs[-1]]} vs main |\n|---|---:|---|{cols}---:|")
    for k in keys:
        if k[1]: print(where(k) + " " + " | ".join(size(get(k, v, "bytesPerRequest")) for v in vs) + f" | {ratio(get(k, vs[-1], 'bytesPerRequest'), get(k, 'main', 'bytesPerRequest'))} |")
    print(f"\nTime paused for collections, per 1000 requests:\n\n| Request | Rate | GC | {names} | {LABEL[vs[-1]]} vs main |\n|---|---:|---|{cols}---:|")
    for k in keys:
        if k[1]: print(where(k) + " " + " | ".join("n/a" if per(k, v, "pauseMs") is None else f"{per(k, v, 'pauseMs'):.0f} ms" for v in vs) + f" | {ratio(per(k, vs[-1], 'pauseMs'), per(k, 'main', 'pauseMs'))} |")
    print(f"\nAs fast as possible, one loop per processor, no waiting. Requests per second:\n\n| Request | {names} | perf vs main | {LABEL[vs[-1]]} vs main |\n|---|{cols}---:|---:|")
    for k in keys:
        if k[1] == 0:
            print(f"| {k[0]} | " + " | ".join("n/a" if get(k, v, "achievedRate") is None else f"{get(k, v, 'achievedRate'):,.0f}" for v in vs)
                  + f" | {ratio(get(k, 'perf', 'achievedRate'), get(k, 'main', 'achievedRate'))} | {ratio(get(k, vs[-1], 'achievedRate'), get(k, 'main', 'achievedRate'))} |")
    print()
