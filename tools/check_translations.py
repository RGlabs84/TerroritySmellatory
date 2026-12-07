#!/usr/bin/env python3
"""Check Translations/<Language>/terroritysmellatory.json against the English compiled into the mod (9L schema, token prefix ts_;
after Njord's and BlightedHeart's tools/check_translations.py).

The English is the sum of EVERY table: each `(string key, string english)[] <Name>Rows = ...` field declared in a `partial class TSLocalization`,
in whichever .cs file of the repo (so builders never edit one file, and a new table needs no line here, or in Core/TSLocalization.cs, which
finds them the same way at run time by the field's type and a name ending in "Rows"). Today: PanelRows (UI/PanelText.cs), RulesRows
(Rules/RulesText.cs), WireRows (Net/WireText.cs), ServerRows and ClientRows (Rules/CaptureText.*.cs).
A row is  ("ts_area_name", "English text"),  and the text may be several string literals joined with +.

Every check ends PASS or FAIL with a denominator. A MISSING key in a language is not a failure (English shows), only reported.
  python -X utf8 -I tools/check_translations.py            check
  python -X utf8 -I tools/check_translations.py --english  (re)write Translations/English/terroritysmellatory.json from the code first
"""
import json
import pathlib
import re
import sys

ROOT = pathlib.Path(__file__).resolve().parent.parent
LANGS = ["English", "German", "French", "Spanish", "Portuguese_Brazilian", "Russian", "Polish", "Chinese", "Korean", "Japanese"]
FORBIDDEN = set(" (){}[]+-!?/\\&%,.:-=<>\n")      # Valheim's Localization word ends, for token names
SKIP_DIRS = ("tools", "tests", "obj", "bin", "unity", "unity-project", "Translations")
TABLE_DECL = re.compile(r"\(\s*string\s+key\s*,\s*string\s+english\s*\)\s*\[\]\s+(\w+)\s*=")
FILE_NAME = "terroritysmellatory.json"
KEY = re.compile(r"ts_[a-z0-9_]+")

checks, fails = 0, []


def need(ok, msg):
    global checks
    checks += 1
    if not ok:
        fails.append(msg)


# -- reading the tables out of the C# source ------------------------------------------------------------------------

ESC = {"n": "\n", "r": "\r", "t": "\t", "0": "\0", "\\": "\\", '"': '"', "'": "'", "a": "\a", "b": "\b", "f": "\f", "v": "\v"}


def skip_ws_and_comments(src, i):
    while i < len(src):
        if src[i].isspace():
            i += 1
        elif src.startswith("//", i):
            j = src.find("\n", i)
            i = len(src) if j < 0 else j + 1
        elif src.startswith("/*", i):
            j = src.find("*/", i + 2)
            i = len(src) if j < 0 else j + 2
        else:
            break
    return i


def read_literal(src, i):
    """One C# string literal at src[i]: "regular" or @"verbatim". Returns (text, next index). Interpolated strings are refused."""
    if src.startswith('$"', i) or src.startswith('$@"', i) or src.startswith('@$"', i):
        raise ValueError("an interpolated string in a table row (use $1 and a word)")
    verbatim = src.startswith('@"', i)
    if not verbatim and src[i] != '"':
        raise ValueError(f"a string literal was expected, found {src[i:i + 12]!r}")
    i += 2 if verbatim else 1
    out = []
    while i < len(src):
        c = src[i]
        if verbatim:
            if c == '"':
                if src.startswith('""', i):
                    out.append('"')
                    i += 2
                    continue
                return "".join(out), i + 1
            out.append(c)
            i += 1
        else:
            if c == '"':
                return "".join(out), i + 1
            if c == "\\":
                e = src[i + 1]
                if e == "u":
                    out.append(chr(int(src[i + 2:i + 6], 16)))
                    i += 6
                elif e == "x":
                    j = i + 2
                    while j < len(src) and j < i + 6 and src[j] in "0123456789abcdefABCDEF":
                        j += 1
                    out.append(chr(int(src[i + 2:j], 16)))
                    i = j
                elif e in ESC:
                    out.append(ESC[e])
                    i += 2
                else:
                    raise ValueError(f"unknown escape \\{e}")
            elif c == "\n":
                raise ValueError("a string literal runs past the end of its line")
            else:
                out.append(c)
                i += 1
    raise ValueError("a string literal never ends")


def table_region(src, after):
    """(start, end) of the array initializer's braces that follow the declaration ending at src[after]; None for an empty `new (...)[0]`."""
    i = skip_ws_and_comments(src, after)
    if src[i] != "{":
        return None
    depth, j = 0, i
    while j < len(src):
        j = skip_ws_and_comments(src, j)
        if j >= len(src):
            break
        if src[j] == '"' or src.startswith('@"', j):
            _, j = read_literal(src, j)
            continue
        if src[j] == "{":
            depth += 1
        elif src[j] == "}":
            depth -= 1
            if depth == 0:
                return i, j + 1
        j += 1
    raise ValueError("the table's braces never close")


def read_rows(src, start, end):
    """The (key, english) rows between the braces at src[start:end]."""
    rows = []
    i = start + 1
    stop = end - 1
    while True:
        i = skip_ws_and_comments(src, i)
        while i < stop and src[i] == ",":
            i = skip_ws_and_comments(src, i + 1)
        if i >= stop:
            return rows
        if src[i] != "(":
            raise ValueError(f"expected a row (\"ts_key\", \"text\") at {src[i:i + 30]!r}")
        i = skip_ws_and_comments(src, i + 1)
        key, i = read_literal(src, i)
        i = skip_ws_and_comments(src, i)
        if src[i] != ",":
            raise ValueError(f"expected a comma after the key {key!r}")
        i = skip_ws_and_comments(src, i + 1)
        text, i = read_literal(src, i)
        i = skip_ws_and_comments(src, i)
        while src[i] == "+":
            i = skip_ws_and_comments(src, i + 1)
            more, i = read_literal(src, i)
            text += more
            i = skip_ws_and_comments(src, i)
        if src[i] != ")":
            raise ValueError(f"expected ')' at the end of the row {key!r}, found {src[i:i + 20]!r}")
        rows.append((key, text))
        i += 1


english, order, regions, tables = {}, [], {}, []
for p in sorted(ROOT.rglob("*.cs")):
    parts = p.relative_to(ROOT).parts
    if parts[0] in SKIP_DIRS:
        continue
    rel = "/".join(parts)
    src = p.read_text(encoding="utf-8")
    if not re.search(r"partial\s+class\s+TSLocalization\b", src):
        continue
    for decl in TABLE_DECL.finditer(src):
        table = decl.group(1)
        tables.append(f"{table} ({rel})")
        need(table.endswith("Rows"), f"{rel}: the table {table} must be named ...Rows: Core/TSLocalization.cs reads only fields whose name ends so")
        try:
            region = table_region(src, decl.end())
            if region is None:
                continue
            regions.setdefault(rel, []).append(region)
            rows = read_rows(src, *region)
        except (ValueError, IndexError) as e:
            need(False, f"{rel}: {table} could not be read: {e}")
            continue
        for key, text in rows:
            need(key not in english, f"{rel}: the key {key} is in two tables or twice in one")
            need(KEY.fullmatch(key) is not None, f"{rel}: {key} is not a ts_ key of lower case letters, digits and underscores")
            need(not (set(key) & FORBIDDEN), f"{rel}: token {key} holds a character Valheim's Localization ends a word on")
            need(re.search(r"\$(?!\d)", text) is None, f"{rel}: {key} holds a '$' that is not $1/$2... in its English")
            need(re.search(r"\[[A-Za-z0-9_]+\]", text) is None, f"{rel}: {key} holds a [word], which a missing-token check reads as a missing token")
            need("—" not in text and "–" not in text, f"{rel}: {key} holds a dash character (no em or en dashes in player-visible text)")
            english[key] = text
            order.append(key)

need(len(tables) > 0 and len(english) > 0, "no English table found: expected a `(string key, string english)[] ...Rows` field in a partial class TSLocalization")

if "--english" in sys.argv:
    path = ROOT / "Translations" / "English" / FILE_NAME
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps({k: english[k] for k in order}, ensure_ascii=False, indent=2) + "\n", encoding="utf-8", newline="\n")
    print(f"wrote {path.relative_to(ROOT)} ({len(order)} keys)")

# -- what the code uses -----------------------------------------------------------------------------------------------

def strip_regions(rel, src):
    """The source with its tables' rows blanked, so the keys DEFINED there do not count as keys USED."""
    for a, b in regions.get(rel, []):
        src = src[:a] + " " * (b - a) + src[b:]
    return src


def string_end(src, i):
    """The index just past the string literal that starts at src[i] ("...", @"...", $"...", $@"..." or @$"...")."""
    verbatim = "@" in src[i:src.index('"', i)]
    j = src.index('"', i) + 1
    while j < len(src):
        if verbatim and src.startswith('""', j):
            j += 2
        elif not verbatim and src[j] == "\\":
            j += 2
        elif src[j] == '"':
            return j + 1
        else:
            j += 1
    return j


def strip_comments(src):
    """The source with its // and /* */ comments blanked (string literals kept), so a key QUOTED in a comment is not a key in use."""
    out = []
    i = 0
    while i < len(src):
        if src.startswith("//", i):
            j = src.find("\n", i)
            j = len(src) if j < 0 else j
            out.append(" " * (j - i))
            i = j
        elif src.startswith("/*", i):
            j = src.find("*/", i + 2)
            j = len(src) if j < 0 else j + 2
            out.append("".join(c if c == "\n" else " " for c in src[i:j]))
            i = j
        elif src[i] in '@$"' and '"' in src[i:i + 3] and src[i:src.index('"', i)].strip("@$") == "":
            j = string_end(src, i)
            out.append(src[i:j])
            i = j
        elif src[i] == "'":
            j = i + 1
            while j < len(src) and src[j] != "'":
                j += 2 if src[j] == "\\" else 1
            out.append(src[i:j + 1])
            i = j + 1
        else:
            out.append(src[i])
            i += 1
    return "".join(out)


code_parts = []
for p in sorted(ROOT.rglob("*.cs")):
    parts = p.relative_to(ROOT).parts
    if parts[0] in ("tools", "tests", "obj", "bin", "unity", "unity-project", "Translations"):
        continue
    rel = "/".join(parts)
    # the table's rows are blanked first (their positions are in the original text), then the comments
    code_parts.append(strip_comments(strip_regions(rel, p.read_text(encoding="utf-8-sig"))))
code = "\n".join(code_parts)

used = set()
SUFFIXES = ("_one", "_many", "_min", "_hm")
for lit in set(re.findall(r'"\$?(ts_[a-z0-9_]*)"', code)):
    if lit.endswith("_"):                                  # a built prefix ("ts_capture_hud_" + kind): every key under it is in use
        used |= {k for k in english if k.startswith(lit)}
        continue
    used.add(lit)
    used |= {lit + s for s in SUFFIXES if lit + s in english}   # a stem counted with _one/_many (or _min/_hm)
for key in sorted(used):
    need(key in english, f"code uses {key} but it has no English text")
# ts_wire_* are the server's English answers: nothing names one on the receiving side, TSLocalization.FromWire matches a sentence back to its template
# (Njord's njord_wire_ rule), so they are not "unused" for being absent from the code.
for key in [k for k in order if k not in used and not k.startswith("ts_wire_")]:
    need(False, f"{key} has English text but no code uses it")

# -- the language files -----------------------------------------------------------------------------------------------

notes = []
for lang in LANGS:
    path = ROOT / "Translations" / lang / FILE_NAME
    need(path.is_file(), f"{lang}: {path.relative_to(ROOT)} missing")
    if not path.is_file():
        continue
    raw = path.read_bytes()
    need(not raw.startswith(b"\xef\xbb\xbf"), f"{lang}: file has a UTF-8 BOM")
    try:
        data = json.loads(raw.decode("utf-8"))
    except Exception as e:      # noqa: BLE001
        need(False, f"{lang}: not valid UTF-8 JSON ({e})")
        continue
    need(isinstance(data, dict), f"{lang}: the file is not a JSON object")
    if not isinstance(data, dict):
        continue
    for key, text in data.items():
        need(key in english, f"{lang}: unknown key {key}")
        need(isinstance(text, str), f"{lang}: {key} is not a string")
        if key not in english or not isinstance(text, str):
            continue
        want = sorted(set(re.findall(r"\$\d+", english[key])))
        need(sorted(set(re.findall(r"\$\d+", text))) == want or text == "", f"{lang}: {key} must keep the placeholders {want}")
        need(re.search(r"\$(?!\d)", text) is None, f"{lang}: {key} holds a '$' that is not $1/$2 (Valheim would read it as a token)")
        need(re.search(r"\[[A-Za-z0-9_]+\]", text) is None, f"{lang}: {key} holds a [word] (a missing-token check would trip on it)")
        need("\n" not in text or "\n" in english[key], f"{lang}: {key} holds a line break the English has not")
    if lang == "English":
        need(data == english, "English JSON differs from the English compiled into the tables: run with --english")
    missing = [k for k in english if not data.get(k)]
    shown = ", ".join(missing[:6]) + (f" ... and {len(missing) - 6} more" if len(missing) > 6 else "")
    notes.append(f"{lang}: {len(english) - len(missing)} of {len(english)} keys" + (f" (English shows for: {shown})" if missing else ""))

print(f"  code uses {len(used)} tokens; English has {len(english)}, from {len(tables)} tables: {', '.join(tables)}")
for n in notes:
    print("  " + n)
print(f"check_translations: {len(fails)} failed of {checks} checks -> {'PASS' if not fails else 'FAIL'}")
for f in fails:
    print("  FAIL", f)
sys.exit(1 if fails else 0)
