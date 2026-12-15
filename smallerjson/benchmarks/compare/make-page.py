#!/usr/bin/env python3
"""Builds COMPARISON.html: every benchmark case explained, with its numbers as bars.

   make-page.py [results dir] [output file]

Reads the result files in compare/results (see COMPARISON.md for how they are made):
  dotnet-<framework>-<variant>.json           the library scenarios, BenchmarkDotNet
  content-dotnet-<framework>-<variant>.json   the content scenarios
  service-dotnet-<framework>-<variant>.json   the replayed microservice request
  load-<framework>-<variant>.tsv              the same request under load
  unity-<editor>-<variant>-<n>.tsv            the Unity player runs
"""
import glob, html, json, os, re, statistics, sys

here = os.path.dirname(os.path.abspath(__file__))
results = sys.argv[1] if len(sys.argv) > 1 else os.path.join(here, "results")
output = sys.argv[2] if len(sys.argv) > 2 else os.path.join(here, "..", "COMPARISON.html")

VARIANTS = [
    ("main", "main", "The library as it is on main, inside Beamable.Common."),
    ("package", "package", "feature/smallerjson-package: the library as its own package, same algorithms."),
    ("perf", "perf", "feature/smallerjson-perf-pass: this branch."),
    ("single", "perf + lean requester", "This branch, and the microservice reads only the envelope of a message (commit fb79aed35, a pull request of its own)."),
]

ENVS = [
    ("net10", ".NET 10", "A microservice or the CLI on .NET 10. BenchmarkDotNet, Apple M4 Pro."),
    ("net8", ".NET 8", "A microservice or the CLI on .NET 8. BenchmarkDotNet, Apple M4 Pro."),
    ("unity7", "Unity 7 alpha (CoreCLR)", "A macOS player built with Unity 7000.0.0a23, which runs scripts on .NET 10."),
    ("unity6", "Unity 6 (Mono)", "A macOS player built with Unity 6000.0.71f1, Mono."),
    ("unity2021", "Unity 2021.3 (Mono)", "A macOS player built with Unity 2021.3.58f1, Mono."),
]
UNITY = {"unity7": "7000.0.0a23", "unity6": "6000.0.71f1", "unity2021": "2021.3.58f1"}

# id, plain title, what the case does, where the SDK does the same
GROUPS = [
    ("Reading JSON into a generic tree",
     "Json.Deserialize(string) turns JSON text into dictionaries, lists, strings and boxed numbers. "
     "Code that does not know the shape in advance, or only needs a few fields, reads JSON this way.",
     [
         ("Parse_Small", "Read a small reply into a tree",
          "One inventory item, 0.5 KB. The cost of the smallest useful parse: mostly fixed overhead.",
          ["A game reads the reply of a microservice callable (MicroserviceClient).",
           "Push and realtime notifications arrive as small JSON messages (BeamableSubscriptionManager, PubnubSubscriptionManager).",
           "A microservice reads a string argument of a callable (ServiceMethodHelper.DeserializeStringParameter).",
           "Realm configuration and environment files (ConfigDatabase, BeamableEnvironment)."]),
         ("Parse_Medium", "Read a mid-size document into a tree",
          "Twenty items, 9 KB. About the size of one content object or a modest API reply.",
          ["Every content object is parsed to a tree before it becomes a typed object (ContentSerializer). A game that loads 200 content objects does this 200 times.",
           "InventoryUpdateBuilder and InventoryViewEx read item properties from a tree.",
           "Purchases waiting to be completed are read back from disk (TransactionManager)."]),
         ("Parse_Large", "Read a large document into a tree",
          "Five hundred items, 242 KB. Where allocation and the garbage collector start to matter.",
          ["A large content object, or the local content the editor reads (EditorLocalContentSource, ContentHistoryStreamParser).",
           "Stored analytics batches are read back at start (PersistentBatchManager).",
           "A microservice that reads a big reply as a tree instead of a type."]),
         ("Parse_Large_Pretty", "Read an indented file",
          "The same 500 items, written with line breaks and indentation, so a third of the text is white space.",
          ["Files people edit or tools write for people: content files on disk, CLI configuration (ConfigService), assembly definition files (AssemblyDefinitionHelper), package manifests (BeamablePackages)."]),
         ("Parse_Large_Bytes", "Read UTF-8 bytes without making a string first",
          "Json.Deserialize(byte[]) on the 500 items. Skips the step of decoding the bytes into a string.",
          ["Not on a hot path of the SDK today: every requester decodes to a string first.",
           "It is the entry a requester would use to stop doing that, so it shows what that change would give."]),
         ("Parse_LongStrings", "Read a document made of long strings",
          "Sixteen strings of 1 to 16 KB. Almost all the work is finding the end of each string and copying it.",
          ["A game sends the arguments of a callable as one string that holds a JSON array, and the reply can come back the same way (MicroserviceClient).",
           "Mail bodies, announcements, cloud saved data and anything that carries text or base64 inside JSON."]),
         ("Parse_Numbers", "Read a document made of numbers",
          "5000 integers and 5000 doubles. Almost all the work is turning digits into numbers.",
          ["Leaderboard scores and ranks, stats, currency amounts, analytics counters.",
           "Content with numeric tables: curves, prices, drop rates, positions."]),
     ]),
    ("Writing a generic tree as JSON",
     "Json.Serialize of dictionaries and lists. Code that builds a request by hand writes JSON this way.",
     [
         ("WriteTree_Large", "Write a large tree",
          "The parsed 500 items written back as text, 242 KB.",
          ["Request bodies built as dictionaries: stats updates (AbsStatsApi), leaderboard writes (LeaderboardApi), groups, presence, matchmaking and session start.",
           "The envelope of every request a microservice sends to the backend (MicroserviceRequester).",
           "ContentSerializer writes content objects for publishing and for the checksum."]),
         ("WriteTree_Numbers", "Write a tree of numbers",
          "5000 integers and 5000 doubles written as text. Almost all the work is formatting numbers.",
          ["Stat and score updates, analytics batches (PersistentBatchManager), numeric content."]),
         ("WriteTree_LongStrings", "Write a tree of long strings",
          "Sixteen strings of 1 to 16 KB. The work is checking each character for escaping and copying.",
          ["Arguments of a microservice callable, sent as one string (MicroserviceClient).",
           "Anything that carries text or nested JSON as a string: mail, notifications (NotificationService), cloud data."]),
     ]),
    ("Plain classes, through reflection",
     "Json.Deserialize<T> and Json.Serialize(object) read and write ordinary [Serializable] classes by "
     "looking at their fields. No Serialize method is written by hand.",
     [
         ("ReadObject_Small", "Read a small reply into a plain class",
          "One item into a class with ten fields, a nested class and a list.",
          ["From the package branch on, the Unity requester reads typed replies this way where it used JsonUtility before (PlatformRequester).",
           "A game reads the typed result of a microservice callable (MicroserviceClient)."]),
         ("ReadObject_Large", "Read a large reply into plain classes",
          "500 items into a class with a list of items. On main this builds the whole tree first and then copies it into objects; this branch fills the objects while it reads.",
          ["The same callers as above with a large reply: a full inventory or a long list returned by a callable."]),
         ("WriteObject_Small", "Write a small plain class",
          "One item written from its fields.",
          ["Request bodies given as plain classes (PlatformRequester, PlatformRequesterExtensions).",
           "Arguments of a microservice callable that are classes (MicroserviceClient)."]),
         ("WriteObject_Large", "Write a large plain class",
          "500 items written from their fields.",
          ["The same callers as above with a large body, for example a game state sent to a microservice."]),
     ]),
    ("Generated API models",
     "JsonSerializable.FromJson and ToJson call the Serialize method that every generated model has. "
     "This is the path of the generated OpenAPI clients, so of most calls the SDK makes to the backend.",
     [
         ("FromJson_Small", "Read a small API reply into a generated model",
          "One item, through the model's own Serialize method.",
          ["Every reply of a generated client (the 68 files under Runtime/OpenApi): accounts, auth, sessions, small lookups.",
           "The same clients inside a microservice (Services.Inventory, Services.Accounts and so on)."]),
         ("FromJson_Medium", "Read a mid-size API reply into generated models",
          "Twenty items.",
          ["A typical inventory, a page of a leaderboard, a list of announcements (IAnnouncementsApi), a list of mail."]),
         ("FromJson_Large", "Read a large API reply into generated models",
          "500 items, 242 KB.",
          ["A full inventory of a long-time player, a content manifest, a deployment manifest in the CLI (DeploymentService)."]),
         ("ToJson_Small", "Write a small API request from a generated model",
          "One item.",
          ["Every request body of a generated client: most are this size.",
           "PartyService and other hand-written services that send generated models."]),
         ("ToJson_Medium", "Write a mid-size API request",
          "Twenty items.",
          ["An inventory update with several items, a batch of stat changes."]),
         ("ToJson_Large", "Write a large API request",
          "500 items.",
          ["Publishing content or a deployment plan from the CLI (ContentService, BundlePlanFiles)."]),
     ]),
    ("Content",
     "The two documents the content system moves around: the manifest that lists every content object, "
     "and the request that publishes content.",
     [
         ("ContentManifestSmall_Parse", "Read a small content manifest into a tree", "Twelve entries.",
          ["A new game with a handful of content objects, at start and at every content refresh."]),
         ("ContentManifestSmall_Read", "Read a small content manifest into models", "Twelve entries, into typed entries.",
          ["The same manifest through the generated model."]),
         ("ContentManifestLarge_Parse", "Read a large content manifest into a tree", "4096 entries.",
          ["A live game with thousands of content objects. Read at start, so it is part of time to first frame."]),
         ("ContentManifestLarge_Read", "Read a large content manifest into models", "4096 entries, into typed entries.",
          ["The same manifest through the generated model."]),
         ("ContentEntries250_Parse", "Read a content publish request into a tree", "250 content definitions with their properties.",
          ["What the editor and the CLI send when content is published, and what tools read back."]),
         ("ContentEntries250_Read", "Read a content publish request into models",
          "250 definitions; each property keeps its data as raw JSON text.",
          ["Reading content definitions with properties of any shape (SerializeNestedJson)."]),
     ]),
    ("A microservice request",
     "One request replayed step by step with the libraries the microservice really uses: System.Text.Json "
     "for the envelope, Newtonsoft for arguments, hand-written APIs and the response, SmallerJSON for the "
     "rest. Only on .NET. The fourth bar adds the service change that reads only the envelope of a message.",
     [
         ("Svc_Request_Typical", "A whole request, typical size",
          "A client calls 'grant a reward'; the service reads the player's inventory (40 items, 8 KB), updates it, reads stats, and answers.",
          ["A [ClientCallable] that uses Services.Inventory and Services.Stats: the common shape of game logic in a microservice."]),
         ("Svc_SJOnly_Typical", "The SmallerJSON part of that request",
          "Only the steps SmallerJSON does: the string argument, three outgoing envelopes, the update body, the two generated-client replies.",
          ["Shows what share of the request the library is, and so how much of a library gain reaches the request."]),
         ("Svc_Request_Heavy", "A whole request, heavy size",
          "The same request for a player with 500 items: the inventory reply is 101 KB.",
          ["A long-time player, or a service that reads large documents on each call."]),
         ("Svc_SJOnly_Heavy", "The SmallerJSON part of the heavy request",
          "The same steps as above with the 101 KB inventory.",
          ["As above, for the heavy request."]),
         ("Svc_Inbound", "Step: receive the call",
          "Read the message of the gateway, its headers, and the two arguments of the callable.",
          ["Every [ClientCallable], [Callable] and federation callback. Almost all System.Text.Json and Newtonsoft."]),
         ("Svc_InventoryGet", "Step: one backend call with a large reply",
          "Send a GET through the generated client and read the 8 KB inventory that comes back.",
          ["Services.Inventory.GetCurrent(), and any generated client call whose reply is large."]),
         ("Svc_InventoryPut", "Step: one backend call with a body",
          "Write an inventory update, send it, read the small reply.",
          ["Services.Inventory.Update(), and any generated client call that sends a model."]),
         ("Svc_Stats", "Step: one backend call through a hand-written API",
          "Newtonsoft writes the body and reads the reply; SmallerJSON only writes the envelope.",
          ["Services.Stats, Services.Leaderboards, Services.Mail and the content manifest: the APIs that are not generated."]),
         ("Svc_Response", "Step: send the result",
          "Newtonsoft writes the result of the callable into the response.",
          ["Every callable that returns a value. SmallerJSON is not involved."]),
     ]),
]


def bdn(path):
    out = {}
    if not os.path.exists(path): return out
    d = json.load(open(path))
    for b in d["Benchmarks"]:
        if not b.get("Statistics"): continue
        name = re.search(r'Scenario: "([^"]+)"', b["FullName"]).group(1)
        out[name] = [b["Statistics"]["Mean"], b["Memory"]["BytesAllocatedPerOperation"]]
    return out


def unity(editor, variant):
    runs = {}
    for f in sorted(glob.glob(os.path.join(results, f"unity-{editor}-{variant}-*.tsv"))):
        if not re.fullmatch(rf"unity-{re.escape(editor)}-{re.escape(variant)}-\d+\.tsv", os.path.basename(f)): continue
        for line in open(f):
            p = line.rstrip("\n").split("\t")
            if line.startswith("#") or len(p) < 5 or p[1] == "unsupported": continue
            runs.setdefault(p[0], []).append((float(p[1]), int(p[3]), int(p[4])))
    return {s: [statistics.median(r[0] for r in rs), statistics.median((r[1] if r[1] > 0 else r[2]) for r in rs)]
            for s, rs in runs.items()}


values = {}  # values[case][env][variant] = [ns, bytes]
for env, tfm in (("net10", "net10.0"), ("net8", "net8.0")):
    for v, _, _ in VARIANTS:
        for kind in ("dotnet", "content-dotnet", "service-dotnet"):
            for case, pair in bdn(os.path.join(results, f"{kind}-{tfm}-{v}.json")).items():
                values.setdefault(case, {}).setdefault(env, {})[v] = pair
for env, editor in UNITY.items():
    for v, _, _ in VARIANTS:
        for case, pair in unity(editor, v).items():
            values.setdefault(case, {}).setdefault(env, {})[v] = pair

load = []  # one record per configuration and variant, the median of the repeats
for v, _, _ in VARIANTS:
    path = os.path.join(results, f"load-net10.0-{v}.tsv")
    if not os.path.exists(path): continue
    rows = [l.rstrip("\n").split("\t") for l in open(path)]
    runs = {}
    for r in rows[1:]:
        d = dict(zip(rows[0], r))
        runs.setdefault((d["size"], int(d["targetRate"]), d["gc"]), []).append(d)
    for (size, rate, gc), ds in runs.items():
        med = lambda c: statistics.median(float(d[c]) for d in ds) if ds[0][c] != "" else None
        n = med("requests")
        load.append({"size": size, "rate": rate, "gc": gc, "variant": v, "achieved": med("achievedRate"),
                     "p50": med("p50us"), "p99": med("p99us"), "bytes": med("bytesPerRequest"),
                     "pause": med("pauseMs") * 1000 / n, "gen2": med("gen2") * 1000 / n, "cpu": med("cpuUsPerRequest"),
                     "repeats": len(ds)})

data = {
    "variants": [{"id": v, "label": l, "note": n} for v, l, n in VARIANTS],
    "envs": [{"id": e, "label": l, "note": n} for e, l, n in ENVS],
    "groups": [{"title": t, "intro": i,
                "cases": [{"id": c, "title": ct, "what": w, "sdk": s, "values": values.get(c, {})} for c, ct, w, s in cases]}
               for t, i, cases in GROUPS],
    "load": load,
}

page = open(os.path.join(here, "page-template.html")).read()
page = page.replace("/*DATA*/null", json.dumps(data, separators=(",", ":")).replace("</", "<\\/"))
open(output, "w").write(page)
measured = sum(1 for g in data["groups"] for c in g["cases"] if c["values"])
print(f"wrote {os.path.normpath(output)}: {measured} cases with numbers, {len(load)} load records")
