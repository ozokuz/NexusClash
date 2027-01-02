"""Makes the sound effects of the economy (a sale, a Share bought, the bell, a buyout, Schemes,
auctions and forecasts), of the Weather (storm bell, its phases, thunder, wind, rain and Flares),
of a growing HQ, of a Testing Range, of Map events, of Glades and of neutral peoples.

Each is a few struck notes, added up from decaying sine waves, and gusts of filtered noise, always
the same noise, so every run writes the same files.
Usage: uv run tools/build_sounds.py
"""

from __future__ import annotations

import math
import random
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
CLICK = ((1.0, 1.0, 1.0), (1.83, 0.7, 0.6))
HORN = ((1.0, 1.0, 1.0), (2.0, 0.55, 0.9), (3.0, 0.3, 0.8), (4.0, 0.12, 0.6))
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
class Gust:
    """Noise without a pitch: when, how long it swells and until it is down to a third."""

    at: float
    swell: float
    decay: float
    lowest: float
    highest: float
    loudness: float = 1.0


@dataclass(frozen=True)
class Sound:
    seconds: float
    peak: float
    notes: tuple[Note, ...] = ()
    gusts: tuple[Gust, ...] = ()
    # Its end runs on into its start.
    loops: bool = False


def clicks(count: int, seconds: float) -> tuple[Note, ...]:
    """Clicks at odd moments, like a counter near something that glows."""
    draws = random.Random(7)
    return tuple(
        Note(
            draws.uniform(0.0, seconds - 0.05),
            draws.uniform(1700.0, 2300.0),
            0.0035,
            CLICK,
            draws.uniform(0.35, 1.0),
        )
        for _ in range(count)
    )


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
    # The colony's bell, struck fast: everyone inside.
    "storm_bell": Sound(
        3.4,
        0.85,
        tuple(Note(i * 0.32, 740.0, 0.42, BELL, 1.0 if i % 2 == 0 else 0.8) for i in range(7)),
    ),
    # The same bell at ease, rising: everyone out again.
    "all_clear": Sound(
        2.8,
        0.7,
        (
            Note(0.0, 740.0, 0.5, BELL, 0.8),
            Note(0.45, 932.3, 0.5, BELL, 0.8),
            Note(0.9, 1108.7, 0.7, BELL, 0.8),
        ),
    ),
    # A low horn of wind with two dull strokes: something comes.
    "omen": Sound(
        3.6,
        0.75,
        (Note(0.2, 146.8, 0.8, BELL, 0.9), Note(1.3, 138.6, 1.0, BELL, 0.9)),
        (Gust(0.0, 1.4, 0.7, 120.0, 520.0, 1.6),),
    ),
    # The first thunder, close by.
    "storm_breaks": Sound(
        3.8,
        0.95,
        (Note(0.0, 48.0, 0.5, WOOD, 0.7),),
        (
            Gust(0.0, 0.01, 0.12, 200.0, 5000.0, 1.4),
            Gust(0.1, 0.1, 0.9, 30.0, 190.0, 5.0),
            Gust(1.1, 0.3, 0.7, 30.0, 140.0, 3.5),
        ),
    ),
    # A strike of Lightning.
    "thunder": Sound(
        2.4,
        0.8,
        (),
        (
            Gust(0.0, 0.004, 0.06, 500.0, 7000.0, 1.6),
            Gust(0.05, 0.05, 0.55, 35.0, 230.0, 4.0),
        ),
    ),
    # A piece of a ship on its way down: a roar that swells as it comes.
    "wreck_falls": Sound(
        2.3,
        0.55,
        (),
        (
            Gust(0.0, 1.9, 0.12, 90.0, 420.0, 2.0),
            Gust(0.3, 1.6, 0.1, 500.0, 1500.0, 0.7),
        ),
    ),
    # It hits: a heavy blow, then plates that ring and settle.
    "wreck_lands": Sound(
        2.6,
        0.9,
        (
            Note(0.0, 44.0, 0.35, WOOD, 1.4),
            Note(0.05, 196.0, 0.3, BELL, 0.35),
            Note(0.22, 262.0, 0.2, BELL, 0.25),
            Note(0.48, 233.0, 0.16, BELL, 0.18),
            Note(0.8, 311.0, 0.12, BELL, 0.1),
        ),
        (
            Gust(0.0, 0.005, 0.1, 150.0, 3500.0, 1.5),
            Gust(0.03, 0.04, 0.6, 30.0, 200.0, 4.0),
        ),
    ),
    # A gun or a machine on a Testing Range, far off: two dull thuds that roll away.
    "test_bang": Sound(
        1.9,
        0.6,
        (Note(0.0, 62.0, 0.12, WOOD, 0.8), Note(0.55, 58.0, 0.12, WOOD, 0.6)),
        (
            Gust(0.0, 0.006, 0.3, 40.0, 420.0, 2.2),
            Gust(0.55, 0.006, 0.35, 35.0, 340.0, 1.6),
        ),
    ),
    # A dry joint, there and back.
    "squeak": Sound(
        0.34,
        0.3,
        (
            Note(0.0, 1240.0, 0.03, WOOD, 0.8),
            Note(0.03, 1410.0, 0.03, WOOD, 0.9),
            Note(0.06, 1560.0, 0.035, WOOD),
            Note(0.17, 1480.0, 0.03, WOOD, 0.7),
            Note(0.2, 1290.0, 0.04, WOOD, 0.6),
        ),
        (Gust(0.0, 0.02, 0.05, 1500.0, 5000.0, 0.25),),
    ),
    "wind_loop": Sound(
        6.0,
        0.5,
        (),
        (
            Gust(0.0, 0.01, 1000.0, 150.0, 420.0, 0.5),
            Gust(0.8, 1.0, 0.9, 260.0, 700.0),
            Gust(3.2, 1.1, 0.8, 200.0, 560.0),
        ),
        loops=True,
    ),
    # A Flare is near: it clicks, and faster as the game plays it.
    "flare_clicks_loop": Sound(5.0, 0.4, clicks(26, 5.0), loops=True),
    # The light of a Flare burns: a low hum and a hiss.
    "flare_loop": Sound(
        5.0,
        0.4,
        (),
        (
            Gust(0.0, 0.01, 1000.0, 45.0, 130.0, 1.2),
            Gust(0.0, 0.01, 1000.0, 3500.0, 9000.0, 0.35),
        ),
        loops=True,
    ),
    # A Flare breaks: the hiss swells up and stays behind.
    "flare_breaks": Sound(
        3.4,
        0.8,
        (Note(0.7, 73.4, 0.9, BELL, 0.8),),
        (
            Gust(0.0, 0.8, 0.7, 1200.0, 9000.0, 1.3),
            Gust(0.3, 0.6, 0.9, 40.0, 160.0, 3.0),
        ),
    ),
    # A wall of dust arrives.
    "dust_breaks": Sound(
        4.0,
        0.8,
        (),
        (
            Gust(0.0, 1.0, 0.9, 140.0, 900.0, 1.6),
            Gust(0.6, 0.5, 1.0, 35.0, 170.0, 3.0),
            Gust(1.4, 0.7, 0.6, 700.0, 3200.0, 0.5),
        ),
    ),
    # Your HQ has grown: four bells up.
    "tier_grown": Sound(
        3.0,
        0.7,
        (
            Note(0.0, 440.0, 0.35, BELL, 0.7),
            Note(0.18, 554.4, 0.35, BELL, 0.7),
            Note(0.36, 659.3, 0.4, BELL, 0.8),
            Note(0.6, 880.0, 0.8, BELL, 0.9),
        ),
    ),
    # A weight falls on the ground, far away, and the ground answers.
    "ground_strike": Sound(
        1.6,
        0.8,
        (Note(0.0, 55.0, 0.16, WOOD), Note(0.42, 41.2, 0.3, WOOD, 0.45)),
        (Gust(0.0, 0.01, 0.12, 30.0, 220.0, 2.0),),
    ),
    # Somebody else's grows: two notes of a horn, far away.
    "rival_tier": Sound(
        2.4,
        0.6,
        (Note(0.0, 196.0, 0.35, HORN), Note(0.4, 146.8, 0.7, HORN, 1.1)),
        (Gust(0.0, 0.05, 0.6, 150.0, 700.0, 0.25),),
    ),
    # The Call of a Map event: a horn over the whole Map, rising.
    "event_call": Sound(
        2.6,
        0.8,
        (
            Note(0.0, 146.8, 0.35, HORN),
            Note(0.3, 196.0, 0.35, HORN),
            Note(0.6, 293.7, 1.0, HORN, 1.2),
        ),
        (),
    ),
    # Its Close: the same horn, falling.
    "event_over": Sound(
        2.2,
        0.7,
        (Note(0.0, 293.7, 0.35, HORN), Note(0.35, 146.8, 0.9, HORN, 1.1)),
        (),
    ),
    # Its Rumour: the first two notes of that horn, so far away that the wind nearly takes them.
    "rumour": Sound(
        2.6,
        0.5,
        (Note(0.35, 146.8, 0.3, HORN, 0.5), Note(0.75, 196.0, 0.8, HORN, 0.6)),
        (Gust(0.0, 0.7, 0.9, 260.0, 900.0, 0.9),),
    ),
    # A way into a Glade: leaves part, and three drops of wood climb.
    "glade_opens": Sound(
        1.9,
        0.55,
        (
            Note(0.3, 523.3, 0.18, WOOD, 0.8),
            Note(0.48, 659.3, 0.18, WOOD, 0.8),
            Note(0.66, 987.8, 0.5, COIN, 0.6),
        ),
        (Gust(0.0, 0.18, 0.3, 1200.0, 5200.0, 1.1),),
    ),
    # The same leaves, and what was asleep under them breathes in.
    "glade_wakes": Sound(
        2.8,
        0.7,
        (Note(0.45, 110.0, 0.5, WOOD), Note(0.8, 116.5, 0.9, HORN, 0.8)),
        (
            Gust(0.0, 0.18, 0.3, 1200.0, 5200.0, 0.9),
            Gust(0.5, 0.7, 0.6, 60.0, 260.0, 2.2),
        ),
    ),
    # Three strokes for three stones, and no bird after them.
    "forbidden_opens": Sound(
        4.2,
        0.85,
        (
            Note(0.0, 98.0, 0.5, BELL),
            Note(0.75, 98.0, 0.5, BELL),
            Note(1.5, 92.5, 1.3, BELL, 1.3),
        ),
        (Gust(1.5, 0.5, 1.1, 35.0, 180.0, 2.6),),
    ),
    # A people by the wayside: a pipe, played for whoever comes.
    "neighbours": Sound(
        1.7,
        0.5,
        (
            Note(0.0, 587.3, 0.16, WOOD),
            Note(0.16, 784.0, 0.16, WOOD),
            Note(0.32, 698.5, 0.14, WOOD),
            Note(0.48, 880.0, 0.45, WOOD),
        ),
    ),
    # A small bell that nobody touched, a little off key.
    "relic_rings": Sound(
        2.2,
        0.65,
        (
            Note(0.0, 1174.7, 0.35, BELL, 0.8),
            Note(0.0, 1201.0, 0.35, COIN, 0.4),
            Note(0.4, 1174.7, 0.6, BELL, 0.7),
        ),
    ),
    "rain_loop": Sound(
        4.0,
        0.4,
        (),
        (
            Gust(0.0, 0.01, 1000.0, 900.0, 7000.0),
            Gust(0.0, 0.01, 1000.0, 120.0, 500.0, 0.5),
        ),
        loops=True,
    ),
}

# How much of a loop's end is mixed into its start.
LOOP_SECONDS = 0.6


def noise(count: int, lowest: float, highest: float, seed: int) -> list[float]:
    """Noise between two frequencies, by one filter that takes off the top and one the bottom."""
    draws = random.Random(seed)
    top = 1.0 - math.exp(-math.tau * highest / RATE)
    bottom = 1.0 - math.exp(-math.tau * lowest / RATE)
    first = second = low = 0.0
    samples = []
    for _ in range(count):
        first += top * (draws.uniform(-1.0, 1.0) - first)
        second += top * (first - second)
        low += bottom * (second - low)
        samples.append(second - low)

    loudness = math.sqrt(sum(sample * sample for sample in samples) / max(1, count))
    return [sample / loudness * 0.3 for sample in samples]


def render(sound: Sound) -> list[float]:
    """The samples of ``sound``, its loudest at its peak."""
    overlap = round(LOOP_SECONDS * RATE) if sound.loops else 0
    count = round(sound.seconds * RATE) + overlap
    samples = [0.0] * count
    for number, gust in enumerate(sound.gusts):
        start = round(gust.at * RATE)
        for i, sample in enumerate(noise(count - start, gust.lowest, gust.highest, number + 1)):
            seconds = i / RATE
            swell = min(1.0, seconds / gust.swell)
            fall = math.exp(-max(0.0, seconds - gust.swell) / gust.decay)
            samples[start + i] += gust.loudness * swell * swell * fall * sample
    for note in sound.notes:
        start = round(note.at * RATE)
        for multiple, loudness, length in note.timbre:
            step = math.tau * note.frequency * multiple / RATE
            for i in range(start, count):
                seconds = (i - start) / RATE
                decay = math.exp(-seconds / (note.decay * length))
                envelope = min(1.0, seconds / ATTACK_SECONDS) * decay
                samples[i] += note.loudness * loudness * envelope * math.sin(step * (i - start))

    if overlap > 0:
        end = samples[count - overlap :]
        samples = samples[: count - overlap]
        for i, sample in enumerate(end):
            share = i / overlap
            samples[i] = samples[i] * math.sqrt(share) + sample * math.sqrt(1.0 - share)

        loudest = max(abs(sample) for sample in samples)
        return [sample / loudest * sound.peak for sample in samples]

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
