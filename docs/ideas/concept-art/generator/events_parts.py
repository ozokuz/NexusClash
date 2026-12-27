"""What the models of Map events share: the pictures they come from, their colours and their size."""

from build_models import COLORS
from pictures import load, roster

P = load("map-events")
events = roster("events")
K = 0.62
COLORS.update({
    "goods": "c9b48a", "plank": "8f7049", "timberdark": "55402d", "iron": "4a4d52",
    "paving": "8a8780", "pavingmid": "77756f", "pavingdark": "636260", "pavingmoss": "6b7355",
    "basin": "3f6f7c", "basinlight": "5f909b", "kerbstone": "8f8c84", "hull": "7d5a3a", "hulldark": "3d3430",
    "deck": "a5835a", "awning": "7b3b3c", "cream": "cdbf9c",
})
COLORS.update({
    "coat": "5b5963", "olive": "6b7049", "wheat": "b0955a", "rival": "8d4644", "ochre": "a07e40", "paper": "d9d0b6",
    "hide": "7d6450", "hidelight": "a08563", "wood": "8a6440", "woodlight": "b48b5c", "bark": "5e4a38", "dark": "3a3a40",
    "brass": "a08347", "stone": "85888a", "stonedark": "5f6367", "stonelight": "a5a8a6", "cloth": "bfb08c", "ash": "4d4845",
    "char": "2f2b2a", "water": "5f9cb0", "steel": "8f9ba3", "rust": "85593f", "crystal": "75649f", "moss": "6b7b48",
    "leafdark": "41654a", "grass": "5c6b4a", "sheetwhite": "d6d1c4",
})
NOBODY = ("guy", "patch", "terrain", "tuft", "pine", "stones")
