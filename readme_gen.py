"""Generated blocks for README.src.md (called by libs-Tools/readme-forge/forge_readme.py).

The Ledger is read from the code (Core/TSConfig.cs: every cfg.Bind, its default and its AcceptableValueRange; the
server-synced ones are the ones registered with Sync.AddConfigEntry), so the store page always shows the defaults the
DLL ships with.
"""
import os
import re

HERE = os.path.dirname(os.path.abspath(__file__))

# What each rune seals on this page (the rune legend's last column).
RUNE_SEALS = {
    "ᛏ": "the name: Tyr, law and the held line",
    "ᛞ": "what is new",
    "ᚾ": "what you need to know first",
    "ᚦ": "the rules of a territory",
    "ᛉ": "the runic barrier",
    "ᚨ": "banners, map and borders",
    "ᛊ": "the guards",
    "ᛖ": "territories of any shape",
    "ᛜ": "a continent and its towns",
    "ᛃ": "the ledger of defaults",
    "ᚠ": "the toolbox",
    "ᚷ": "multiplayer",
    "ᛗ": "other mods",
    "ᛚ": "the settings",
    "ᛟ": "the credits",
    "ᚺ": "capturable outposts",
}

# Units are words, not numbers: they say what the default is counted in.
UNITS = {
    "MaxRadius": "m", "AutoCloseDelay": "s", "AutoClosePlayerClearance": "m", "GuardCallRadius": "m",
    "GuardCallCooldown": "s", "GuardLingerSeconds": "s", "BorderRange": "m", "BannerCooldownSeconds": "s",
    "InitialRadius": "m",
    "CaptureSeconds": "s", "CaptureRadius": "m", "CaptureLockMinutes": "min", "DefenderGraceMinutes": "min", "AbandonDays": "days",
    "MinOutpostDistance": "m", "FoundedOutpostRadius": "m", "FoundedNeutralExpiryMinutes": "min", "SupplyIntervalMinutes": "min",
}

HIGHLIGHTS = ["RequireClientMod", "AdminsBypassProtection", "MineWorldPieces", "MaxRadius", "MaxTerritories", "MaxParts",
              "GuardsPerPart", "MaxGuardsPerTerritory", "GuardCallRadius", "GuardCallCooldown", "GuardLingerSeconds",
              "AutoCloseDelay", "AutoClosePlayerClearance", "CaptureSeconds", "CaptureRadius", "CaptureLockMinutes", "MinDefendersOnline",
              "AbandonDays", "FriendlyFireBetweenMates"]


def _read(name):
    with open(os.path.join(HERE, name), encoding="utf-8-sig") as fh:
        return fh.read()


BIND = re.compile(r'(\w+)\s*=\s*cfg\.Bind\(\s*"([^"]+)",\s*"([^"]+)",\s*(.+?),\s*(?:new ConfigDescription\(|")')
RANGE = re.compile(r"AcceptableValueRange<\w+>\(\s*([-\d.]+)f?,\s*([-\d.]+)f?\s*\)")


def _settings():
    src = _read(os.path.join("Core", "TSConfig.cs"))
    synced = set(re.findall(r"Sync\.AddConfigEntry\((\w+)\)", src))
    chunks = src.split("cfg.Bind(")
    out = []
    pos = 0
    for m in BIND.finditer(src):
        var, section, name, default = m.groups()
        start = m.end()
        nxt = src.find("cfg.Bind(", start)
        window = src[start: nxt if nxt != -1 else len(src)]
        rng = RANGE.search(window)
        out.append({"var": var, "section": section, "name": name, "default": default.strip(),
                    "range": (rng.group(1), rng.group(2)) if rng else None, "synced": var in synced})
    if len(out) < 30:
        raise SystemExit(f"readme_gen: read only {len(out)} settings from Core/TSConfig.cs (expected 30 or more)")
    return out


def _num(v):
    return re.sub(r"(?<=\d)f$", "", v)


CONST_FILES = [os.path.join("Rules", "DoorMath.cs"), os.path.join("Core", "SupplyMath.cs")]
STRING_LITERAL = re.compile(r'"((?:[^"\\]|\\.)*)"')


def _const_string(name):
    """The text of `const string <name> = "...";` in the files that hold the defaults - a literal, or several joined with +."""
    for rel in CONST_FILES:
        m = re.search(r'const string ' + re.escape(name) + r'\s*=\s*((?:"(?:[^"\\]|\\.)*"\s*\+?\s*)+);', _read(rel))
        if m:
            return "".join(STRING_LITERAL.findall(m.group(1)))
    return None


def _default(s):
    d = s["default"]
    if d in ("true", "false"):
        return "on" if d == "true" else "off"
    if d.startswith('"'):
        return d.strip('"') or "empty"
    if d.startswith("new KeyboardShortcut"):
        return re.search(r"KeyCode\.(\w+)", d).group(1)
    if "." in d and not re.match(r"^[\d.]+f?$", d):
        const = d.split(".")[-1]
        text = _const_string(const)
        return text.replace(",", ", ") if text is not None else const
    return _num(d) + (" " + UNITS[s["name"]] if s["name"] in UNITS else "")


def _range(s):
    if not s["range"]:
        return ""
    unit = (" " + UNITS[s["name"]]) if s["name"] in UNITS else ""
    return f"{_num(s['range'][0])} to {_num(s['range'][1])}{unit}"


def _row(s):
    return f"| {s['section'].split(' - ')[-1]} | `{s['name']}` | **{_default(s)}** | {_range(s)} |"


def ledger(forge):
    rows = _settings()
    by_name = {s["name"]: s for s in rows}
    head = "| Where | Setting | Default | Range |\n|---|---|---|---|"
    out = [head] + [_row(by_name[k]) for k in HIGHLIGHTS]
    server = [s for s in rows if s["synced"] or s["name"] == "LockConfiguration"]
    local = [s for s in rows if s not in server]
    out += ["", "<details>",
            f"<summary>📜 <b>The whole ledger</b> — all {len(rows)} settings: {len(server)} the server's, {len(local)} yours</summary>",
            "", "🔒 **The server's**", "", head] + [_row(s) for s in server]
    out += ["", "🖥️ **Yours alone**", "", head] + [_row(s) for s in local]
    out += ["", "</details>"]
    return "\n".join(out)
