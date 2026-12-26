"""Writes the icons of Schemes, Patents and shocks: python3 icons.py. 64 x 64, drawn inside a circle of radius 28."""
from math import cos, sin, pi
from pathlib import Path

CREAM, WOOD, WOODD, STEEL, GOLD, RED, GREEN, TEAL, VIOLET, DARK, STONE, SKIN = (
    "#cbbf9f", "#a0774c", "#6f5037", "#95a0aa", "#c39d4e", "#ad5140", "#73965c", "#4a8b96", "#836ba8", "#454956", "#8a8a84", "#b98f70")
INK = "#1d1b21"


def tag(name, fill, w=1.8, **k):
    a = " ".join(f'{x.replace("_", "-")}="{y}"' for x, y in k.items())
    return f'<{name} {a} fill="{fill}" stroke="{INK}" stroke-width="{w}" stroke-linejoin="round" stroke-linecap="round"/>'


def P(d, fill, w=1.8, **k): return tag("path", fill, w, d=d, **k)
def R(x, y, a, b, fill, r=1, w=1.8, **k): return tag("rect", fill, w, x=x, y=y, width=a, height=b, rx=r, **k)
def C(x, y, r, fill, w=1.8): return tag("circle", fill, w, cx=x, cy=y, r=r)
def E(x, y, a, b, fill, w=1.8): return tag("ellipse", fill, w, cx=x, cy=y, rx=a, ry=b)


def L(d, col, w=3, edge=True):
    """A line with a dark edge, so it reads on any ground."""
    s = f'fill="none" stroke-linecap="round" stroke-linejoin="round"'
    out = f'<path d="{d}" {s} stroke="{INK}" stroke-width="{w + 2.4}"/>' if edge else ""
    return out + f'<path d="{d}" {s} stroke="{col}" stroke-width="{w}"/>'


def G(body, t): return f'<g transform="{t}">{body}</g>'


def gear(x, y, r, n, fill, hole=DARK):
    pts = []
    for i in range(n):
        for off, rr in ((-0.3, r * 0.76), (-0.2, r), (0.2, r), (0.3, r * 0.76)):
            a = (i + off) * 2 * pi / n
            pts.append(f"{x + rr * cos(a):.1f} {y + rr * sin(a):.1f}")
    return P("M" + "L".join(pts) + "Z", fill) + C(x, y, r * 0.3, hole)


def coin(x, y, r=6): return C(x, y, r, GOLD) + L(f"M{x} {y - r * .45}V{y + r * .45}", "#7d6230", 1.6, False)
def paper(x, y, w, h, lines=3, fill=CREAM):
    return R(x, y, w, h, fill) + "".join(L(f"M{x + 4} {y + 6 + i * 5}H{x + w - (4 if i % 2 == 0 else 9)}", "#7a6d55", 1.7, False) for i in range(lines))
def seal(x, y, c=RED, r=5): return P(f"M{x - 3} {y + 3}l-2 9 5-3 5 3-2-9Z", c) + C(x, y, r, c)
def arrow(x, y, up=True, c=GREEN, k=1.0):
    s = -1 if up else 1
    return P(f"M{x} {y + 12 * s * k}l{8 * k} {-9 * s * k}h{-4.5 * k}v{-12 * s * k}h{-7 * k}v{12 * s * k}h{-4.5 * k}Z", c)
def house(x, y, w, h, wall=CREAM, roof=DARK):
    return R(x, y, w, h, wall) + P(f"M{x - 4} {y + 1}L{x + w / 2} {y - h * .62}L{x + w + 4} {y + 1}Z", roof)
def crate(x, y, s, fill=WOOD): return R(x, y, s, s, fill) + L(f"M{x + 2.5} {y + 2.5}L{x + s - 2.5} {y + s - 2.5}", WOODD, 2.2, False) + R(x, y, s, s, "none")
def stake(x, c, flag=1): return R(x - 2, 14, 4, 36, WOOD) + P(f"M{x + 2 * flag} 15h{16 * flag}l{-4 * flag} 5.5 {4 * flag} 5.5h{-16 * flag}Z", c)


ICONS = {
    # Schemes
    "strike": L("M22 54L32 28", WOOD, 3) + G(R(-17, -10, 34, 20, CREAM), "translate(35 22) rotate(-10)")
        + G(L("M-7 -5L7 5M7 -5L-7 5", RED, 3.2, False), "translate(35 22) rotate(-10)") + P("M17 44q-3-5 1-7l10 0q4 2 2 6l-3 6h-8Z", SKIN) + L("M20 40.5h8M20 44h8", "#7f5c46", 1.3, False),
    "false-shortage": R(9, 14, 46, 4, WOODD) + R(9, 34, 46, 4, WOODD) + R(9, 52, 46, 4, WOODD) + P("M9 14v42M55 14v42", "none", 3)
        + G(crate(0, 0, 13), "translate(14 39)") + L("M36 24h12v10h-12zM16 24h12v10h-12z", STEEL, 1.5, False).replace('stroke-width="1.5"', 'stroke-width="1.5" stroke-dasharray="3 3"') + arrow(43, 42, True, RED, 0.72),
    "phantom-ship": P("M12 40h40l-7 12h-26Z", "none", 2.2).replace(INK, STEEL).replace("/>", ' stroke-dasharray="4 3"/>') + E(32, 22, 20, 10, STEEL).replace("/>", ' opacity=".55"/>')
        + L("M20 31v9M44 31v9M32 32v8", STEEL, 1.6, False) + L("M28 19q0-4 4-4t4 4q0 3-4 5M32 28v.2", CREAM, 2.6),
    "forged-claim": R(14, 12, 4, 40, WOOD) + P("M18 13h18l-4 6 4 6h-18Z", TEAL) + R(44, 24, 4, 28, WOOD) + P("M44 25h-18l4 6-4 6h18Z", RED) + E(31, 52, 22, 4, WOODD) + L("M27 41l8 7M35 41l-8 7", CREAM, 2.4),
    "toll-gate": R(10, 26, 9, 28, WOODD) + R(8, 22, 13, 6, STONE) + G(R(0, -3, 40, 7, CREAM) + R(7, -3, 7, 7, RED, 0) + R(21, -3, 7, 7, RED, 0) + R(35, -3, 5, 7, RED, 0), "translate(16 30) rotate(-20)") + coin(43, 44, 9) + C(14.5, 31, 3, GOLD),
    "leaked-books": P("M8 18q12-5 24 2v32q-12-7-24-2Z", CREAM) + P("M56 18q-12-5-24 2v32q12-7 24-2Z", CREAM) + L("M13 25q7-2 14 1M13 31q7-2 14 1M13 37q7-2 14 1", "#7a6d55", 1.7, False)
        + P("M36 31q8-10 17 0q-9 9-17 0Z", "#e4dcc6") + C(44.5, 31, 4, TEAL) + C(44.5, 31, 1.4, INK, 0),
    "planted-rumour": P("M10 20h34v32h-30q-4 0-4-4Z", CREAM) + R(15, 25, 12, 9, STEEL, 0) + L("M31 27h8M31 32h8M15 40h24M15 45h18", "#7a6d55", 1.8, False) + P("M34 10h20v14h-11l-6 6v-6h-3Z", RED) + arrow(44, 16, False, CREAM, 0.42),
    "straw-buyer": P("M18 56l4-24h20l4 24Z", WOOD) + L("M27 36v18M37 36v18", WOODD, 1.6, False) + C(32, 24, 8, GOLD) + L("M28 23h1M35 23h1M29 28h6", INK, 2, False) + P("M17 19h30M23 19l2-10h14l2 10Z", DARK) + L("M22 36l-9 6M42 36l9 6", GOLD, 3) + coin(12, 44, 5),
    "inspector": C(27, 26, 15, "#a9c4c6") + C(27, 26, 15, "none", 6) + '<circle cx="27" cy="26" r="15" fill="none" stroke="#c39d4e" stroke-width="3"/>' + L("M38 37L51 51", WOOD, 5.5) + G(crate(0, 0, 13), "translate(20.5 20)") + C(31, 23, 2.5, RED, 1),
    "lost-paperwork": G(paper(0, 0, 20, 26), "translate(14 12) rotate(-14)") + G(paper(0, 0, 20, 26), "translate(33 9) rotate(12)") + P("M12 40h40v14h-40Z", WOOD) + P("M24 44h16v4h-16Z", WOODD),
    "watchman": P("M22 22h20l3 26h-26Z", GOLD) + R(24, 26, 16, 18, "#e2b85e", 1) + P("M32 29q6 7 0 13q-6-6 0-13Z", RED, 1.2) + R(18, 47, 28, 6, DARK) + P("M20 22l5-7h14l5 7Z", DARK) + L("M26 14q6-9 12 0", STEEL, 2.4),
    "paid-up-policy": P("M32 8l21 7q1 26-21 41q-22-15-21-41Z", TEAL) + P("M32 14l15 5q0 19-15 30q-15-11-15-30Z", CREAM) + L("M24 30l6 7 11-13", GREEN, 4),
    "lights-on": house(13, 30, 38, 22, WOODD) + R(18, 36, 8, 9, "#e2a33f") + R(38, 36, 8, 9, "#e2a33f") + R(28, 38, 8, 14, "#e2a33f") + P("M47 7a9 9 0 1 0 8 13a8 8 0 0 1-8-13Z", CREAM),
    "open-day": L("M8 16q24 12 48 0", CREAM, 1.8) + "".join(P(f"M{x} {y}h8l-4 9Z", c) for x, y, c in ((11, 19, RED), (22, 22, TEAL), (33, 22, GOLD), (44, 19, GREEN)))
        + P("M20 54v-13q12-14 24 0v13Z", WOOD) + P("M26 54v-11q6-7 12 0v11Z", "#e2a33f") + P("M20 54v-13l-9 3v14Z", WOODD) + P("M44 54v-13l9 3v14Z", WOODD),
    # Patents
    "cold-crucible": P("M14 26h36l-6 24h-24Z", DARK) + E(32, 26, 18, 5.5, STEEL) + L("M32 5v14M26 8.5l12 7M38 8.5l-12 7", "#9fc3cf", 2.4) + L("M24 54h16", STONE, 4) + L("M28 34v9M36 34v9", "#9fc3cf", 2, False),
    "pneumatic-post": L("M10 48h18q8 0 8-8v-10q0-8 8-8h10", STEEL, 9) + L("M10 48h18q8 0 8-8v-10q0-8 8-8h10", "#5d6872", 3, False) + G(R(-9, -6, 18, 12, GOLD, 5) + R(-3, -6, 6, 12, WOODD, 0), "translate(20 27) rotate(-14)") + L("M7 22h5M6 29h4", CREAM, 1.8, False),
    "folding-walls": P("M8 24l12-6v28l-12 6Z", CREAM) + P("M20 18l12 6v28l-12-6Z", WOOD) + P("M32 24l12-6v28l-12 6Z", CREAM) + P("M44 18l12 6v28l-12-6Z", WOOD) + R(24, 34, 5, 13, DARK, 0) + L("M20 11h24M39 7l5 4-5 4M25 7l-5 4 5 4", GOLD, 2.4),
    "deep-drill": R(21, 8, 22, 9, DARK) + R(27, 17, 10, 8, STEEL) + P("M23 25h18l-9 31Z", STEEL) + L("M25 31l13-3M27 38l9-3M29 45l5-2", INK, 2, False) + P("M8 34h13l4 14-17 4ZM56 34h-13l-4 14 17 4Z", WOODD) + C(14, 43, 2.6, GOLD, 1) + C(50, 41, 2.6, GOLD, 1),
    "fast-telegraph": R(30, 14, 5, 42, WOODD) + R(17, 19, 31, 4, WOOD) + R(21, 29, 23, 4, WOOD) + C(20, 16, 3, TEAL) + C(45, 16, 3, TEAL) + P("M50 24l-11 14h7l-5 14 14-18h-8l6-10Z", GOLD) + L("M8 21q5 4 10-4", STEEL, 1.8),
    "good-enough": L("M32 18v32M16 22h32", STEEL, 3) + C(32, 17, 3.5, GOLD) + P("M8 36h16q-2 8-8 8t-8-8Z", GOLD) + P("M40 36h16q-2 8-8 8t-8-8Z", GOLD) + L("M16 22l-7 14M16 22l7 14M48 22l-7 14M48 22l7 14", CREAM, 1.4, False)
        + G(crate(0, 0, 9), "translate(11.5 27)") + P("M43 36l2-8 6-2 4 10Z", STONE) + R(22, 50, 20, 5, DARK),
    "double-entry": R(10, 12, 44, 40, CREAM) + L("M32 13v38", "#7a6d55", 2, False) + L("M15 20h12M15 26h8M15 32h12M37 20h12M37 26h12M37 32h8", "#7a6d55", 1.8, False) + L("M17 43h9", RED, 3.4) + L("M38 43h9M42.5 38.5v9", GREEN, 3.4),
    "delayed-ledger": G(paper(0, 0, 28, 36, 5), "translate(10 11)") + C(42, 42, 13, STEEL) + C(42, 42, 9.5, CREAM, 1.2) + L("M42 35v7l5 3", INK, 2.2, False),
    "party-wall": house(7, 28, 22, 24, WOOD) + house(35, 28, 22, 24, STEEL) + R(27, 18, 10, 36, RED, 0) + L("M27.5 25h9M27.5 32h9M27.5 39h9M27.5 46h9M32 18v7M32 32v7M32 46v7", "#6d3026", 1.5, False),
    "makers-mark": R(12, 34, 40, 20, CREAM) + P("M26 12q6-6 12 0l-3 12h-6Z", WOOD) + P("M21 24h22v8h-22Z", DARK) + G(gear(0, 0, 8, 8, RED, CREAM), "translate(32 44)"),
    "golden-clause": G(paper(0, 0, 32, 40, 4), "translate(12 9)") + R(26, 34, 24, 19, GOLD, 2) + L("M31 33v-5q7-10 14 0v5", STEEL, 3) + C(38, 42, 2.8, INK, 0) + L("M38 42v6", INK, 2.4, False),
    "self-winding-engine": gear(29, 35, 18, 10, STEEL) + C(29, 35, 8, DARK) + L("M29 35h17", GOLD, 4) + P("M46 35q-2-10 7-10q5 5 0 10q5 5 0 10q-9 0-7-10Z", GOLD) + L("M11 17q6-9 17-8M24 5l5 4-5 4", CREAM, 2.2),
    # Shocks of the worlds, and what a building is covered with
    "wet-week": P("M14 34q-7-1-6-8t9-8q3-9 13-8 8 0 11 7 12-1 13 8 0 8-8 9Z", STEEL) + L("M17 40l-3 8M27 40l-4 11M37 40l-3 8M47 40l-4 11", TEAL, 3) + L("M14 27q3-4 7-3M29 16q5-2 8 2", CREAM, 1.8, False),
    "flare": "".join(L(f"M{32 + 19 * cos(a):.1f} {30 + 19 * sin(a):.1f}L{32 + (26 if i % 2 else 23) * cos(a):.1f} {30 + (26 if i % 2 else 23) * sin(a):.1f}", GOLD, 3) for i, a in enumerate(k * pi / 6 for k in range(12) if k not in (2, 3, 4)))
        + C(32, 30, 13, GOLD) + C(32, 30, 7.5, "#f0e2b4", 0) + P("M8 56h48l-8-12-8 5-9-8-9 9-7-4Z", DARK),
    "cover": house(14, 26, 36, 26, STONE) + G(R(-24, -3, 48, 6, WOOD) + R(-24, 5, 48, 6, WOODD) + R(-24, 13, 48, 6, WOOD), "translate(32 33) rotate(-5)") + C(13, 36, 1.4, INK, 0) + C(51, 33, 1.4, INK, 0) + E(17, 53, 8, 4.5, CREAM) + E(32, 54, 8, 4.5, CREAM) + E(47, 53, 8, 4.5, CREAM),
}

out = Path(__file__).resolve().parent / "icons"
for name, body in ICONS.items():
    (out / f"{name}.svg").write_text(f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 64 64">{body}</svg>\n')
print(len(ICONS), "icons")
