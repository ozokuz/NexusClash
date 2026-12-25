"""Draws goods/<slug>.svg, one icon for each Good. Run: uv run docs/ideas/modes/art/production-chains/icons.py

64 x 64, transparent, inside a circle of radius 28. Flat facets with a dark outline, light from the top left.
"""

import math
from pathlib import Path

OUT = Path(__file__).resolve().parent / "goods"
INK = "#1a1b21"
ICONS = {}


def icon(slug):
    def add(fn):
        ICONS[slug] = fn
        return fn
    return add


def p(d, fill, w=1.6, stroke=INK, extra=""):
    if isinstance(d, (list, tuple)):
        d = "M" + "L".join(f"{x:g} {y:g}" for x, y in d) + "Z"
    return f'<path d="{d}" fill="{fill}" stroke="{stroke}" stroke-width="{w}" stroke-linejoin="round" stroke-linecap="round"{extra}/>'


def f(d, fill, extra=""):
    """A facet with no outline."""
    if isinstance(d, (list, tuple)):
        d = "M" + "L".join(f"{x:g} {y:g}" for x, y in d) + "Z"
    return f'<path d="{d}" fill="{fill}"{extra}/>'


def l(d, stroke, w=2.0):
    return f'<path d="{d}" fill="none" stroke="{stroke}" stroke-width="{w}" stroke-linecap="round" stroke-linejoin="round"/>'


def c(x, y, r, fill, w=1.6):
    return f'<circle cx="{x}" cy="{y}" r="{r}" fill="{fill}" stroke="{INK}" stroke-width="{w}"/>'


def e(x, y, rx, ry, fill, w=1.6, rot=0):
    return f'<ellipse cx="{x}" cy="{y}" rx="{rx}" ry="{ry}" fill="{fill}" stroke="{INK}" stroke-width="{w}" transform="rotate({rot} {x} {y})"/>'


def g(s, t):
    return f'<g transform="{t}">{s}</g>'


def block(x, y, w, h, d, top, left, right):
    """A bar seen from above: its front face w x h at (x, y), going back by d."""
    return (p([(x, y), (x + d, y - d * .6), (x + d + w, y - d * .6), (x + w, y)], top) + p([(x, y), (x + w, y), (x + w, y + h), (x, y + h)], left)
            + p([(x + w, y), (x + w + d, y - d * .6), (x + w + d, y - d * .6 + h), (x + w, y + h)], right))


def rock(x, y, s, light, mid, dark):
    """A faceted lump."""
    q = lambda *a: [(x + i * s, y + j * s) for i, j in a]
    return (p(q((-10, 3), (-7, -6), (1, -9), (9, -5), (11, 4), (5, 9), (-6, 9)), mid) + f(q((-9, 2.6), (-6.4, -5.4), (1, -8), (-1, -1)), light)
            + f(q((1, -8), (8.3, -4.5), (10, 3.6), (3, 2), (-1, -1)), mid) + f(q((-1, -1), (3, 2), (10, 3.8), (4.6, 8.2), (-1, 8.2)), dark))


def heap(cols, s=1.0):
    return "".join(rock(x, y, k * s, *cols) for x, y, k in ((22, 41, 1.15), (43, 42, 1.2), (32, 26, 1.35)))


def gem(x, y, w, h, light, mid, dark):
    return (p([(x, y - h), (x + w, y - h * .35), (x + w * .8, y + h * .75), (x, y + h), (x - w * .8, y + h * .75), (x - w, y - h * .35)], mid)
            + f([(x, y - h + 1.6), (x - w + 1, y - h * .35), (x - w * .7, y + h * .7), (x - w * .15, y - h * .2)], light)
            + f([(x + w - 1, y - h * .35), (x + w * .72, y + h * .72), (x, y + h - 1.4), (x - w * .15, y - h * .2)], dark))


def bottle(x, y, k, glass, fill, cork="#8a6a48"):
    s = (p("M-4 -15V-7C-11 -4 -12 1 -12 6V15C-12 18 -10 19 -8 19H8C10 19 12 18 12 15V6C12 1 11 -4 4 -7V-15Z", glass)
         + f("M-10.6 5C-7 3 -3 7 1 5S8 3 10.6 5V15C10.6 17 9.5 17.8 8 17.8H-8C-9.5 17.8 -10.6 17 -10.6 15Z", fill)
         + p("M-5 -20H5V-14H-5Z", cork) + l("M-8 1V11", "#e9ece8", 2.2))
    return g(s, f"translate({x} {y}) scale({k})")


def gear(x, y, r, m, hole, n=9, teeth=1.28):
    pts = []
    for i in range(n):
        for a, q in ((-.34, 1), (-.2, teeth), (.2, teeth), (.34, 1)):
            t = 2 * math.pi * (i + a) / n - 1.57
            pts.append((round(x + r * q * math.cos(t), 1), round(y + r * q * math.sin(t), 1)))
    return p(pts, m) + c(x, y, r * .42, hole)


def drop(x, y, k, light, mid):
    return g(p("M0 -20C6 -10 13 -3 13 6A13 13 0 0 1 -13 6C-13 -3 -6 -10 0 -20Z", mid) + l("M-7.5 5A8 8 0 0 0 -2 13", light, 3), f"translate({x} {y}) scale({k})")


def loglike(bark, barkl, end, ringc):
    one = lambda x, y: (p(f"M{x} {y - 8.5}L{x + 26} {y - 17.5}A8.5 8.5 0 0 1 {x + 26} {y - .5}L{x} {y + 8.5}Z", bark) + l(f"M{x + 6} {y - 7}L{x + 25} {y - 13.7}", barkl, 2)
                        + c(x, y, 8.5, end) + f'<circle cx="{x}" cy="{y}" r="5" fill="none" stroke="{ringc}" stroke-width="1.6"/><circle cx="{x}" cy="{y}" r="1.6" fill="{ringc}"/>')
    return g(one(28, 25) + one(16.5, 41) + one(34, 47), "translate(3 5) scale(.84)")


# --- Raw, Forest World

@icon("wood")
def _(): return loglike("#6d4d36", "#8b6748", "#c9a271", "#8d6841")


@icon("ore")
def _():
    s = heap(("#a07a66", "#7d5a4b", "#583d35"))
    return s + "".join(p(a, "#d79a5b", 1) for a in ([(28, 22), (32, 19), (35, 23), (31, 26)], [(17, 38), (21, 36), (23, 40), (19, 42)], [(42, 39), (47, 38), (48, 42), (44, 44)], [(34, 31), (38, 29), (39, 33)]))


@icon("crystal")
def _():
    a = ("#a9dbe6", "#66a9bd", "#3e7489")
    return g(gem(0, 0, 7, 17, *a), "translate(17 38) rotate(-24)") + g(gem(0, 0, 7, 17, *a), "translate(47 38) rotate(24)") + gem(32, 31, 10, 26, *a)


@icon("stone")
def _(): return heap(("#b4b6b6", "#8b8f93", "#60656c"))


@icon("clay")
def _():
    return (p("M8 45C8 34 15 32 20 27C25 18 35 15 41 22C44 28 55 32 56 43C56 50 48 51 32 51S8 51 8 45Z", "#b0694a") + f("M11 43C12 36 18 34 23 28C27 21 34 19 38 22C30 27 27 33 20 38C16 41 13 45 11 43Z", "#cf8b68")
            + f("M55 43C55 49 47 50 32 50C24 50 17 50 13 48.5C27 48 45 46 51 36C53.5 38 55 40 55 43Z", "#7f4632") + l("M27 38C32 35 37 35 42 38M31 44C35 42 39 42 43 43", "#7f4632", 2))


@icon("coal")
def _(): return heap(("#77797f", "#45474e", "#2c2d34")) + l("M26 23L31 18.5M37 36L42 33.5M16 39L20 36", "#b9bcc0", 1.8)


@icon("berries")
def _():
    s = l("M32 27C31 18 34 12 40 8", "#6b5138", 3) + p("M35 16C42 8 52 10 56 15C51 22 41 23 35 16Z", "#6b8a4b") + l("M38 16C44 15 49 14 53 15", "#48613a", 1.4)
    for x, y in ((20, 33), (43, 33), (31.5, 44)):
        s += c(x, y, 11, "#8b3750") + c(x - 3.6, y - 3.8, 2.6, "#d08c9b", 0)
    return s


@icon("meat")
def _():
    return (g(p("M-4 -5H15C17 -10 23 -9 22 -4C27 -2 25 5 20 4C18 8 13 7 14 4H-4Z", "#ded2b6"), "translate(36 40) rotate(38)")
            + p("M9 27C9 14 22 8 33 13C43 18 48 29 43 38C38 46 27 45 19 42C12 39 9 34 9 27Z", "#a24f45") + p("M14 27C14 18 23 14 31 18C38 22 40 30 36 34C31 38 25 36 20 34C16 32 14 30 14 27Z", "#c97a69", 1.2)
            + e(25, 26, 4.5, 3.6, "#e8dcc2", 1.2, 20) + l("M31 22C34 25 35 28 34 31", "#e6b1a0", 1.8))


@icon("herbs")
def _():
    s = l("M32 56V20", "#4d6539", 3)
    for y, k in ((46, 1.0), (35, .9), (24, .7)):
        for q in (1, -1):
            s += g(p("M0 0C4 -12 14 -15 22 -12C20 -3 10 3 0 0Z", "#7c9c58" if q < 0 else "#5c7d44") + l("M2 -1C8 -5 13 -8 18 -10", "#43592f", 1.3), f"translate(32 {y}) scale({q * k} {k})")
    return s + p("M32 24C26 17 27 11 32 6C37 11 38 17 32 24Z", "#93b06a") + p("M26 49H38V54H26Z", "#b59a6c")


@icon("water")
def _(): return drop(32, 33, 1.32, "#c6e1ea", "#4f8aa5")


# --- Raw, farm

@icon("grain")
def _():
    s = ""
    for r in (-20, 20, 0):
        t = l("M0 24V-6", "#8d7038", 3)
        for y in (-4, 2, 8):
            t += e(-4.3, y, 3.2, 5.4, "#cfa853", 1.3, -28) + e(4.3, y, 3.2, 5.4, "#b18a3d", 1.3, 28)
        s += g(t + e(0, -12, 3.4, 6.4, "#dcbb69", 1.3), f"translate({32 + r * .42} 32) rotate({r})")
    return s + p("M24 45H40V51H24Z", "#8a5f42")


@icon("fibre")
def _():
    s = l("M32 57C32 46 31 40 32 32", "#6c5238", 3.2) + p("M32 48C24 50 17 47 14 41C22 38 29 41 32 48Z", "#6b8a4b") + p("M32 51C40 52 47 49 50 43C42 40 35 44 32 51Z", "#587541")
    for x, y, r in ((22, 28, 10), (42, 28, 10), (32, 34, 10), (32, 19, 11)):
        s += c(x, y, r, "#d9d3c4")
    return s + "".join(l(f"M{x} {y}A6 6 0 0 1 {x + 7} {y - 5}", "#fbf8ee", 2) for x, y in ((17, 27), (26, 17), (37, 27))) + l("M27 38A8 8 0 0 0 38 37", "#a59d8b", 2)


# --- Raw, Mineral Planet

@icon("ice")
def _():
    return (p([(32, 7), (54, 18), (54, 44), (32, 57), (10, 44), (10, 18)], "#8fb9cb") + f([(32, 8), (53, 18), (32, 29), (11, 18)], "#d6ebf0") + f([(53, 19), (53, 43.5), (32, 56), (32, 29)], "#6795ac")
            + l("M32 29V56M11 18L32 29L53 18", "#4c7288", 1.4) + l("M16 27V36M21 35V42", "#e9f5f7", 2.4) + l("M40 41L46 32", "#a8cbd8", 2.2))


@icon("salt")
def _():
    k = lambda x, y, s: g(p([(0, -10), (9, -5), (9, 6), (0, 11), (-9, 6), (-9, -5)], "#cbc6bf") + f([(0, -9), (8.2, -4.8), (0, -.4), (-8.2, -4.8)], "#f3f0ea") + f([(8.2, -4), (8.2, 5.4), (0, 10), (0, .4)], "#96918d"), f"translate({x} {y}) scale({s})")
    return k(21, 41, 1.25) + k(44, 42, 1.15) + k(33, 22, 1.3)


@icon("sulphur")
def _():
    a = ("#eadf80", "#c4ad3c", "#8a7526")
    return g(gem(0, 0, 8, 13, *a), "translate(17 40) rotate(-32)") + g(gem(0, 0, 8, 13, *a), "translate(47 40) rotate(32)") + gem(26, 29, 9, 20, *a) + gem(39, 33, 8, 16, *a) + rock(32, 48, .85, "#8f8a82", "#6d6862", "#4d4945")


@icon("gas")
def _():
    s = p("M20 26C20 18 24 15 28 14V9H36V14C40 15 44 18 44 26V50C44 54 42 56 38 56H26C22 56 20 54 20 50Z", "#7e8f8a") + f("M21.4 26C21.4 19 25 16.5 28 15.5V55H26C23 55 21.4 53 21.4 50Z", "#a9b8b1")
    return s + p("M20 31H44V41H20Z", "#c99a48") + p("M25 6H39V11H25Z", "#5a666a") + l("M27 36C29 33 31 33 32 36S35 39 37 36", "#40351e", 2.2) + l("M46 14C52 12 49 8 54 7M48 21C54 20 52 16 57 16", "#a9b8b1", 2.4)


@icon("petrified-wood")
def _():
    s = p("M22 13L50 9C57 16 57 34 52 42L24 53Z", "#6f6769") + l("M30 16L49 13M40 47L51 42.5", "#948b8b", 2.2) + l("M35 34L43 30L41 23L49 20", "#3f3a3e", 1.8)
    s += p([(22, 12), (31, 18), (34, 31), (30, 46), (22, 54), (12, 48), (8, 35), (10, 21)], "#b9aca3")
    s += p([(21, 19), (28, 24), (29, 33), (26, 43), (21, 47), (15, 42), (13, 33), (15, 24)], "#a45f4c", 1.2)
    return s + p([(21, 26), (25, 29), (25, 35), (21, 40), (17, 36), (17, 29)], "#d9cbb9", 1.2) + l("M21 32V34", "#8a4a3c", 3)


# --- Simple

@icon("planks")
def _():
    a = ("#d8b586", "#a67e52", "#7c5b3b")
    s = "".join(p([(x, y), (x + 30, y - 12), (x + 40, y - 7), (x + 10, y + 5)], a[0]) + p([(x, y), (x + 10, y + 5), (x + 10, y + 11), (x, y + 6)], a[1]) + p([(x + 10, y + 5), (x + 40, y - 7), (x + 40, y - 1), (x + 10, y + 11)], a[2])
                for x, y in ((13, 42), (8, 33), (13, 24)))
    return s + l("M23 23L41 16M27 26L39 21", "#a67e52", 1.5)


@icon("bricks")
def _():
    a = ("#c98066", "#a35741", "#713a2d")
    return block(7, 40, 20, 11, 7, *a) + block(29, 40, 20, 11, 7, *a) + block(18, 25, 20, 11, 7, *a)


@icon("metal")
def _():
    b = lambda x, y: (p([(x, y + 13), (x + 5, y), (x + 21, y), (x + 26, y + 13)], "#8f9aa3") + p([(x + 5, y), (x + 10, y - 5), (x + 24, y - 5), (x + 21, y)], "#cdd4d8")
                      + p([(x + 21, y), (x + 24, y - 5), (x + 31, y + 8), (x + 26, y + 13)], "#5f6972") + l(f"M{x + 7.5} {y + 3}L{x + 5} {y + 9}", "#d9dfe2", 2))
    return g(b(4.5, 37) + b(29, 38) + b(17, 21), "translate(2.6 3) scale(.9)")


@icon("cloth")
def _():
    return (p("M12 22H46C54 22 56 30 50 33V54H16V33C8 32 7 24 12 22Z", "#a89f88") + p("M16 33H50V54H16Z", "#c4baa1") + p("M12 11H46C54 11 56 21 50 24C46 26 20 24 14 24C6 24 6 11 12 11Z", "#d8cfb8")
            + p(e_path(47, 17.5, 6, 6.6), "#8f866f") + l("M47 14C50 15 50 20 47 20", "#d8cfb8", 1.6) + l("M16 40H50M16 47H50", "#6e7f8f", 2.6) + l("M18 17H36", "#f0ead9", 2))


def e_path(x, y, rx, ry):
    return f"M{x - rx} {y}A{rx} {ry} 0 1 0 {x + rx} {y}A{rx} {ry} 0 1 0 {x - rx} {y}Z"


@icon("rations")
def _():
    return (p("M12 24L20 14H50L54 24V50H12Z", "#93805c") + p("M12 24H54V50H12Z", "#b7a178") + f("M13 25H53V29H13Z", "#d2bf98") + p("M28 13H39V51H28Z", "#7c4a3c") + f("M29 14H32V50H29Z", "#a0664f")
            + p("M12 34H54V41H12Z", "#7c4a3c") + f("M13 35H53V37H13Z", "#a0664f") + p("M33 37C25 26 21 33 33 37C45 26 48 33 33 37Z", "#a0664f"))


@icon("paste")
def _():
    s = p("M7 34H57C57 46 49 54 40 54H24C15 54 7 46 7 34Z", "#7d868c") + f("M9 36H18C19 44 22 50 27 53H24C16 53 9 46 9 36Z", "#a9b1b5")
    s += p("M9 34C9 28 17 29 19 25C21 20 26 22 28 18C30 13 38 14 38 19C39 23 45 21 46 26C48 30 55 28 55 34Z", "#c4a89d") + l("M20 30C27 26 31 31 38 27M29 22C32 19 34 21 35 22", "#94786f", 2.2)
    return s + l("M43 25L52 9", INK, 5.4) + l("M43 25L52 9", "#aab2b6", 2.8)


# --- Skilled

@icon("tools")
def _():
    h = l("M16 52L42 18", INK, 7.4) + l("M16 52L42 18", "#a67e52", 4.4) + g(p("M-13 -6H9L14 0L9 6H-13Z", "#9aa4ab") + f("M-12 -5H9L11 -2H-12Z", "#cfd6d9"), "translate(42 17) rotate(37)")
    x = l("M48 52L22 20", INK, 7.4) + l("M48 52L22 20", "#8a6643", 4.4) + p("M8 27C11 16 20 8 32 8C27 12 25 16 24 20C20 21 14 23 8 27Z", "#85909a") + f("M11 23C15 15 22 10.5 28 9.5C23 14 21 17 20 19C17 20 14 21 11 23Z", "#c3cbd0")
    return h + x


@icon("glass")
def _():
    s = p([(22, 8), (52, 14), (52, 47), (22, 41)], "#6f9fae") + p([(11, 16), (42, 22), (42, 56), (11, 50)], "#a7ccd4", 2)
    return s + f([(14, 20), (28, 23), (14, 42)], "#dceff1") + f([(33, 24), (38, 25), (15, 48), (14, 45)], "#dceff1") + l("M46 18L48 27", "#c3dfe5", 2.2)


@icon("bread")
def _():
    return (g(p("M-25 4C-27 -8 -14 -14 0 -14S27 -8 25 4C24 12 15 13 0 13S-24 12 -25 4Z", "#b47c45") + f("M-23 1C-22 -8 -12 -12 0 -12S22 -8 22 -2C12 -8 -14 -8 -23 1Z", "#d9a96c")
                + "".join(p(f"M{x} 2C{x + 1} -5 {x + 5} -9 {x + 9} -10C{x + 9} -4 {x + 6} 1 {x + 3} 4Z", "#ecd3a3", 1.2) for x in (-17, -5, 7)), "translate(32 33) rotate(-18)"))


@icon("medicine")
def _(): return bottle(32, 34, 1.22, "#8fa89b", "#5d8a63") + p("M29 35H35V40H40V46H35V51H29V46H24V40H29Z", "#e6e0d0", 1.4)


@icon("parts")
def _():
    s = gear(26, 27, 15, "#9b7350", "#3b3d45") + l("M16 21A12 12 0 0 1 24 15", "#cfa77e", 2.4) + gear(45, 45, 8.5, "#8c969d", "#3b3d45", 8, 1.32)
    return s + g(gem(0, 0, 3.6, 5.6, "#c4e8ee", "#79b9ca", "#4b8398"), "translate(26 27)")


@icon("ammo")
def _():
    b = lambda x, y: (p(f"M{x} {y}V{y - 23}H{x + 13}V{y}Z", "#a9814a") + f(f"M{x + 1} {y - 1}V{y - 22}H{x + 4.5}V{y - 1}Z", "#d9b87c") + p(f"M{x} {y - 23}C{x} {y - 33} {x + 4} {y - 38} {x + 6.5} {y - 41}C{x + 9} {y - 38} {x + 13} {y - 33} {x + 13} {y - 23}Z", "#7f8a92")
                      + f(f"M{x + 1.4} {y - 24}C{x + 1.6} {y - 32} {x + 4} {y - 36} {x + 5.5} {y - 38}L{x + 5} {y - 24}Z", "#c3cbd0") + p(f"M{x - 1.5} {y - 4}H{x + 14.5}V{y + 1}H{x - 1.5}Z", "#7c5c33"))
    return b(9.5, 47) + b(41.5, 47) + b(25.5, 55)


@icon("mana")
def _(): return (drop(32, 34, 1.32, "#d6c6f2", "#7556ab") + p([(32, 25), (36, 35), (45, 39), (36, 43), (32, 53), (28, 43), (19, 39), (28, 35)], "#cdb8ef", 1.2))


# --- Fine

@icon("steel")
def _():
    """A girder: an I in section."""
    front = [(8, 18), (26, 18), (26, 24), (20.5, 24), (20.5, 44), (26, 44), (26, 50), (8, 50), (8, 44), (13.5, 44), (13.5, 24), (8, 24)]
    s = p([(8, 18), (36, 8), (54, 8), (26, 18)], "#b9c6cf") + p([(26, 18), (54, 8), (54, 14), (26, 24)], "#5a6a78") + p([(20.5, 24), (26, 24), (48, 16), (48, 34), (20.5, 44)], "#475562")
    s += p([(26, 44), (20.5, 44), (48, 34), (54, 34)], "#9fafba") + p([(26, 44), (54, 34), (54, 40), (26, 50)], "#5a6a78")
    return s + p(front, "#8397a5") + l("M10 20H24M15.5 26V42", "#d5dfe4", 1.8)


@icon("instruments")
def _():
    s = l("M32 38L18 57M32 38L46 57M32 38V56", INK, 5) + l("M32 38L18 57M32 38L46 57M32 38V56", "#8a6643", 2.6)
    t = p("M-24 -6H-6V6H-24Z", "#a9814a") + p("M-6 -8H12V8H-6Z", "#8c6a3b") + p("M12 -10H22V10H12Z", "#c59a5b") + p(e_path(22, 0, 3.4, 10), "#a7ccd4") + f("M-23 -5H-7V-2H-23Z", "#dcbc84") + f("M-5 -7H11V-3.5H-5Z", "#b8904f")
    return s + g(t, "translate(33 27) rotate(-24)") + c(32, 36, 4, "#6d7880")


@icon("clothes")
def _():
    s = p("M22 10L8 19L13 33L20 30V55H44V30L51 33L56 19L42 10C39 16 25 16 22 10Z", "#5d7690") + f("M22 12L10 20L14 31L21 28V54H27V17Z", "#8199b0")
    return s + p("M22 10C25 16 39 16 42 10L37 9C34 12 30 12 27 9Z", "#d8cfb8") + l("M32 18V54", "#33465a", 1.8) + p("M20 40H44V45H20Z", "#8a5f42") + p("M29 39H35V46H29Z", "#c59a5b", 1.2) + "".join(c(35.5, y, 1.3, "#d8cfb8", 0) for y in (23, 29, 35))


@icon("engines")
def _():
    s = p("M8 46H56V54H8Z", "#5d666e") + p("M14 20H36V46H14Z", "#9b6b4c") + f("M15 21H20V45H15Z", "#c99470") + "".join(p(f"M11 {y}H39V{y + 4.5}H11Z", "#737d85", 1.4) for y in (22, 30, 38)) + p("M20 9H29V20H20Z", "#737d85") + f("M21 10H24V19H21Z", "#a9b1b5")
    return s + c(45, 36, 11.5, "#6d7880") + c(45, 36, 7.5, "#2c2e36", 1.2) + l("M45 28.5V43.5M37.5 36H52.5", "#98a2a9", 2.6) + c(45, 36, 2.8, "#c59a5b", 1.2)


@icon("nexus-cores")
def _():
    s = "".join(g(p("M-5 -27H5L7 -17H-7Z", "#737d85") + f("M-4 -26H-1L-2 -18H-5.5Z", "#aeb7bc"), f"translate(32 32) rotate({a})") for a in (0, 90, 180, 270))
    s += c(32, 32, 20, "#525b66") + l("M17.5 24A16.5 16.5 0 0 1 24 17.5", "#aeb7bc", 2.6) + c(32, 32, 13.5, "#7556ab")
    return s + p([(32, 20.5), (40, 32), (32, 43.5), (24, 32)], "#a98be0", 1.2) + f([(32, 22), (32, 42), (25.4, 32)], "#e6dafa")


# --- Added by this page

@icon("slag")
def _():
    s = p("M7 47C6 40 13 39 15 32C17 25 23 28 26 21C28 14 37 14 39 22C41 28 48 26 49 34C50 40 58 40 57 47C56 53 46 53 32 53S8 53 7 47Z", "#625c6c")
    s += f("M9 46C9 41 15 40 17 33C19 28 24 30 28 22C30 17 35 17 36 20C31 25 32 31 25 35C19 38 17 45 9 46Z", "#8d8699") + "".join(e(x, y, a, b, "#38343f", 1.1) for x, y, a, b in ((34, 32, 4, 3), (43, 41, 4.6, 3.2), (27, 44, 4, 2.6), (39, 23.5, 0, 0), (18, 46, 2.4, 1.8)))
    return s + l("M35 44L38 39L42 34L44 30", "#d9853f", 2)


@icon("manure")
def _():
    fork = "M21 6L36 33M30 36L43 29M30 36L36 47M36.5 32.5L42.5 44M43 29L49 40"
    s = l(fork, INK, 6) + l("M21 6L36 33", "#a67e52", 3) + l("M30 36L43 29M30 36L36 47M36.5 32.5L42.5 44M43 29L49 40", "#98a2a9", 2.8)
    s += p("M6 50C6 43 13 43 16 39C20 34 25 37 28 40C33 36 38 40 42 39C48 38 51 42 53 44C57 45 58 48 57 51C54 56 9 56 6 50Z", "#6f5239") + f("M8 49C9 45 14 44 17 40.5C20 37 24 38.5 26 41C21 42 20 47 8 49Z", "#957250")
    return s + l("M15 50L21 47M27 45L33 48M38 45L44 43M42 51L48 49M24 52L28 51", "#c9a75c", 2.2) + l("M34 53L38 51.5", "#4b3725", 2)


@icon("sawdust")
def _():
    s = p("M6 49C12 43 15 34 23 28C28 24 36 24 41 29C48 35 51 43 58 49C50 54 14 54 6 49Z", "#cda670") + f("M10 48.5C16 42 18 35 25 29.5C28 27.5 32 27 34 28C27 33 25 42 10 48.5Z", "#e6c999") + l("M31 38L35 36M38 44L43 43M26 46L30 44M42 36L44 38M34 49L38 48", "#8d6841", 2)
    return s + p("M14 17C17 11 24 11 26 16C22 15 19 17 18 21C16 21 14 20 14 17Z", "#e0be8a", 1.4) + p("M38 13C44 9 51 13 50 20C48 17 45 16 41 18C39 17 38 15 38 13Z", "#d3ab74", 1.4) + "".join(c(x, y, 1.7, "#e6c999", 1) for x, y in ((31, 14), (33, 21), (22, 23), (45, 25)))


@icon("brandy")
def _():
    return (p("M20 7H29V20C35 24 37 28 37 34V52C37 55 35 57 32 57H17C14 57 12 55 12 52V34C12 28 14 24 20 20Z", "#6b4a35") + f("M21.4 11H24V21C18 25 16.5 29 16.5 34V54C14.5 54 13.4 53 13.4 51V34C13.4 28 16 24.5 21.4 21Z", "#a5795a")
            + p("M12 34H37V48H12Z", "#d8cfb8") + c(24.5, 41, 4.6, "#8b3750", 1.2) + p("M19.5 5H29.5V11H19.5Z", "#8b3750")
            + p("M40 34H56C56 42 54 46 49.5 47V52H54V56H42V52H46.5V47C42 46 40 42 40 34Z", "#b5cbd0") + f("M41.4 38H54.6C54 43 52 45.6 48 45.6S42 43 41.4 38Z", "#c07b3c"))


@icon("fizz")
def _():
    s = p("M17 20H47L43 56H21Z", "#a7ccd4") + f("M18.8 28H45.3L42 54.6H22Z", "#79a884") + f("M20 22H24L26 54H22.6Z", "#dceff1") + p("M14 17C14 11 21 10 24 12C27 7 37 7 40 12C44 9 51 12 50 18C49 24 43 23 41 21C38 26 30 26 27 21C23 25 14 23 14 17Z", "#eae6d8")
    return s + "".join(c(x, y, r, "#e4f1e2", 1) for x, y, r in ((32, 48, 2.6), (37, 40, 3.2), (30, 36, 2.4), (39, 31, 1.9))) + l("M41 10L47 3", INK, 5) + l("M41 10L47 3", "#b0574a", 2.6)


@icon("jewels")
def _():
    s = c(32, 41, 15.5, "none", 7.4) + '<circle cx="32" cy="41" r="15.5" fill="none" stroke="#c39a51" stroke-width="4.4"/>' + l("M18.5 36A14.8 14.8 0 0 0 18.5 46", "#ecd294", 2)
    return s + p([(20, 13), (26, 6), (38, 6), (44, 13), (32, 29)], "#5c9db3") + f([(21.4, 13), (26.5, 7.2), (28, 13)], "#c4e8ee") + f([(21.6, 14), (28, 14), (31.4, 27)], "#94cbd8") + f([(36, 14), (42.4, 14), (32.6, 27)], "#3b7087") + l("M20 13H44M26 6L28 13L32 28L36 13L38 6", "#24485a", 1.1)


OUT.mkdir(exist_ok=True)
for slug, fn in ICONS.items():
    (OUT / f"{slug}.svg").write_text(f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 64 64">{fn()}</svg>\n')
print(len(ICONS), "icons")
