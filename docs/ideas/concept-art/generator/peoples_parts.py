"""What the models of the neutral peoples share. Their pictures are among those of Map events."""

from build_models import COLORS
from events_parts import K, P
from pictures import roster

__all__ = ["K", "P", "peoples"]
peoples = roster("peoples")
COLORS.update({
    "moth": "a1957f", "mothdark": "6d6153", "plum": "684e61", "teal": "3f7478", "tealdark": "2f5659", "slate": "565e66",
    "straw": "a8935e", "strawdark": "85734a", "bean": "5c7a45", "bed": "8f7f63", "beddark": "7c6d55", "white": "dcd9cd", "red": "8d4644",
    "suit": "3f444e", "firm": "56704f", "plaster": "b7ab91", "yolk": "b98a3c", "shellgrey": "6a727b",
})
