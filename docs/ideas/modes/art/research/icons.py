"""Draws the 42 technology icons into icons/. Run: python3 docs/ideas/modes/art/research/icons.py"""

import math
from pathlib import Path

OUT = Path(__file__).resolve().parent / "icons"
K = "#2a2932"  # outline
WOOD, WOODL, BROWN = "#94693f", "#c49a66", "#6b4a31"
STONE, STONEL, STONED = "#8b929c", "#b9bfc6", "#5f6672"
STEEL, IRON = "#a3b4c4", "#565c6b"
PAPER, RED, WINE = "#ddd2b6", "#b2503d", "#7d3340"
AMBER, GOLD = "#dd9a3c", "#bf953f"
BLUE, BLUEL, TEAL = "#4f84a6", "#93bed2", "#418287"
GREEN, GREENL, VIOLET = "#5d8551", "#93ad6b", "#7f66a8"
CLOTH, SKIN = "#c9bb98", "#cf9d7c"
ICONS = {}


def st(fill, w=2, line=K):
    return f'fill="{fill}" stroke="{line}" stroke-width="{w}" stroke-linejoin="round" stroke-linecap="round"'


def p(fill, d, w=2, line=K):
    return f'<path d="{d}" {st(fill, w, line)}/>'


def ln(d, colour, w=3, edge=2):
    """A line in colour with a dark edge."""
    a = f'<path d="{d}" fill="none" stroke-linecap="round" stroke-linejoin="round"'
    return (f'{a} stroke="{K}" stroke-width="{w + edge * 2}"/>' if edge else "") + f'{a} stroke="{colour}" stroke-width="{w}"/>'


def r(fill, x, y, w, h, rx=0, s=2):
    return f'<rect x="{x}" y="{y}" width="{w}" height="{h}" rx="{rx}" {st(fill, s)}/>'


def c(fill, x, y, rad, s=2):
    return f'<circle cx="{x}" cy="{y}" r="{rad}" {st(fill, s)}/>'


def e(fill, x, y, a, b, s=2):
    return f'<ellipse cx="{x}" cy="{y}" rx="{a}" ry="{b}" {st(fill, s)}/>'


def g(inner, tr):
    return f'<g transform="{tr}">{inner}</g>'


def gear(fill, x, y, rad, n=8, hole=0.35):
    pts = []
    for i in range(n):
        for off, k in ((-0.26, 0.78), (-0.17, 1), (0.17, 1), (0.26, 0.78)):
            a = (i + off) * 2 * math.pi / n
            pts.append(f"{x + rad * k * math.sin(a):.1f} {y - rad * k * math.cos(a):.1f}")
    return p(fill, "M" + "L".join(pts) + "Z") + c(K, x, y, rad * hole, 0)


def flame(x, y, k=1.0):
    return g(p(RED, "M0 0C-9 0-11-8-7-14C-6-10-4-10-4-12C-5-18 0-22 2-26C3-19 10-15 9-7C8-2 4 0 0 0Z")
             + p(AMBER, "M0-1C-5-1-5-7-1-12C1-8 5-7 4-4C3-2 2-1 0-1Z", 0), f"translate({x} {y}) scale({k})")


def bolt(x, y, k=1.0, fill=AMBER):
    return g(p(fill, "M2-14L-7 2L-1 2L-4 14L7-3L1-3L6-14Z"), f"translate({x} {y}) scale({k})")


def house(x, y, w, h, wall=CLOTH, roof=RED, door=True):
    s = r(wall, x - w / 2, y - h, w, h)
    s += p(roof, f"M{x - w / 2 - 3} {y - h}L{x} {y - h - w * 0.5}L{x + w / 2 + 3} {y - h}Z")
    return s + (r(K, x - w * 0.12, y - h * 0.6, w * 0.24, h * 0.6, s=0) if door else "")


def crate(x, y, s):
    return (r(WOODL, x - s / 2, y - s / 2, s, s, 1) + ln(f"M{x - s / 2} {y - s / 2}L{x + s / 2} {y + s / 2}", BROWN, 2, 0)
            + ln(f"M{x + s / 2} {y - s / 2}L{x - s / 2} {y + s / 2}", BROWN, 2, 0)
            + f'<rect x="{x - s / 2}" y="{y - s / 2}" width="{s}" height="{s}" rx="1" fill="none" stroke="{K}" stroke-width="2"/>')


def wheel(x, y, rad, n=6, fill=WOOD):
    s = f'<circle cx="{x}" cy="{y}" r="{rad}" fill="none" stroke="{K}" stroke-width="{rad * .38 + 3:.1f}"/>'
    for i in range(n):
        a = i * 2 * math.pi / n + 0.3
        s += ln(f"M{x} {y}L{x + rad * math.cos(a):.1f} {y + rad * math.sin(a):.1f}", fill, 2, 1)
    s += f'<circle cx="{x}" cy="{y}" r="{rad}" fill="none" stroke="{fill}" stroke-width="{rad * .38:.1f}"/>'
    return s + c(STEEL, x, y, rad * 0.25, 1.5)


def cloud(x, y, k=1.0, fill=IRON):
    return g(p(fill, "M-15 6C-22 6-21-4-14-4C-13-13-1-14 2-7C8-11 15-6 13-1C20 0 19 6 14 6Z"), f"translate({x} {y}) scale({k})")


def person(x, y, k=1.0, body=TEAL):
    return g(p(body, "M-6 14L-5 2C-5-2 5-2 5 2L6 14Z") + c(SKIN, 0, -6, 4.5), f"translate({x} {y}) scale({k})")


def icon(name, *parts):
    ICONS[name] = "".join(parts)


# Industry
icon("swing-crews", house(16, 32, 17, 12, STONE, IRON), house(48, 32, 17, 12, CLOTH, RED),
     ln("M15 38C18 54 46 54 49 39", AMBER, 3), p(AMBER, "M43 42L50 34L55 43Z"), person(32, 43, 0.95))
icon("second-seam", p(STONED, "M6 36H58C57 50 45 60 32 60C19 60 7 50 6 36Z"), p(K, "M24 36H40V52L36 57H28L24 52Z", 0),
     p(GOLD, "M27 53L31 48L37 51L36 57H28Z"), ln("M18 36L29 9M46 36L35 9M22 26H42", WOOD, 4), wheel(32, 11, 5, 4, STEEL),
     ln("M32 16V45", CLOTH, 1.5, 0))
icon("wind-and-water", wheel(32, 28, 16, 8), *[g(r(WOODL, -4, -23, 8, 6), f"translate(32 28) rotate({i * 45 + 20})") for i in range(8)],
     p(BLUE, "M8 44C13 39 18 39 23 44S35 49 40 44S51 39 56 43C53 52 44 60 32 60S11 52 8 44Z"),
     ln("M16 51C21 47 25 53 31 51S41 48 46 52", BLUEL, 2, 0))
icon("boiler-houses", r(IRON, 39, 6, 8, 18), r(RED, 9, 21, 46, 26, 12), *[c(K, x, y, 1.2, 0) for x in (17, 47) for y in (27, 34, 41)],
     c(PAPER, 32, 34, 9.5), p("none", "M25.5 36A6.5 6.5 0 0 1 32 27.5", 2.5, GREEN), p("none", "M34 27.7A6.5 6.5 0 0 1 38.5 36", 2.5, RED),
     ln("M32 35L37 30", K, 2, 0), r(STONED, 15, 47, 34, 7), c(CLOTH, 47, 8, 0, 0))
icon("blasting-powder", p(STONE, "M9 32L17 14L31 8L45 13L55 30L50 40H14Z"), ln("M33 9L29 20L36 26L31 36", K, 2, 0),
     *[r(RED, x, 36, 9, 18, 2) for x in (18, 27.5, 37)], r(CLOTH, 16, 42, 32, 5, 1), ln("M41 36C42 28 50 30 51 24", CLOTH, 2, 1),
     p(AMBER, "M51 15L53 21L59 21L54 25L56 31L51 27L46 31L48 25L44 21L49 21Z", 1.5))
icon("standard-patterns", gear(STEEL, 19, 24, 13), gear(STEEL, 45, 24, 13), gear(AMBER, 32, 44, 13))
icon("master-works", p(AMBER, "M32 6L37 19L51 19L40 28L44 42L32 34L20 42L24 28L13 19L27 19Z"),
     g(r(WOOD, -2.5, -4, 5, 26, 1) + r(STEEL, -9, -13, 18, 10, 1), "translate(16 44) rotate(38)"),
     g(r(WOODL, -3, 4, 6, 14, 2) + p(STEEL, "M-3 4V-14L3-10V4Z"), "translate(49 45) rotate(-38)"))
icon("everburning-furnace", p(STONED, "M14 58L18 20H46L50 58Z"), r(STONE, 14, 14, 36, 8), flame(32, 16, 0.42),
     p(K, "M22 54V40A10 10 0 0 1 42 40V54Z"), flame(32, 54, 0.82), ln("M17 30H26M38 30H47M20 25H30", STONE, 1.5, 0))
# Logistics
icon("waystations", p(GREEN, "M7 45H57C52 55 43 60 32 60S12 55 7 45Z"), p(CLOTH, "M7 53C22 46 40 57 56 47L52 53C38 60 24 52 11 57Z", 0),
     ln("M17 46V24M47 46V24", WOOD, 4), p(TEAL, "M9 25L32 9L55 25Z"), r(WOOD, 17, 41, 30, 5), crate(25, 35, 11), crate(38, 36, 9))
icon("rough-tracks", wheel(32, 27, 18, 8), p(BROWN, "M6 41C14 33 20 43 27 40S41 34 47 40S55 37 58 41C54 52 44 60 32 60S10 52 6 41Z"),
     ln("M15 48C22 45 27 50 34 47M31 54C37 52 41 54 46 50", WOOD, 2, 0), c(BROWN, 11, 31, 2.5, 1.5), c(BROWN, 54, 30, 2, 1.5))
_cart = (p(CLOTH, "M-10-4C-11-15 11-15 10-4Z") + ln("M-3-12V-4M4-12V-4", BROWN, 1.3, 0) + r(WOOD, -12, -4, 24, 7, 1)
         + "".join(c(STONED, x, 5, 4) + c(STEEL, x, 5, 1.2, 0) for x in (-6, 6)))
icon("convoys", p(BROWN, "M10 57C20 44 34 36 46 20L54 22C48 38 38 48 30 58Z"), g(_cart, "translate(44 16) scale(.65)"), g(_cart, "translate(35 29) scale(.85)"),
     g(_cart, "translate(23 46) scale(1.1)"))
icon("every-hand-carries", crate(32, 21, 22), p(SKIN, "M13 41L20 33C23 31 26 34 24 37L23 39L41 36C46 35 48 39 45 42L36 47C32 50 26 51 22 50L18 53Z"),
     p(TEAL, "M6 44L14 38L22 51L15 58Z"))
icon("cliff-hoists", p(STONED, "M5 27H27L31 38L27 47L34 59C17 60 6 45 5 27Z"), p(GREEN, "M5 27C5 23 6 21 7 20H26L29 27Z"),
     ln("M19 21V9L47 10M19 17L30 10", WOOD, 4), ln("M46 12V34", CLOTH, 1.5, 0.8), crate(46, 41, 15))
icon("cargo-balloons", p(CLOTH, "M32 4C47 4 53 15 50 25C48 32 41 36 38 41H26C23 36 16 32 14 25C11 15 17 4 32 4Z"),
     p(RED, "M32 4C39 4 43 15 41 25C40 32 36 36 34 41H30C28 36 24 32 23 25C21 15 25 4 32 4Z"), ln("M27 41L28 48M37 41L36 48", K, 1.5, 0), crate(32, 53, 12))
icon("buried-pipes", p(BROWN, "M5 29H59C59 47 47 60 32 60S5 47 5 29Z"), p(GREEN, "M5 29C6 25 7 23 8 21H56C57 23 58 25 59 29Z"),
     ln("M14 18V44H50V18", STEEL, 7), r(IRON, 9, 13, 10, 6, 1), r(IRON, 45, 13, 10, 6, 1), r(IRON, 28, 39, 8, 10, 1),
     p(BLUE, "M50 2C55 8 53 12 50 12S45 8 50 2Z", 1.5))
icon("common-store", p(STONEL, "M8 28H56V52H8Z"), p(TEAL, "M4 29C10 13 22 8 32 7C42 8 54 13 60 29Z"),
     ln("M32 8V28M18 14L14 28M46 14L50 28", K, 1.5, 0), *[p(K, f"M{x} 52V39A4.5 4.5 0 0 1 {x + 9} 39V52Z", 0) for x in (13, 42)],
     p(AMBER, "M26 52V40A6 6 0 0 1 38 40V52Z"), c(GOLD, 32, 6, 3))
icon("rush-order", crate(34, 38, 28), c(RED, 34, 37, 9.5), ln("M34 31V38M34 42V42.5", PAPER, 3.5, 0), flame(20, 25, 0.7), flame(37, 23, 0.8),
     ln("M5 34H13M4 42H12M8 50H15", CLOTH, 2.5, 1.2))
# Survival
icon("ration-cards", g(r(PAPER, -17, -21, 34, 42, 2) + ln("M-11 10H11M-11 15H4", STONED, 2, 0)
     + p(WOODL, "M-11 1C-14-9-5-13 0-13S14-9 11 1Z") + ln("M-5-9L-3-3M1-10L3-4", BROWN, 2, 0) + c("none", 9, 11, 6.5, 0)
     + f'<circle cx="8" cy="11" r="6" fill="none" stroke="{RED}" stroke-width="2.5"/>', "translate(32 32) rotate(-8)"))
icon("storm-cellars", house(32, 32, 34, 14, CLOTH, IRON, False), p(BROWN, "M5 32H59C59 47 47 60 32 60S5 47 5 32Z"),
     p(K, "M18 32H46V52H26V46H22V39H18Z", 0), ln("M18 32V39H23V45H28V51H46", STONEL, 2.5, 0), c(AMBER, 39, 39, 3.5), person(38, 47, 0.001))
icon("storm-catchers", cloud(29, 16, 0.95), ln("M44 24V52", STEEL, 3.5), p(AMBER, "M27 20L18 33L25 33L20 44L42 26L31 27L35 20Z"),
     c(GOLD, 44, 23, 3.5), p(BLUE, "M31 47H57L52 58H36Z"), ln("M34 50H54", BLUEL, 2, 0))
icon("lee-walls", p(STONE, "M34 56L42 15H51L55 56Z"), ln("M39 28H52M37 40H53.5M46 16V27M44 29V39M48 41V55", K, 1.5, 0),
     ln("M5 27H26C35 27 32 12 24 16", BLUEL, 3.5), ln("M8 37H25C33 37 33 26 38 9", BLUEL, 3.5), ln("M12 47H29", BLUEL, 3.5))
icon("stretcher-teams", g(ln("M-25-10H25M-25 10H25", WOOD, 4) + r(CLOTH, -17, -12, 34, 24, 2) + p(RED, "M-3.5-9H3.5V-3.5H9V3.5H3.5V9H-3.5V3.5H-9V-3.5H-3.5Z"),
     "translate(32 32) rotate(-35)"))
icon("storm-harvest", cloud(33, 17, 0.9), ln("M17 23L14 30M50 22L47 29M42 24L40 29", BLUEL, 2.5, 1), p(BROWN, "M10 50C20 45 44 45 54 50C49 57 41 60 32 60S15 57 10 50Z"),
     ln("M32 50V28", GREEN, 3.5), p(GREEN, "M32 46C20 47 15 40 14 34C24 33 31 37 32 46Z"), p(GREENL, "M32 41C44 42 49 35 50 29C40 28 33 32 32 41Z"), c(VIOLET, 32, 27, 5))
icon("great-dome", p(BLUEL, "M6 48A26 28 0 0 1 58 48Z"), house(22, 48, 12, 9, CLOTH, RED), house(40, 48, 15, 13, CLOTH, IRON),
     ln("M32 20V26M15 27C26 32 38 32 49 27M32 20C22 24 14 33 13 47M32 20C42 24 50 33 51 47", PAPER, 1.6, 0), r(STONED, 5, 47, 54, 7, 1), c(GOLD, 32, 20, 2.5, 1.5))
icon("weather-engine", cloud(32, 18, 1.0), ln("M32 36V25M25 28L32 21L39 28", AMBER, 3.5), r(IRON, 14, 40, 36, 17, 2),
     *[ln(f"M{x} 41L{x + d} 31", STEEL, 2.5, 1.2) + c(RED, x + d, 30, 2.8, 1.5) for x, d in ((19, -4), (45, 4))], gear(STEEL, 32, 48, 7.5), r(AMBER, 18, 45, 4, 7, 1, 1), r(AMBER, 43, 45, 4, 7, 1, 1))
# Exploration
_pine = p(GREEN, "M0-20L8-6H4L11 6H-11L-4-6H-8Z") + r(BROWN, -2, 6, 4, 6, 0, 1.5)
icon("read-the-edge", *[g(_pine, f"translate({x} {y}) scale({k})") for x, y, k in ((13, 43, .8), (51, 43, .8), (24, 46, .95), (41, 46, .95))],
     p(PAPER, "M10 20C19 7 45 7 54 20C45 33 19 33 10 20Z"), c(TEAL, 32, 20, 8), c(K, 32, 20, 3.5, 0), c(PAPER, 34.5, 17.5, 1.5, 0))
icon("field-camps", p(CLOTH, "M6 47L26 13L46 47Z"), p(K, "M19 47L26 26L33 47Z", 0), p(TEAL, "M26 13L46 47H36Z"), ln("M24 9L28 16M28 9L24 16", WOOD, 2.5, 1.2),
     ln("M41 55L54 50M41 50L54 55", BROWN, 3, 1.2), flame(48, 51, 0.62))
icon("careful-hands", p(STONED, "M8 50C16 43 28 47 36 46S52 44 56 48C51 56 42 60 32 60S13 57 8 50Z"), p(GOLD, "M21 48L25 40H33L36 47Z"),
     g(r(WOOD, -2.5, -8, 5, 22, 2) + r(STEEL, -4.5, 12, 9, 5) + p(CLOTH, "M-5 17H5L3 27H-3Z"), "translate(40 18) rotate(28)"),
     p(TEAL, "M58 18L44 9C39 7 34 12 36 16L33 20C32 24 36 26 39 24L44 27L54 30Z"), ln("M37 16L45 19M39 23L45 22", K, 1.6, 0))
icon("crowbars", p(WOOD, "M10 32L32 24L54 32L50 53L32 58L14 53Z"), p(K, "M14 33L32 27L50 33L32 40Z", 0), ln("M32 40V57M12 42L32 48L52 42", K, 1.6, 0),
     p(WOODL, "M8 24L24 13L34 18L18 29Z"), p(AMBER, "M27 34L32 30L37 34L32 38Z", 1.5), ln("M17 51L46 15C49 10 55 12 54 17", RED, 4.5))
icon("sounding-line", ln("M16 32L32 7L48 32M23 22H41", WOOD, 3.5), p(BROWN, "M5 32H59C59 47 47 60 32 60S5 47 5 32Z"), ln("M32 10V42", CLOTH, 2, 1.2),
     p(STEEL, "M28 40H36V46L32 52L28 46Z"), *[f'<path d="{d}" fill="none" stroke="{AMBER}" stroke-width="2.5" stroke-linecap="round"/>' for d in ("M23 43A10 10 0 0 0 26 53", "M41 43A10 10 0 0 1 38 53", "M17 40A17 17 0 0 0 20 54", "M47 40A17 17 0 0 1 44 54")])
icon("tame-guardians", p(BONE := "#d6caa8", "M20 21C10 21 6 14 8 7C14 13 20 12 26 16Z"), p(BONE, "M44 21C54 21 58 14 56 7C50 13 44 12 38 16Z"),
     p(BROWN, "M18 19C24 12 40 12 46 19L44 34L38 45H26L20 34Z"), p(WOOD, "M26 34H38L36 45H28Z"), c(AMBER, 25, 27, 2.6, 1.5), c(AMBER, 39, 27, 2.6, 1.5),
     c(K, 30, 40, 1.4, 0), c(K, 34, 40, 1.4, 0), p(TEAL, "M22 44C28 49 36 49 42 44L44 50C36 56 28 56 20 50Z"), c(GOLD, 32, 54, 4))
icon("waking-the-ruins", p(GREEN, "M8 50H56C51 57 43 60 32 60S13 57 8 50Z"), p(STONE, "M12 51V24L16 21L20 25V51Z"), p(STONE, "M44 51V18L52 15V51Z"),
     p(STONEL, "M12 25C16 8 38 3 52 15L46 23C36 14 24 17 20 26Z"), ln("M28 11L31 17M15 34H20M45 32H51", K, 1.6, 0),
     p(WOODL, "M20 51V31C24 23 38 21 44 27V51Z"), ln("M28 51V27M36 51V25", BROWN, 1.6, 0), c(AMBER, 39.5, 40, 2, 1.3), p(GREENL, "M12 30C8 34 14 36 11 42C17 38 15 34 16 30Z", 1.5))
icon("daughter-colony", p(STONED, "M8 34V20H12V24H16V20H20V24H24V20H28V34Z"), p(GREEN, "M5 34C18 28 30 36 59 33C58 48 47 60 32 60S6 48 5 34Z"),
     ln("M20 38C26 44 24 48 34 50", CLOTH, 2.5, 0), house(43, 49, 17, 12, CLOTH, RED), ln("M43 29V11", WOOD, 2, 1.2), p(TEAL, "M44 11L56 15L44 20Z"))
# Statecraft
icon("standing-contracts", p(PAPER, "M15 12H46V46H15Z"), e(CLOTH, 30.5, 12, 18, 4.5), e(CLOTH, 30.5, 48, 18, 4.5),
     ln("M21 21H40M21 27H40M21 33H33", STONED, 2, 0), p(WINE, "M39 40L36 57L43 52L50 57L48 40Z"), c(RED, 43, 38, 7.5), c(WINE, 43, 38, 3, 0))
icon("border-stones", p(GREEN, "M6 43C20 36 44 36 58 43C54 53 44 60 32 60S10 53 6 43Z"), p(STONED, "M7 41L9 29C10 25 15 25 16 29L17 40Z"), p(STONED, "M47 40L48 29C49 25 54 25 55 29L57 41Z"),
     p(STONEL, "M20 50L23 15C25 7 39 7 41 15L44 50Z"), p(TEAL, "M32 17L38 24L32 36L26 24Z"), ln("M9 48H18M46 48H55", RED, 3, 1.2))
icon("standing-army", p(STONE, "M17 57L20 22H44L47 57Z"), p(STONEL, "M15 24V10H22V15H28V10H36V15H42V10H49V24Z"), ln("M20 33H26M39 31H43M21 49H25M40 50H45", K, 1.6, 0),
     p(TEAL, "M22 29H42V41C42 49 36 52 32 54C28 52 22 49 22 41Z"), p(PAPER, "M30 32H34V38H39V42H34V49H30V42H25V38H30Z", 0))
icon("citizen-levy", ln("M12 53L48 14", WOOD, 3), ln("M52 53L18 16", WOOD, 3), p(STEEL, "M45 11L56 6L53 18Z"), p("none", "M9 19C5 14 6 11 9 8M9 19C13 23 17 21 20 18M9 19L18 9", 5, K), p("none", "M9 19C5 14 6 11 9 8M9 19C13 23 17 21 20 18M9 19L18 9", 2.2, STEEL),
     p(AMBER, "M18 48C23 43 21 26 26 21C29 18 35 18 38 21C43 26 41 43 46 48Z"), c(BROWN, 32, 51, 4), c(GOLD, 32, 17, 3.5), ln("M22 42H42", GOLD, 2, 0))
icon("paid-ears", p(SKIN, "M17 26C15 10 43 4 47 22C49 32 39 36 38 44C37 54 24 56 23 45"), p("none", "M23 27C23 16 39 13 40 23C40 29 32 28 33 34C33 38 28 39 27 36", 2.6, BROWN),
     c(GOLD, 44, 47, 10), c(AMBER, 44, 47, 6.5, 1.3), ln("M44 43.5V50.5", K, 2, 0))
icon("envoys", ln("M14 58V8", WOOD, 2.6, 1.4), p(CLOTH, "M15 9H33L28 15L33 21H15Z"), ln("M34 45L28 57M38 45L46 56", IRON, 5), p(TEAL, "M28 46L31 27C33 23 40 23 42 27L45 46Z"),
     c(SKIN, 36, 17, 6), p(BROWN, "M28 15C30 8 42 8 44 15Z"), ln("M33 30L16 35", TEAL, 4), crate(47, 37, 13), ln("M39 30L46 34", TEAL, 4))
icon("free-port", p(STONE, "M8 54V26C8 2 56 2 56 26V54H46V27C46 15 18 15 18 27V54Z"), ln("M13 28H17M47 28H51M30 8V14M12 42H17M47 42H52", K, 1.6, 0),
     ln("M32 28V53", STEEL, 3.5), ln("M25 33H39", STEEL, 3.5), ln("M20 43C21 50 26 54 32 54S43 50 44 43", STEEL, 3.5), c(STEEL, 32, 25, 3.5), p(STEEL, "M17 46L20 39L25 44Z", 1.5), p(STEEL, "M47 46L44 39L39 44Z", 1.5))
icon("letters-of-marque", ln("M50 9L22 45", WOOD, 3.5), g(r(PAPER, -19, -13, 38, 26, 1) + p(CLOTH, "M-19-13L0 4L19-13Z"), "translate(32 33) rotate(-8)"),
     c(RED, 32, 37, 6.5), ln("M29.5 34.5L34.5 39.5M34.5 34.5L29.5 39.5", PAPER, 2, 0), ln("M21 46C16 53 23 59 29 56", STEEL, 4), p(STEEL, "M27 52L34 53L29 59Z", 1.5), ln("M46 14L50 9", RED, 3.5))
icon("the-assembly", *[g(p(col, "M-5 6V-6C-5-11 5-11 5-6V6Z"), f"translate(32 33) rotate({a}) translate(0 -18)") for a, col in ((0, TEAL), (52, WINE), (103, GREEN), (154, STONED), (206, VIOLET), (257, AMBER), (308, BLUE))],
     c(WOOD, 32, 33, 14), c(WOODL, 32, 33, 10, 1.3), g(r(PAPER, -5, -6, 10, 12, 1, 1.5) + ln("M-2-2H2M-2 1H2", STONED, 1.3, 0), "translate(32 33) rotate(10)"))

OUT.mkdir(exist_ok=True)
for name, body in ICONS.items():
    (OUT / f"{name}.svg").write_text(f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 64 64">{body}</svg>\n')
print(len(ICONS), "icons")
