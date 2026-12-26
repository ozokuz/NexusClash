"""Makes the sound effects of the economy: a sale, a Share bought, the bell, a buyout, Schemes,
auctions and forecasts.

Each is a few struck notes, added up from decaying sine waves, so every run writes the same files.
Usage: uv run tools/build_sounds.py
"""

from __future__ import annotations

import math
import struct
import wave
from dataclasses import dataclass
from pathlib import Path

AUDIO = Path(__file__).resolve().parent.parent / "src/NexusClash.Game/Game/App/Audio"
RATE = 32000
ATTACK_SECONDS = 0.003
FADE_SECONDS = 0.03

# What sounds along with a note: its frequency, loudness and length as multiples of the note's.
COIN = ((1.0, 1.0, 1.0), (2.76, 0.45, 0.6), (5.4, 0.2, 0.35))
WOOD = ((1.0, 1.0, 1.0), (4.0, 0.25, 0.3))
BELL = (
    (0.5, 0.45, 1.4),
    (1.0, 1.0, 1.0),
    (1.19, 0.5, 0.8),
    (2.0, 0.4, 0.6),
    (2.74, 0.25, 0.4),
    (4.1, 0.12, 0.25),
)


@dataclass(frozen=True)
class Note:
    """One struck note: when, how high, and how long until it is down to a third."""

    at: float
    frequency: float
    decay: float
    timbre: tuple[tuple[float, float, float], ...]
    loudness: float = 1.0


@dataclass(frozen=True)
class Sound:
    seconds: float
    peak: float
    notes: tuple[Note, ...]


SOUNDS = {
    # Two coins on the counter.
    "sale": Sound(0.4, 0.45, (Note(0.0, 1568.0, 0.05, COIN, 0.7), Note(0.07, 2093.0, 0.09, COIN))),
    # Two falling notes: something of yours went.
    "share_bought": Sound(0.8, 0.7, (Note(0.0, 659.3, 0.14, WOOD), Note(0.15, 440.0, 0.2, WOOD))),
    # A bell struck twice.
    "bell": Sound(2.6, 0.8, (Note(0.0, 587.3, 0.55, BELL), Note(0.55, 587.3, 0.65, BELL))),
    # A gavel, then a chord.
    "buyout": Sound(
        1.6,
        0.8,
        (
            Note(0.0, 180.0, 0.05, WOOD, 1.4),
            Note(0.16, 180.0, 0.06, WOOD, 1.6),
            Note(0.34, 293.7, 0.4, BELL, 0.6),
            Note(0.38, 440.0, 0.4, BELL, 0.5),
            Note(0.42, 587.3, 0.45, BELL, 0.5),
        ),
    ),
    # Three sneaking steps down, the last one off key.
    "scheme": Sound(
        0.9,
        0.65,
        (
            Note(0.0, 392.0, 0.08, WOOD),
            Note(0.14, 370.0, 0.08, WOOD),
            Note(0.28, 277.2, 0.22, WOOD, 1.2),
        ),
    ),
    # The same steps back up, into the light.
    "exposed": Sound(
        1.1,
        0.6,
        (
            Note(0.0, 392.0, 0.08, WOOD),
            Note(0.12, 493.9, 0.08, WOOD),
            Note(0.24, 784.0, 0.3, COIN, 0.8),
        ),
    ),
    # Two knocks of a gavel.
    "gavel": Sound(
        0.5, 0.75, (Note(0.0, 180.0, 0.05, WOOD, 1.0), Note(0.18, 165.0, 0.07, WOOD, 1.3))
    ),
    # A knock and a higher answer.
    "outbid": Sound(0.5, 0.6, (Note(0.0, 220.0, 0.05, WOOD), Note(0.1, 587.3, 0.1, WOOD, 0.8))),
    # A soft barometer chime, slowly falling.
    "forecast": Sound(
        1.8,
        0.55,
        (
            Note(0.0, 880.0, 0.3, BELL, 0.7),
            Note(0.3, 698.5, 0.35, BELL, 0.7),
            Note(0.6, 523.3, 0.45, BELL, 0.8),
        ),
    ),
}


def render(sound: Sound) -> list[float]:
    """The samples of ``sound``, its loudest at its peak."""
    count = round(sound.seconds * RATE)
    samples = [0.0] * count
    for note in sound.notes:
        start = round(note.at * RATE)
        for multiple, loudness, length in note.timbre:
            step = math.tau * note.frequency * multiple / RATE
            for i in range(start, count):
                seconds = (i - start) / RATE
                decay = math.exp(-seconds / (note.decay * length))
                envelope = min(1.0, seconds / ATTACK_SECONDS) * decay
                samples[i] += note.loudness * loudness * envelope * math.sin(step * (i - start))

    loudest = max(abs(sample) for sample in samples)
    fade = round(FADE_SECONDS * RATE)
    return [
        sample / loudest * sound.peak * min(1.0, (count - i) / fade)
        for i, sample in enumerate(samples)
    ]


def write(path: Path, samples: list[float]) -> None:
    with wave.open(str(path), "wb") as file:
        file.setnchannels(1)
        file.setsampwidth(2)
        file.setframerate(RATE)
        file.writeframes(b"".join(struct.pack("<h", round(sample * 32767)) for sample in samples))


def main() -> None:
    for name, sound in SOUNDS.items():
        path = AUDIO / f"{name}.wav"
        write(path, render(sound))
        print(f"[NexusClash] Wrote {path.name} ({sound.seconds} s)")


if __name__ == "__main__":
    main()
