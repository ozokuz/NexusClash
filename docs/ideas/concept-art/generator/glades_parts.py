"""What the models of Glades share: the pictures they come from, their colours and their size."""

from build_models import COLORS
from pictures import load, roster

P = load("glades")
glades = roster("glades")
K = 0.62
# The pictures are dim: these are their colours by the light of a match.
COLORS.update({
    "thicket": "2f5b3a", "thicketdark": "234a34", "thickettop": "3f6f42", "bramble": "4a3b2e",
    "rubble": "77756f", "rubbledark": "56555a", "rubblelight": "95928a",
    "whitestone": "dcd9cd", "whitestonedark": "b4b1a6", "goods": "c9b48a",
    "soil": "57483a", "mud": "54483b", "grass": "5c6b4a", "canvas": "b5a57d", "bark": "5e4a38", "char": "2c2928",
    "wood": "8a6440", "woodlight": "b48b5c", "stone": "85888a", "stonedark": "5f6367", "stonelight": "a5a8a6",
    "rock": "73767a", "rockdark": "54585e", "leafdark": "41654a", "moss": "6b7b48", "brass": "a08347", "rust": "85593f",
    "dark": "3a3a40", "pale": "aca48f",
})
NOBODY = ("crew", "axeman", "lampman", "slab", "plot", "tufts", "light", "stump", "pine", "dead")
COLORS["roofturf"] = "56683f"
