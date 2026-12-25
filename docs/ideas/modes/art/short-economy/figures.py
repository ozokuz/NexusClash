"""Draws the two flat pictures of the page: python3 figures.py. Needs rsvg-convert and magick."""
import random
import subprocess
from math import cos, pi, sin
from pathlib import Path

HERE = Path(__file__).resolve().parent
BG, PANEL, LINE, TEXT, DIM = "#1c1e24", "#272a32", "#3b3f4a", "#d9d3c3", "#9a988f"
TEAL, RED, GOLD, GREEN, WOOD = "#4a9aa6", "#c0604c", "#c8a350", "#7ba35c", "#a0774c"


def t(x, y, s, size=17, c=TEXT, a="start", b=False):
    s = s.replace("&", "&amp;").replace("<", "&lt;")
    return f'<text x="{x}" y="{y}" font-family="Noto Sans, DejaVu Sans" font-size="{size}" fill="{c}" text-anchor="{a}" font-weight="{700 if b else 400}">{s}</text>'


def r(x, y, w, h, f, rx=3, s="none", sw=1.5): return f'<rect x="{x}" y="{y}" width="{w}" height="{h}" rx="{rx}" fill="{f}" stroke="{s}" stroke-width="{sw}"/>'
def line(pts, c, w=2, dash=""): return f'<polyline points="{" ".join(f"{x:.1f},{y:.1f}" for x, y in pts)}" fill="none" stroke="{c}" stroke-width="{w}" stroke-linejoin="round" stroke-dasharray="{dash}"/>'
def dot(x, y, rad, c, s="none"): return f'<circle cx="{x}" cy="{y}" r="{rad}" fill="{c}" stroke="{s}" stroke-width="2"/>'


def save(name, w, h, body):
    svg = f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {w} {h}" width="{w}" height="{h}">{r(0, 0, w, h, BG, 14)}{"".join(body)}</svg>'
    png = HERE / f"{name}.png"
    subprocess.run(["rsvg-convert", "-o", png], input=svg.encode(), check=True)
    subprocess.run(["magick", png, "-quality", "90", HERE / f"{name}.webp"], check=True)
    png.unlink()


def screen():
    rnd, o = random.Random(4), []
    # top bar
    o += [r(16, 16, 1408, 58, PANEL), dot(44, 45, 11, GOLD), t(64, 52, "412 Credits", 22, b=True), t(218, 51, "+186 a minute", 16, GREEN),
          t(384, 51, "Worth 3,120", 18), t(530, 51, "9 of 9 Claims", 18, DIM), t(720, 52, "10:42", 24, a="middle", b=True), t(764, 51, "The squeeze", 16, DIM)]
    for x, w, head, s, c in ((890, 178, "Auction 2:18", "Party Wall", GOLD), (1076, 170, "Trader 0:35", "wants Glass", TEAL), (1254, 160, "Forecast 1:10", "Coal, Wood", RED)):
        o += [r(x, 22, w, 46, "#30343e", 3, c), t(x + 10, 41, head, 14, c, b=True), t(x + 10, 60, s, 15)]
    # market
    o += [r(16, 86, 452, 640, PANEL), t(32, 114, "Market", 19, b=True)]
    for x, s in ((192, "Price"), (262, "Last 3 min"), (352, "Shelf"), (456, "You")):
        o.append(t(x, 114, s, 13, DIM, "end" if s == "You" else "start"))
    rows = [("Wood", WOOD, 13, 38, 60, 1), ("Stone", "#8a8a84", 8, 72, 44, -1), ("Ore", "#8c5b43", 12, 58, 0, 0), ("Coal", "#4c4f59", 31, 14, 6, 1), ("Crystal", "#77b0c4", 30, 50, 12, 0),
            ("Grain", "#b89c55", 10, 61, 0, 0), ("Herbs", "#6f9158", 17, 41, 0, 1), ("Planks", "#c09a6a", 17, 52, 22, 0), ("Metal", "#95a0aa", 38, 39, 18, 1), ("Rations", "#b3875a", 24, 60, 9, 0),
            ("Glass", "#9cc4c8", 51, 21, 31, 1), ("Tools", "#7e868e", 64, 66, 4, -1), ("Parts", "#8b7a55", 75, 59, 0, 0), ("Medicine", "#a2685c", 58, 70, 0, -1), ("Instruments", "#c39d4e", 121, 27, 2, 1)]
    for i, (n, c, p, shelf, you, up) in enumerate(rows):
        y = 128 + i * 39.5
        if n == "Glass":
            o.append(r(22, y, 440, 37, "#363b47", 3, TEAL))
        o += [r(32, y + 9, 18, 18, c), t(60, y + 25, n), t(222, y + 25, str(p), 18, GREEN if up > 0 else RED if up < 0 else TEXT, "end", True)]
        o.append(f'<path d="M{234} {y + (12 if up > 0 else 24)}l5 {9 if up > 0 else -9}h-10Z" fill="{GREEN if up > 0 else RED}"/>' if up else "")
        v, pts = 18 + up * 9, []
        for k in range(12):
            pts.append((262 + k * 6.6, y + max(6, min(31, v))))
            v += -up * 1.7 + rnd.uniform(-2.6, 2.6)
        o += [line(pts, DIM, 1.8), r(352, y + 14, 62, 9, "#1b1d22", 2), r(352, y + 14, 62 * shelf / 80, 9, RED if shelf < 22 else "#7d8390", 2), r(397, y + 10, 2, 17, GOLD, 0), t(456, y + 25, str(you), 17, TEXT if you else DIM, "end")]
    # map with claims
    o += [r(480, 86, 600, 480, "#3a4034", 3), '<clipPath id="map"><rect x="480" y="86" width="600" height="480" rx="3"/></clipPath><g clip-path="url(#map)">']
    for _ in range(26):
        x, y = rnd.uniform(500, 1050), rnd.uniform(110, 540)
        o.append(f'<ellipse cx="{x:.0f}" cy="{y:.0f}" rx="{rnd.uniform(24, 60):.0f}" ry="{rnd.uniform(14, 34):.0f}" fill="{rnd.choice(("#424938", "#353b31", "#474a3a"))}"/>')
    o.append('<path d="M700 86q30 110-20 190t40 160q30 60 0 130h28q26-70-4-132t-34-150q46-90 22-198Z" fill="#53503f"/></g>')
    def lot(gx, gy, c, mark="", w=1, h=1, wide=2.5):
        x, y = 500 + gx * 36, 118 + gy * 36
        return r(x, y, 34 * w + 2 * (w - 1), 34 * h + 2 * (h - 1), "#2b2e35", 3, c, wide) + t(x + 17 * w, y + 17 * h + 7, mark, 17, c, "middle", True)
    mine = [(1, 8, "G"), (2, 8, "G"), (3, 8, "C"), (1, 9, "S"), (2, 10, "P"), (4, 9, "W"), (5, 11, "W"), (4, 6, "O"), (7, 10, "C")]
    his = [(11, 1, "M"), (12, 1, "O"), (13, 1, "O"), (12, 2, "T"), (14, 3, "C"), (10, 3, "W"), (13, 4, "P")]
    hers = [(13, 9, "F"), (14, 9, "R"), (12, 10, "H"), (14, 10, "D"), (11, 8, "C"), (12, 8, "X")]
    o += [lot(2, 9, TEAL, "HQ", 2, 1, 4), lot(11, 2, RED, "HQ", 1, 1, 4), lot(13, 10, GOLD, "HQ", 1, 1, 4)] + [lot(*m[:2], TEAL, m[2]) for m in mine] + [lot(*m[:2], RED, m[2]) for m in his] + [lot(*m[:2], GOLD, m[2]) for m in hers]
    o += [line([(702, 484), (650, 470), (610, 455)], TEAL, 2, "5 5"), t(664, 500, "Freight 2", 13, TEAL)]
    o += [f'<ellipse cx="790" cy="246" rx="36" ry="15" fill="#a89a78"/><path d="M766 270h50l-8 13h-34Z" fill="{WOOD}"/>', t(790, 304, "0:35", 15, TEXT, "middle", True)]
    o += [dot(560, 200, 19, "none", GOLD), t(560, 207, "?", 20, GOLD, "middle", True), t(560, 237, "Glade", 13, GOLD, "middle")]
    # order panel for the chosen Good
    o += [r(480, 578, 600, 148, PANEL), t(496, 606, "Glass  51", 20, b=True), t(604, 606, "sell 10 now: about 440", 15, DIM)]
    for i, (s, c) in enumerate((("Sell 10", GREEN), ("Sell 1", GREEN), ("Buy 1", GOLD), ("Buy 10", GOLD))):
        o += [r(496 + i * 96, 620, 88, 34, "#30343e", 3, c), t(540 + i * 96, 643, s, 15, c, "middle", True)]
    o += [t(496, 684, "Keep", 15), r(544, 670, 52, 22, "#1b1d22", 3, LINE), t(570, 687, "10", 15, a="middle"), t(606, 684, "and sell the rest above", 15), r(780, 670, 52, 22, "#1b1d22", 3, LINE), t(806, 687, "40", 15, a="middle"),
          t(496, 712, "Buy up to", 15), r(574, 698, 52, 22, "#1b1d22", 3, LINE), t(600, 715, "0", 15, a="middle"), t(636, 712, "when it is below", 15), r(780, 698, 52, 22, "#1b1d22", 3, LINE), t(806, 715, "20", 15, a="middle"),
          t(1064, 643, "Borrow 20 to sell", 15, DIM, "end"), t(1064, 684, "Contract: 30 Glass", 15, TEAL, "end", True), t(1064, 706, "due 14:00, 22 to go", 15, DIM, "end")]
    # rivals and shares
    o += [r(1092, 86, 332, 640, PANEL), t(1108, 114, "Shares", 19, b=True), t(1408, 114, "price of the next one", 13, DIM, "end")]
    def side(y, name, c, holders, price, worth, debt, note):
        out = [r(1102, y, 312, 178, "#2d3039", 3, c, 1.5), t(1116, y + 27, name, 18, c, b=True), t(1400, y + 27, str(price), 20, TEXT, "end", True)]
        for i, h in enumerate(holders):
            out.append(r(1116 + i * 28.5, y + 42, 23, 26, h or "none", 3, h or DIM, 1.8))
        out += [t(1116, y + 94, f"Worth {worth}", 16), t(1400, y + 94, f"Debt {debt}" if debt else "no Debt", 16, RED if debt else DIM, "end"), t(1116, y + 118, note, 14, DIM),
                r(1116, y + 130, 136, 32, "#363b47", 3, c), t(1184, y + 152, "Buy one", 15, a="middle", b=True), r(1262, y + 130, 138, 32, "#363b47", 3, LINE), t(1331, y + 152, "Sell one back" if name == "You" else "Look closer", 15, DIM, "middle")]
        return out
    o += side(128, "You", TEAL, [TEAL] * 4 + [GOLD] + [None] * 5, 343, "3,120", 0, "1 held by a rival pays 21 a minute")
    o += side(318, "Clankers", RED, [RED] * 4 + [TEAL] * 2 + [GOLD] * 2 + [None] * 2, 294, "2,100", 340, "You need 4 more to buy it out")
    o += side(508, "Gilded Mire", GOLD, [GOLD] * 5 + [None] * 5, 286, "2,600", 0, "Its books: open a Broker's Office")
    # bottom: ticker, contracts, back market
    o += [r(16, 738, 1408, 40, "#c9bd9c", 2)]
    x = 32
    for s, c in (("10:41  unknown buys 12 Coal", "#3a342a"), ("10:39  unknown sells 20 Metal", "#3a342a"), ("10:36  a Strike was sold at the Back Market", "#4a3a6a"), ("10:30  Gilded Mire buys 1 Share of you", "#6d5312"), ("10:22  Coal shelf is low", "#3a342a")):
        o.append(t(x, 764, s, 15, c, b=True)); x += len(s) * 7.9 + 24
    o += [r(16, 790, 700, 94, PANEL), t(32, 815, "Contracts", 16, b=True)]
    for i, (s, d, c) in enumerate((("30 Glass at 45", "signed by you", TEAL), ("24 Tools at 88", "open", DIM), ("40 Rations at 33", "signed by Clankers", RED))):
        o += [r(32 + i * 226, 824, 214, 48, "#30343e", 3, c), t(44 + i * 226, 844, s, 15), t(44 + i * 226, 863, d, 14, c)]
    o += [r(728, 790, 696, 94, PANEL), t(744, 815, "Back Market", 16, b=True), t(1408, 815, "your price: the usual", 13, DIM, "end")]
    for i, (n, slug, p) in enumerate((("False Shortage", "false-shortage", 170), ("Inspector", "inspector", 80), ("Watchman", "watchman", 90), ("Lights On", "lights-on", 60))):
        svg = (HERE / "icons" / f"{slug}.svg").read_text().split(">", 1)[1].rsplit("</svg>", 1)[0]
        o += [r(744 + i * 168, 824, 158, 50, "#30343e", 3, LINE), f'<g transform="translate({746 + i * 168} 826) scale(.72)">{svg}</g>', t(794 + i * 168, 845, n, 13), t(794 + i * 168, 865, str(p), 15, GOLD, b=True)]
    save("screen", 1440, 900, o)


def chart():
    o = []
    X = lambda m: 90 + m * 49
    Y = lambda w: 560 - w * 0.062
    for a, b, n, f in ((0, 3, "Founding", "#22252c"), (3, 10, "Growth", "#262931"), (10, 18, "The squeeze", "#22252c"), (18, 26, "The buyout", "#262931")):
        o += [r(X(a), 60, X(b) - X(a), 500, f, 0), t((X(a) + X(b)) / 2, 50, n, 17, DIM, "middle")]
    for w in range(0, 8001, 2000):
        o += [line([(X(0), Y(w)), (X(26), Y(w))], LINE, 1), t(80, Y(w) + 6, f"{w:,}", 15, DIM, "end")]
    for m in range(0, 26, 5):
        o.append(t(X(m), 586, f"{m}:00", 15, DIM, "middle"))
    o.append(t(X(0) + 8, 80, "Worth, in Credits", 15, DIM))
    data = {
        "Clankers": (RED, [(0, 1000), (3, 1250), (5, 1500), (7, 2100), (9, 2700), (10.6, 2100), (12, 2700), (14, 4100), (16, 5700), (18.8, 7470), (20.1, 5110), (21, 5200), (22, 5750), (23.4, 5750), (23.9, 2070), (25.1, 2100)]),
        "Elarans": (TEAL, [(0, 1000), (3, 1150), (6, 1900), (9, 2900), (11, 3600), (13, 4300), (14, 2700), (16, 2250), (18.8, 2000), (20.7, 2000), (20.8, 720), (22, 950)]),
        "Gilded Mire": (GOLD, [(0, 1000), (3, 1300), (6, 1500), (9, 1900), (11, 2100), (14, 3000), (17, 3900), (20, 4700), (22.8, 5000), (23.35, 2600), (23.9, 3520), (24.1, 2860), (25.1, 2950)]),
    }
    for n, (c, p) in data.items():
        o.append(line([(X(m), Y(w)) for m, w in p], c, 4))
    o += [t(X(16.2), Y(6350), "Clankers", 19, RED, "end", True), t(X(11.1), Y(4350), "Elarans", 19, TEAL, "middle", True), t(X(16.6), Y(3150), "Gilded Mire", 19, GOLD, "start", True)]
    def note(n, m, w, dy=0):
        x, y = X(m), Y(w) + dy
        return dot(x, y, 13, "#e4dcc6", "#1c1e24") + t(x, y + 6, str(n), 16, "#1c1e24", "middle", True)
    o += [note(1, 5, 1500, -24), note(2, 10.6, 2100, 26), note(3, 14, 2700, 26), note(4, 18.8, 7470, -22), note(5, 22, 950, 24), note(6, 23.9, 2070, 26), note(7, 25.1, 2950, -24)]
    keys = ("1 First auction", "2 The strike", "3 The Glass contract fails", "4 First Share order", "5 Elarans bought", "6 Buying back on Debt", "7 Clankers bought")
    x = 90
    for k in keys:
        o.append(t(x, 622, k, 15, TEXT)); x += len(k) * 7.6 + 24
    save("example_match", 1440, 645, o)


screen()
chart()
