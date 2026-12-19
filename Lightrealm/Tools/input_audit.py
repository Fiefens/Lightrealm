"""Input audit for multiplayer: every place the game reads input, grouped by the screen (GameState branch) it sits in,
with a heuristic flag for handlers that change world state directly instead of through a multiplayer action.

    python Tools/input_audit.py > Docs/mp-input-audit.txt

How it works: walks the C# files line by line. A line testing `GameState == "x"` at the start of an if/else-if opens a
screen branch (tracked by brace depth); input reads inside it (Button.Clicked(), KeysNewlyPressed.Contains(Keys.X),
mouse button presses, the scroll wheel, IsKeyDown) are listed under that screen. For each input site the next lines
(up to the end of its block, max 40 lines) are scanned for direct world changes; a site whose block also calls a
multiplayer intercept / action path is marked "routed".
"""
import os, re, sys, collections

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
FILES = ["Core/Game1.cs", "UI/ActionBar.cs", "UI/InteractionWheel.cs", "Paths/PathScreen.cs", "UI/GatherScreen.cs", "UI/CraftScreen.cs",
         "Combat/CombatView.cs", "Tests/UIPreview.cs", "Multiplayer/MultiplayerScreens.cs", "Realms/RealmwalkerScreens.cs", "UI/SaveMenu.cs"]

STATE_RE = re.compile(r'(?:if|else if)\s*\(\s*(?:Game1\.)?GameState\s*==\s*"([a-z]+)"')
INPUT_RES = [
    ("button", re.compile(r'\b([A-Z][A-Za-z0-9_]*)\.Clicked\(\)')),
    ("key", re.compile(r'KeysNewlyPressed\.Contains\(Keys\.([A-Za-z0-9]+)\)')),
    ("held", re.compile(r'IsKeyDown\(Keys\.([A-Za-z0-9]+)\)')),
    ("leftclick", re.compile(r'LeftButton\s*==\s*ButtonState\.Pressed')),
    ("rightclick", re.compile(r'RightButton\s*==\s*ButtonState\.Pressed')),
    ("wheel", re.compile(r'ScrollWheelValue')),
]
# direct world changes (heuristic): the shared world is touched without going through an action
MUTATE = re.compile(r'\.(Inventory|Objects|Architects|Clothing|ContainedObjects|BodyParts|ShadowStorage)\.(Add|Remove|Clear|Insert)\(|'
                    r'CooldownCycles\s*[+\-]?=|\.Energy\s*[+\-]?=|\.Move\(|\.Enter\(|IncrementAndCycleWorld\(|PickUpItems\(|DropItems\(|TakeItems\(|'
                    r'TradeSendItem\(|CraftShared\(|TriggerRupture\(|\.(MainHeldObject|OffHeldObject)\s*=|TryPickUpItemType\s*=|GameWorld\.Cycle\s*[+\-]?=')
ROUTED = re.compile(r'TurnActions\.|RunCommand|RunCommandWithSubjects|PreprocessAndRunCommand|MultiplayerGame\.Submit|Intercept')

def scan(path):
    rel = os.path.relpath(path, ROOT).replace("\\", "/")
    lines = open(path, encoding="utf-8-sig", errors="replace").read().split("\n")
    stack = []      # (state, depth at which its block opened)
    depth = 0
    out = []
    for i, line in enumerate(lines):
        code = line.split("//")[0]
        m = STATE_RE.search(code)
        if m:
            # a new screen branch at this depth replaces any open one at the same depth or deeper
            while stack and stack[-1][1] >= depth:
                stack.pop()
            stack.append((m.group(1), depth))
        for kind, rx in INPUT_RES:
            for mm in rx.finditer(code):
                name = mm.group(1) if mm.groups() else ""
                state = stack[-1][0] if stack else "(any)"
                # the handler: from here to where this line's block closes (40 lines at most)
                d, body = 0, []
                for j in range(i, min(i + 40, len(lines))):
                    body.append(lines[j])
                    d += lines[j].count("{") - lines[j].count("}")
                    if j > i and d <= 0:
                        break
                text = "\n".join(body)
                mut = sorted(set(x.group(0).strip("(.= ") for x in MUTATE.finditer(text)))
                routed = bool(ROUTED.search(text))
                out.append((state, kind, name, rel, i + 1, mut, routed))
        depth += code.count("{") - code.count("}")
        while stack and depth <= stack[-1][1] and "}" in code:
            stack.pop()
    return out

sites = []
for f in FILES:
    p = os.path.join(ROOT, f)
    if os.path.exists(p):
        sites += scan(p)

by_state = collections.defaultdict(list)
for s in sites:
    by_state[s[0]].append(s)

print(f"{len(sites)} input sites in {len(FILES)} files\n")
flagged = [s for s in sites if s[5] and not s[6]]
print(f"== {len(flagged)} sites that change world state directly with no multiplayer routing in their handler (heuristic) ==")
for st, kind, name, rel, ln, mut, routed in sorted(flagged, key=lambda s: (s[0], s[3], s[4])):
    print(f"  [{st}] {kind} {name} @ {rel}:{ln}  -> {', '.join(mut[:6])}")
print()
for st in sorted(by_state, key=lambda k: -len(by_state[k])):
    ss = by_state[st]
    kinds = collections.Counter(s[1] for s in ss)
    names = sorted(set(f"{s[1]}:{s[2]}" for s in ss if s[2]))
    print(f"== {st}: {len(ss)} sites ({', '.join(f'{k} {v}' for k, v in kinds.most_common())})")
    print("   " + ", ".join(names[:80]) + (" ..." if len(names) > 80 else ""))
