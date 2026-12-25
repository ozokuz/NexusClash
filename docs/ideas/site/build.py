"""Rebuild data.js from ../factions-and-heroes.md. Run: uv run docs/ideas/site/build.py"""

import base64
import colorsys
import json
import re
import struct
import unicodedata
from pathlib import Path

SITE = Path(__file__).resolve().parent
IDEAS = SITE.parent
ICONS = IDEAS / "concept-art" / "icons"

# The colours the ability icons were drawn on. The page uses a muted version, see muted().
COLOURS = dict(
    pair.split(":")
    for pair in """
    clankers:#1f6470 elarans:#274f96 tailwrights:#1d6f8f sylvaren:#2c6b3c underkarn:#8a4b2a
    snaggletooths:#4f6b26 unresting:#2d5a4e mycelate:#7b3a5c combhold:#93600f windhoof:#8b5a26
    torrin:#5b6774 brineguard:#1c5b78 echoveil:#4a3564 facetborn:#2d6f92 cogwick:#7d5a1c
    gorrakai:#6b3420 blackquill:#2e3f5a gilded:#6d6a1e aeonshell:#4d6330 cinderhoard:#8a3a12
    rimefolk:#3c76a0 pyrekin:#8f2f12 gelatinate:#2f7a4a silkbound:#51407c ninecourts:#8a4a63
    masquerade:#6a2446 ratline:#a3432f tempestari:#35537f athenaeum:#5a4326 nullborn:#3c2465
    larderfolk:#8a5a1c thistledown:#4f7f3a kilnborn:#8c4a22 lingering:#2c5560 somnari:#4a3b80
    greyfall:#3f4a58 gambit:#3b3f4d fablefolk:#7a4a1e monoliths:#7d3348 signal:#2b5a5e
    afterimage:#27558f registry:#701c2c
    """.split()
)
LABELS = {"blackquill_crows_nest": "Crow's Nest"}
SMALL_WORDS = {"and", "in", "under", "of", "the"}


def muted(code: str) -> str:
    """Greyer and darker, so the backdrop stays quieter than the models."""
    red, green, blue = (int(code[i : i + 2], 16) / 255 for i in (1, 3, 5))
    hue, saturation, value = colorsys.rgb_to_hsv(red, green, blue)
    rgb = colorsys.hsv_to_rgb(hue, saturation * 0.55, value * 0.82)
    return "#" + "".join(f"{round(c * 255):02x}" for c in rgb)


def words(text: str) -> list[str]:
    plain = unicodedata.normalize("NFKD", text).encode("ascii", "ignore").decode().lower()
    return re.findall(r"[a-z0-9]+", plain.replace("'", ""))


def webp_size(path: Path) -> tuple[int, int]:
    head = path.read_bytes()[:30]
    if head[12:16] != b"VP8X":
        raise ValueError(f"{path.name}: expected a WebP with transparency")
    width, height = (struct.unpack("<I", head[i : i + 3] + b"\0")[0] + 1 for i in (24, 27))
    return width, height


def embed(path: Path, kind: str) -> str:
    """Pictures live inside data.js, so the page never has to load one later."""
    return f"data:image/{kind};base64,{base64.b64encode(path.read_bytes()).decode()}"


def image(path: Path) -> dict:
    width, height = webp_size(path)
    return {"src": embed(path, "webp"), "w": width, "h": height}


def parse_heroes(block: str, key: str, files: list[Path]) -> list[dict]:
    heroes = []
    # Homes first: Sir Bumble of the Wax Gate would match his own building too.
    homes = {}
    for name in re.findall(r"- \*\*Home, (.+?):", block):
        stem = "_".join([key, *words(name.removeprefix("The "))])
        homes[name] = next(f for f in files if f.stem == stem)
        files.remove(homes[name])
    for line in block.splitlines():
        ability = re.match(r"\s*- \*\*(P|1|2|SP|S), (.+?):\*\* (.+)", line)
        home = re.match(r"\s*- \*\*Home, (.+?):\*\* (.+)", line)
        hero = re.match(r"\s*- \*\*([^*]+)\*\*,? (.+)", line)
        if ability:
            slot, name, text = ability.groups()
            icon = ICONS / key / ("_".join(words(name)) + ".svg")
            if not icon.exists():
                raise FileNotFoundError(icon)
            heroes[-1]["abilities"].append(
                {
                    "slot": slot,
                    "name": name,
                    "text": text,
                    "icon": embed(icon, "svg+xml"),
                }
            )
        elif home:
            name, text = home.groups()
            heroes[-1]["home"] = {"name": name, "text": text, "img": image(homes[name])}
        elif hero:
            name, about = hero.groups()
            known = set(words(name))
            found = [f for f in files if set(f.stem.split("_")[1:]) <= known]
            if len(found) != 1:
                raise ValueError(f"{name}: expected one picture, found {found}")
            files.remove(found[0])
            about = about[0].upper() + about[1:]
            heroes.append({"name": name, "about": about, "img": image(found[0]), "abilities": []})
    if len(heroes) != 2 or any(
        [a["slot"] for a in h["abilities"]] != ["P", "1", "2", "SP", "S"] or "home" not in h
        for h in heroes
    ):
        raise ValueError(f"{key}: expected two Heroes, each with P, 1, 2, SP, S and a Home")
    return heroes


def parse_faction(heading: str, body: str, overview: dict) -> dict:
    number, name, people = re.fullmatch(r"(?:(\d+)\. )?(.+?) \((.+)\)", heading).groups()
    key = re.search(r"cards/(\w+)\.png", body).group(1)
    files = sorted((SITE / "img").glob(f"{key}_*.webp"))
    before, _, hero_block = body.partition("- **Heroes:**\n")
    if not hero_block:
        before, hero_block = "", body
    hero_block, _, after = hero_block.partition("\n**Other versions:**")
    faction = {
        "id": key,
        "number": int(number) if number else None,
        "name": name,
        "people": people,
        "colour": muted(COLOURS[key]),
        "heroes": parse_heroes(hero_block, key, files),
        "facts": [],
        "versions": [
            {"name": n, "text": t} for n, t in re.findall(r"^- \*\*(.+?):\*\* (.+)", after, re.M)
        ],
        "overlaps": [],
        **overview.get(name, {}),
    }
    faction["props"] = []
    for file in files:
        label = " ".join(
            w if i and w in SMALL_WORDS else w.capitalize()
            for i, w in enumerate(file.stem.split("_")[1:])
        )
        faction["props"].append({"name": LABELS.get(file.stem, label), "img": image(file)})
    intro = []
    for line in before.splitlines():
        fact = re.match(r"- \*\*(.+?):\*\* (.+)", line)
        if fact and fact[1] == "Rule":
            faction["rule"] = fact[2]
        elif fact:
            faction["facts"].append({"name": fact[1], "text": fact[2]})
        elif line and not line.startswith(("!", "-")):
            intro.append(line)
    if intro:
        faction["tagline"], *faction["notes"] = intro
    return faction


def main() -> None:
    text = (IDEAS / "factions-and-heroes.md").read_text(encoding="utf-8")
    overview = {
        name: {"short": short, "tech": tech}
        for name, short, tech in re.findall(
            r"^\| \d+ \| (.+?) \| .+? \| (.+?) \| (Low|Medium|High) \|$", text, re.M
        )
    }
    table = text.split("| Group | Factions | Why together |")[1].split("\n\n")[0]
    groups = [
        {"name": name, "factions": members.split(", "), "why": why}
        for name, members, why in re.findall(r"^\| \d+\. (.+?) \| (.+?) \| (.+?) \|$", table, re.M)
    ]
    grouped = [name for group in groups for name in group["factions"]]
    if sorted(grouped) != sorted(overview):
        raise ValueError("every Faction in the overview must be in exactly one group")
    factions = [
        parse_faction(heading, body, overview)
        for heading, body in re.findall(
            r"^### ([^\n]+)\n(.*?)(?=^#{2,3} |^---$|\Z)", text, re.M | re.S
        )
    ]
    names = {f["name"].removeprefix("The "): f for f in factions}
    block = text.split("**Keeping similar Factions apart:**")[1].split("\n\n")[1]
    for left, why in re.findall(r"^- (.+?): (.+)", block, re.M):
        group = [f for n, f in names.items() if n in left]
        for faction in group:
            others = [f["id"] for f in group if f is not faction]
            faction["overlaps"].append({"with": others, "why": why[0].upper() + why[1:]})
    if len(factions) != 42 or len(overview) != 40:
        raise ValueError(
            f"expected 42 factions and 40 overview rows, got {len(factions)} and {len(overview)}"
        )
    ids = {f["name"]: f["id"] for f in factions}
    for group in groups:
        group["factions"] = [ids[name] for name in group["factions"]]
    data = json.dumps(factions, ensure_ascii=False, indent=1)
    plan = json.dumps(groups, ensure_ascii=False, indent=1)
    (SITE / "data.js").write_text(
        f"// Generated by build.py\nwindow.FACTIONS = {data};\nwindow.GROUPS = {plan};\n",
        encoding="utf-8",
    )
    print(f"{len(factions)} factions, {sum(len(f['props']) for f in factions)} other models")


if __name__ == "__main__":
    main()
