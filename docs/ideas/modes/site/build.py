"""Rebuild data.js from the Markdown pages next door. Run: uv run docs/ideas/modes/site/build.py

It also reports what doesn't fit together: missing pictures, unknown Goods, broken needs between
technologies, and Factions without an entry.

With a folder as argument it also writes a copy there with all pictures packed into a few scripts,
for hosts that take only a small number of files.
"""

import base64
import colorsys
import html
import json
import re
import shutil
import sys
import unicodedata
from pathlib import Path

from PIL import Image

SITE = Path(__file__).resolve().parent
MODES = SITE.parent
IDEAS = MODES.parent
REPO = IDEAS.parent.parent
SOURCE = "https://github.com/ozokuz/NexusClash/blob/main/"
PAGES = [
    "basics",
    "short-economy",
    "long-combined",
    "production-chains",
    "environments",
    "research",
    "map-events",
    "glades",
]
FACTION_PAGES = [f"faction-economies-{i}" for i in (1, 2, 3, 4)]
LABELS = r"\*\*([^*]+?):\*\*\s*(.*)"
problems: list[str] = []
current = ""  # the page being parsed, for links within it


def slug(text: str) -> str:
    plain = unicodedata.normalize("NFKD", text).encode("ascii", "ignore").decode().lower()
    return re.sub(r"[^a-z0-9]+", "-", plain.replace("'", "")).strip("-")


def link(match: re.Match) -> str:
    text, target = match.groups()
    target = target.replace('"', "&quot;")
    file, _, anchor = target.partition("#")
    name = Path(file).stem or current
    if file == "README.md":
        name = "basics"
    if file.startswith(("http://", "https://")):
        return f'<a href="{target}">{text}</a>'
    if name in FACTION_PAGES:
        return f'<a href="#{"faction-" + anchor if anchor else "factions"}">{text}</a>'
    if name in PAGES and "/" not in file:
        return f'<a href="#{name}{"-" + anchor if anchor else ""}">{text}</a>'
    other = (MODES / file).resolve()
    if other.is_file() and other.is_relative_to(REPO):
        where = SOURCE + other.relative_to(REPO).as_posix() + ("#" + anchor if anchor else "")
        return f'<a href="{where}">{text}</a>'
    problems.append(f"{current}: link to nothing: {target}")
    return text


def inline(text: str) -> str:
    text = html.escape(text, quote=False)
    text = re.sub(r"\[([^\]]+)\]\(([^)\s]+)\)", link, text)
    text = re.sub(r"\*\*(.+?)\*\*", r"<b>\1</b>", text)
    text = re.sub(r"(?<![\w*])\*([^*\n]+?)\*(?!\w)", r"<i>\1</i>", text)
    return re.sub(r"`([^`]+)`", r"<code>\1</code>", text)


def picture(alt: str, path: str, page: str) -> dict | None:
    file = (MODES / path).resolve()
    if not file.is_file() or not file.is_relative_to(MODES / "art"):
        problems.append(f"{page}: no picture {path}")
        return None
    block = {"t": "img", "alt": alt, "src": path}
    if file.suffix != ".svg":
        with Image.open(file) as im:
            block["w"], block["h"] = im.size
        block["wide"] = block["w"] > 900
    return block


def goods(side: str) -> list[dict]:
    result = []
    for part in re.split(r"\s+\+\s+", side.strip()):
        found = re.match(r"(?:(\d+(?:\.\d+)?)\s+)?(.+)", part)
        if found:
            result.append({"n": found[1] or "", "good": found[2].strip()})
    return result


def recipe(line: str, page: str) -> dict | None:
    parts = [p.strip() for p in re.split(r"\s*(?:->|→)\s*", line)]
    if len(parts) != 3:
        problems.append(f"{page}: not a recipe: {line}")
        return None
    return {"in": goods(parts[0]), "by": parts[1], "out": goods(parts[2])}


def cells(line: str) -> list[str]:
    return [inline(c.strip()) for c in line.strip().strip("|").split("|")]


def blocks(lines: list[str], page: str) -> list[dict]:
    out: list[dict] = []
    i = 0
    while i < len(lines):
        line = lines[i]
        if not line.strip() or re.fullmatch(r"-{3,}", line.strip()):
            i += 1
        elif line.startswith("```"):
            end = next(j for j in range(i + 1, len(lines)) if lines[j].startswith("```"))
            body = [x for x in lines[i + 1 : end] if x.strip()]
            if line[3:].strip() == "chain":
                out.append({"t": "chain", "rows": [r for x in body if (r := recipe(x, page))]})
            else:
                problems.append(f"{page}: unexpected code block {line}")
            i = end + 1
        elif found := re.fullmatch(r"!\[(.*?)\]\((.+?)\)\s*", line):
            if block := picture(found[1], found[2], page):
                out.append(block)
            i += 1
        elif line.lstrip().startswith("|"):
            rows = []
            while i < len(lines) and lines[i].lstrip().startswith("|"):
                rows.append(cells(lines[i]))
                i += 1
            out.append({"t": "table", "head": rows[0], "rows": rows[2:]})
        elif line.startswith(">"):
            text = []
            while i < len(lines) and lines[i].startswith(">"):
                text.append(lines[i].lstrip("> "))
                i += 1
            paragraphs = [inline(p) for p in "\n".join(text).split("\n\n")]
            out.append({"t": "quote", "html": "".join(f"<p>{p}</p>" for p in paragraphs)})
        elif re.match(r"\s*(?:[-*]|\d+\.)\s", line):
            ordered = bool(re.match(r"\s*\d+\.", line))
            items: list[dict] = []
            while i < len(lines) and lines[i].strip():
                item = re.match(r"(\s*)(?:[-*]|\d+\.)\s+(.*)", lines[i])
                if item and len(item[1]) >= 2 and items:
                    items[-1].setdefault("sub", []).append(inline(item[2]))
                elif item:
                    label = re.match(LABELS, item[2])
                    said = label[2][:1].upper() + label[2][1:] if label else ""
                    items.append(
                        {"label": inline(label[1]), "html": inline(said), "raw": label[2]}
                        if label
                        else {"html": inline(item[2])}
                    )
                elif items:
                    items[-1]["html"] += " " + inline(lines[i].strip())
                i += 1
            out.append({"t": "list", "ordered": ordered, "items": items})
        else:
            text = []
            while (
                i < len(lines) and lines[i].strip() and not lines[i].startswith(("```", "|", "!["))
            ):
                if text and re.match(r"(?:[-*]|\d+\.)\s", lines[i]):
                    break
                text.append(lines[i].strip())
                i += 1
            out.append({"t": "p", "html": inline(" ".join(text))})
    return out


def parse(name: str) -> dict | None:
    global current
    current = name
    file = MODES / ("README.md" if name == "basics" else f"{name}.md")
    if not file.exists():
        problems.append(f"no page {name}.md yet")
        return None
    text = file.read_text()
    if name == "basics":
        # Only the shared terms and rules: the rest of the README is about the files.
        shared = re.search(r"^## Shared ground\n(.*?)(?=^## )", text, re.M | re.S)[1]
        text = "# Shared rules\n" + re.sub(r"^### ", "## ", shared, flags=re.M)
    title = re.search(r"^# (.+)$", text, re.M)[1]
    prefix = "faction" if name in FACTION_PAGES else name
    parts = re.split(
        r"^## (.+)$", text.split("\n", text[: text.index("# ")].count("\n") + 1)[-1], flags=re.M
    )
    page = {"id": name, "title": title, "lead": blocks(parts[0].splitlines(), name), "groups": []}
    used: set[str] = set()

    def unique(text: str) -> str:
        base = key = f"{prefix}-{slug(text)}"
        n = 2
        while key in used:
            key, n = f"{base}-{n}", n + 1
        used.add(key)
        return key

    for heading, body in zip(parts[1::2], parts[2::2], strict=True):
        bits = re.split(r"^### (.+)$", body, flags=re.M)
        entries = [
            {"title": t.strip(), "id": unique(t), "blocks": blocks(b.splitlines(), f"{name}: {t}")}
            for t, b in zip(bits[1::2], bits[2::2], strict=True)
        ]
        page["groups"].append(
            {
                "title": heading.strip(),
                "id": unique(heading),
                "blocks": blocks(bits[0].splitlines(), f"{name}: {heading}"),
                "entries": entries,
            }
        )
    return page


def factions(pages: list[dict]) -> list[dict]:
    """The 42 entries, joined with their colour, people and Rule from the older documents."""
    source = (IDEAS / "site/build.py").read_text()
    colours = dict(re.findall(r"\b([a-z]+):(#[0-9a-f]{6})", source))
    known = {
        "Clankers": ("Robots", "Robots are bought, never tire, and need power instead of food"),
        "Elarans": ("Humans", "Flexible people who can do every job, one at a time"),
    }
    table = r"^\| \d+ \| ([^|]+) \| ([^|]+) \| ([^|]+) \|"
    for name, people, rule in re.findall(
        table, (IDEAS / "factions-and-heroes.md").read_text(), re.M
    ):
        known[name.strip()] = (people.strip(), rule.strip())
    result = []
    entries = {e["title"]: e for p in pages for g in p["groups"] for e in g["entries"]}
    for name, (people, rule) in known.items():
        key = slug(re.sub(r"^The ", "", name)).replace("-", "")
        key = {
            "gildedmire": "gilded",
            "ratlineunion": "ratline",
            "quietsignal": "signal",
        }.get(key, key)
        if key not in colours:
            problems.append(f"no colour for {name} ({key})")
        entry = entries.pop(name, None)
        if entry is None:
            problems.append(f"no economy for {name}")
            continue
        red, green, blue = (
            int(colours.get(key, "#555555")[i : i + 2], 16) / 255 for i in (1, 3, 5)
        )
        hue, sat, value = colorsys.rgb_to_hsv(red, green, blue)
        rgb = colorsys.hsv_to_rgb(hue, sat * 0.6, min(value * 0.82, 0.5))
        rows = [b for b in entry["blocks"] if b["t"] == "table"]
        if not rows or len(rows[0]["rows"]) != 6:
            problems.append(f"{name}: expected six technologies")
        result.append(
            entry
            | {
                "id": f"faction-{slug(name)}",
                "people": people,
                "rule": rule,
                "colour": "#" + "".join(f"{round(c * 255):02x}" for c in rgb),
            }
        )
    problems.extend(
        f"unknown Faction {t}"
        for t in entries
        if entries[t]["blocks"] and slug(t) not in {"clankers"}
    )
    return result


def fields(entry: dict) -> dict[str, str]:
    return {
        i["label"]: i["raw"]
        for b in entry["blocks"]
        if b["t"] == "list"
        for i in b["items"]
        if "label" in i
    }


def tree(page: dict) -> list[dict]:
    techs = []
    for group in page["groups"]:
        for entry in group["entries"]:
            info = fields(entry)
            if "Tier" not in info or "Needs" not in info:
                continue
            split = [
                [x.strip(" .*") for x in re.split(r"[,;]", re.sub(r"\(.*?\)", "", info.get(k, "")))]
                for k in ("Needs", "Instead of")
            ]
            needs, forks = ([x for x in s if x and x.lower() != "none"] for s in split)
            tier = re.search(r"\b(IV|I{1,3})\b", info["Tier"])
            techs.append(
                {
                    "id": entry["id"],
                    "name": entry["title"],
                    "branch": group["title"],
                    "tier": ["I", "II", "III", "IV"].index(tier[1]) + 1 if tier else 1,
                    "needs": needs,
                    "forks": forks,
                    "icon": next((b["src"] for b in entry["blocks"] if b["t"] == "img"), None),
                    "does": inline(info.get("Does", "")[:1].upper() + info.get("Does", "")[1:]),
                }
            )
    by_name = {t["name"]: t for t in techs}
    for t in techs:
        for other in t["needs"] + t["forks"]:
            if other not in by_name:
                problems.append(f"research: {t['name']} names unknown technology {other}")
        for other in t["forks"]:
            if other in by_name and t["name"] not in by_name[other]["forks"]:
                problems.append(f"research: {other} doesn't exclude {t['name']} back")
        for other in t["needs"]:
            if other in by_name and by_name[other]["tier"] > t["tier"]:
                problems.append(f"research: {t['name']} needs the later {other}")
    return techs


def pack(out: Path, text: str) -> None:
    """Copies the site to `out`, with the pictures it uses as base64 in art-N.js files."""
    out.mkdir(parents=True, exist_ok=True)
    for name in ("style.css", "app.js", "data.js", "picks.js"):
        shutil.copy(SITE / name, out / name)
    shutil.copytree(SITE / "fonts", out / "fonts", dirs_exist_ok=True)
    packs: list[dict[str, str]] = [{}]
    size = 0
    for path in sorted(set(re.findall(r'"(art/[^"]+?\.(?:webp|svg|png))"', text))):
        code = base64.b64encode((MODES / path).read_bytes()).decode()
        if size + len(code) > 4_000_000:
            packs.append({})
            size = 0
        packs[-1][path] = code
        size += len(code)
    tags = ""
    for number, part in enumerate(packs, 1):
        body = json.dumps(part, separators=(",", ":"))
        (out / f"art-{number}.js").write_text(f"Object.assign(window.ART ||= {{}}, {body});\n")
        tags += f'<script src="art-{number}.js"></script>\n'
    page = (SITE / "index.html").read_text().replace('data-base="../"', 'data-base=""')
    page = page.replace('<script src="app.js">', tags + '<script src="app.js">')
    page = page.replace(
        'tabindex="-1"></main>', 'tabindex="-1"><p class="wait">Loading…</p></main>'
    )
    (out / "index.html").write_text(page)


def main() -> None:
    pages = [p for n in PAGES if (p := parse(n))]
    kits = [p for n in FACTION_PAGES if (p := parse(n))]
    icons = {
        f.stem: f"art/production-chains/goods/{f.name}"
        for f in sorted((MODES / "art/production-chains/goods").glob("*.svg"))
    }
    research = next((p for p in pages if p["id"] == "research"), None)
    data = {
        "pages": pages,
        "factions": factions(kits),
        "apart": [
            {"title": g["title"], "blocks": g["blocks"], "from": p["id"]}
            for p in kits
            for g in p["groups"]
            if g["blocks"]
        ],
        "icons": icons,
        "tree": tree(research) if research else [],
    }
    shared = {
        i["good"]
        for p in pages
        for g in p["groups"]
        for e in [g, *g["entries"]]
        for b in e["blocks"]
        if b["t"] == "chain"
        for r in b["rows"]
        for i in r["in"] + r["out"]
    }
    problems.extend(f"no icon for shared Good {g}" for g in sorted(shared) if slug(g) not in icons)
    targets = {p["id"] for p in pages} | {"factions"} | {f["id"] for f in data["factions"]}
    targets |= {x["id"] for p in pages for g in p["groups"] for x in [g, *g["entries"]]}
    everything = json.dumps(data, ensure_ascii=False)
    for found in sorted(set(re.findall(r'href=\\"#([^"\\]+)', everything)) - targets):
        problems.append(f"broken link to #{found}")
    text = json.dumps(data, ensure_ascii=False, separators=(",", ":"))
    text = re.sub(r',"raw":"(?:[^"\\]|\\.)*"', "", text)
    (SITE / "data.js").write_text(f"// Generated by build.py\nwindow.IDEAS={text};\n")
    print(
        f"{len(pages)} pages, {len(data['factions'])} Factions, {len(data['tree'])} technologies, "
        f"{len(text) // 1024} KB"
    )
    for problem in problems:
        print(" !", problem)
    if len(sys.argv) > 1:
        pack(Path(sys.argv[1]), text)


if __name__ == "__main__":
    main()
