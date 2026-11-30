"""Draws the impulse response of a traced room, as the capture tests write it.

Usage: python3 -I scripts/impulse_response.py impulse.txt out.png

The input is one sample a line at 48000 samples a second, an impulse sent at 0.1 seconds. The
picture has the first 0.3 seconds of the waveform over the energy of every 20 milliseconds in
decibels, so the direct sound, the first echoes and the fall of the tail can be read against the
same time.
"""

import math
import sys

from PIL import Image, ImageDraw, ImageFont

RATE = 48000
SENT = 0.1
SCALE = 3
WIDTH, HEIGHT = 1280, 680
INK = (34, 34, 34)
GRID = (222, 222, 222)
LINE = (31, 94, 160)
MARK = (176, 64, 32)


def font(size):
    return ImageFont.load_default(size=size * SCALE)


def main(source, target):
    with open(source, encoding="utf-8") as handle:
        samples = [float(line) for line in handle if line.strip()]

    image = Image.new("RGB", (WIDTH * SCALE, HEIGHT * SCALE), "white")
    draw = ImageDraw.Draw(image)
    small, big = font(15), font(18)

    left, right = 90 * SCALE, (WIDTH - 50) * SCALE
    top_a, bottom_a = 50 * SCALE, 330 * SCALE
    top_b, bottom_b = 410 * SCALE, 620 * SCALE

    loudest = max(abs(s) for s in samples)
    first = next(i for i, s in enumerate(samples) if abs(s) > 0.05 * loudest)
    start = first - int(0.005 * RATE)

    # Waveform over the first 0.3 seconds from just before the direct sound.
    span = int(0.3 * RATE)
    draw.text((left, 14 * SCALE), "Impulse response of a traced room, as heard", fill=INK, font=big)
    for tick in range(0, 7):
        x = left + (right - left) * tick / 6
        draw.line([(x, top_a), (x, bottom_a)], fill=GRID, width=SCALE)
        label = f"{tick * 50} ms"
        draw.text((x - 18 * SCALE, bottom_a + 6 * SCALE), label, fill=INK, font=small)
    middle = (top_a + bottom_a) / 2
    draw.line([(left, middle), (right, middle)], fill=GRID, width=SCALE)
    points = []
    for column in range(int(right - left)):
        lo = start + column * span // int(right - left)
        hi = start + (column + 1) * span // int(right - left)
        chunk = samples[lo:max(hi, lo + 1)]
        points.append((left + column, middle - max(chunk, key=abs) / loudest * (middle - top_a) * 0.95))
    draw.line(points, fill=LINE, width=SCALE)
    x = left + (right - left) * (first - start) / span
    draw.text((x + 6 * SCALE, top_a + 4 * SCALE), "direct sound", fill=MARK, font=small)
    draw.line([(x, top_a), (x, top_a + 30 * SCALE)], fill=MARK, width=SCALE)
    draw.text((left - 78 * SCALE, middle - 8 * SCALE), "pressure", fill=INK, font=small)

    # Energy of every 20 milliseconds in decibels against the loudest of them.
    window = int(0.02 * RATE)
    energy = []
    for at in range(start, min(len(samples), start + int(1.6 * RATE)) - window, window):
        total = sum(s * s for s in samples[at:at + window])
        energy.append(10.0 * math.log10(total + 1e-20))
    peak = max(energy)
    floor = -80.0
    draw.text((left, 376 * SCALE), "Energy in every 20 ms, against the loudest", fill=INK, font=big)
    for db in range(0, -81, -20):
        y = top_b + (bottom_b - top_b) * (-db) / 80
        draw.line([(left, y), (right, y)], fill=GRID, width=SCALE)
        draw.text((left - 56 * SCALE, y - 8 * SCALE), f"{db} dB", fill=INK, font=small)
    for tick in range(0, 9):
        x = left + (right - left) * tick / 8
        draw.text((x - 20 * SCALE, bottom_b + 6 * SCALE), f"{tick * 0.2:.1f} s", fill=INK, font=small)
    points = []
    for index, value in enumerate(energy):
        x = left + (right - left) * (index + 0.5) * 0.02 / 1.6
        y = top_b + (bottom_b - top_b) * min(max(-(value - peak), 0.0), -floor) / -floor
        points.append((x, y))
    draw.line(points, fill=LINE, width=SCALE)

    image = image.resize((WIDTH, HEIGHT), Image.LANCZOS)
    image.save(target)


if __name__ == "__main__":
    if len(sys.argv) != 3:
        sys.exit("Usage: python3 -I scripts/impulse_response.py impulse.txt out.png")
    main(sys.argv[1], sys.argv[2])
