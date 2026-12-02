"""Writes the head-related impulse responses of a published measurement as the module's flat file.

Usage:
    python3 -I scripts/hrtf.py list
    python3 -I scripts/hrtf.py build [--shipped | --set SET [HEAD ...]]
                                     [--out data/hrtf] [--cache DIR]

The measurements are fetched from where their authors publish them and are never kept in the
repository as they were. A head is a SOFA file (AES69, convention SimpleFreeFieldHRIR) of
responses to a source at each of many directions. For each head the script writes, beside one
another in the folder of its set, the flat file `<head>.ahrf` the module reads, the figures
`<head>.figures` the module's tests read the interaural time and level of the rendering against,
and, once for the set, the license the measurement is published under and a notice of what was
changed. `list` prints the sets and heads and which of them the repository holds. A head the
repository does not hold is built the same way, by name, and is left out of git by `.gitignore`.

The reader needs numpy and either h5py or the pure Python pyfive, whichever is installed, and
nothing else. HUTUBS is published as one archive of 1.3 GB, so its member is read from the archive
by range requests and the rest is not downloaded.

The flat file is little endian. It opens with the bytes `AHRF`, a version, the sample rate, the
taps of a response, the direction count, the sample of a response at which its onset lies and
the scale of the 16 bit samples. Then come the azimuth and the elevation in degrees of each
direction, as SOFA has them, with the azimuth counted counter-clockwise from the front. Then
come the delays of the left and the right ear in samples of each direction, the time the sound
takes to reach that ear beyond the earliest ear of the set, and the samples, the left response
of each direction and then the right.

A response is stored with its delay removed, so the module mixes the responses of three
neighboring directions without the comb that mixing delayed responses makes, and puts the
delay back as a fractional delay of the mix. The arrival of a response is its group delay from
500 Hz to 4 kHz, which neighboring directions of a set keep within a fraction of a sample of
the shift that lines their pulses up, moved earlier by the lead the pulse of the set has on its
group delay at the median. The response is advanced by a fractional shift so that the arrival
lies on `LEAD`. All
responses are scaled by one number of the set, so that the mean magnitude over directions and
ears from 200 to 600 Hz is one, the gain of an ear that hears a free field as the center of the
head would.
"""

import argparse
import io
import math
import os
import struct
import sys
import tempfile
import time
import urllib.request
import zipfile

import numpy as np

try:
    import h5py
except ImportError:
    import pyfive as h5py

MAGIC = b"AHRF"
VERSION = 1
LEAD = 64
ARRIVAL_BAND = (500.0, 4000.0)
BAND = (200.0, 600.0)
CUTOFF = 1500.0
BLOCK = 4 * 1024 * 1024
AGENT = {"User-Agent": "hrtf.py"}

APACHE = "https://www.apache.org/licenses/LICENSE-2.0.txt"
CC_BY = "https://creativecommons.org/licenses/by/4.0/legalcode.txt"
ZENODO = "https://zenodo.org/api/records/12092466/files/{}_HRIR_SOFA.zip/content"
HUTUBS = "https://depositonce.tu-berlin.de/bitstreams/9f8b8874-c567-43fa-9085-eac010599a66/download"
MIT = "https://sofacoustics.org/data/database/mit/mit_kemar_{}_pinna.sofa"

# The sets, by the name a game gives. `heads` maps a head's name to what the head is, `held` is
# the heads the repository holds, and `license` is the license text fetched beside the files.
SETS = {
    "sadie2": {
        "title": "SADIE II",
        "heads": {
            "d1": "Neumann KU100 dummy head, 8802 directions",
            "d2": "KEMAR dummy head, 8802 directions",
            **{f"h{n}": f"Human subject {n}, 2114 directions" for n in range(3, 21)},
        },
        "held": ["d1", "d2"],
        "license": APACHE,
        "license_file": "LICENSE-2.0.txt",
        "terms": (
            "Copyright 2018, University of York. The measurements are licensed under the Apache\n"
            "License, Version 2.0, whose text is LICENSE-2.0.txt beside this file. They were\n"
            "measured by the AudioLab of the Department of Electronic Engineering, University of\n"
            "York, as described in Armstrong, C., Thresh, L., Murphy, D. and Kearney, G. (2018),\n"
            "\"A Perceptual Evaluation of Individual and Non-Individual HRTFs: A Case Study of\n"
            "the SADIE II Database\", Applied Sciences 8(11), https://doi.org/10.3390/app8112029.\n"
            "The database is at https://www.york.ac.uk/sadie-project/database.html."
        ),
    },
    "mit": {
        "title": "MIT KEMAR",
        "heads": {
            "normal": "KEMAR with the normal pinna, 710 directions",
            "large": "KEMAR with the large pinna, 710 directions",
        },
        "held": ["normal", "large"],
        "license": None,
        "license_file": None,
        "terms": (
            "MIT Media Lab. The data is provided without any usage restrictions, and the authors\n"
            "ask that Gardner, W. G. and Martin, K. D. (1995), \"HRTF measurements of a KEMAR\",\n"
            "Journal of the Acoustical Society of America 97, 3907-3908, is cited where it is\n"
            "used for research or commercial applications. The SOFA files were converted from\n"
            "the measurements by Piotr Majdak and Michael Mihocic of the Acoustics Research\n"
            "Institute of the Austrian Academy of Sciences, and are published at\n"
            "https://sofacoustics.org/data/database/mit/."
        ),
    },
    "hutubs": {
        "title": "HUTUBS",
        "heads": {f"pp{n}": f"Subject {n}, measured, 440 directions" for n in range(1, 97)},
        "held": ["pp96"],
        "license": CC_BY,
        "license_file": "LICENSE-CC-BY-4.0.txt",
        "terms": (
            "Brinkmann, F., Dinakaran, M., Pelzer, R., Grosche, P., Voss, D. and Weinzierl, S.\n"
            "(2019), \"A Cross-Evaluated Database of Measured and Simulated HRTFs Including 3D\n"
            "Head Meshes, Anthropometric Features, and Headphone Impulse Responses\", Journal of\n"
            "the Audio Engineering Society 67(9), 705-718. The database of the Audio Communication\n"
            "Group of the Technische Universitaet Berlin is licensed under the Creative Commons\n"
            "Attribution 4.0 International license, whose legal code is LICENSE-CC-BY-4.0.txt\n"
            "beside this file, https://creativecommons.org/licenses/by/4.0/. It is published at\n"
            "https://doi.org/10.14279/depositonce-8487. Subject 96 is the FABIAN head and torso\n"
            "simulator. Only the measured responses are converted, not the simulated ones."
        ),
    },
}

# The directions the figures are read at, as azimuth and elevation in degrees. Each is read at
# the direction of the head nearest to it, which the figures name.
PROBES = [(az, 0) for az in range(0, 360, 30)] + [(0, 45), (90, 45), (270, 45), (180, 45), (0, -30)]


def text(value):
    """A SOFA attribute as a string, whichever library read it."""
    if isinstance(value, np.ndarray):
        value = value.ravel()[0]
    if isinstance(value, bytes):
        value = value.decode("utf-8", "replace")
    return str(value).strip()


def fetch(url, target):
    """Downloads a file to a path unless it is there already."""
    if os.path.exists(target):
        return
    print(f"fetching {url}", file=sys.stderr)
    with urllib.request.urlopen(urllib.request.Request(url, headers=AGENT)) as reply, \
            open(target + ".part", "wb") as out:
        while block := reply.read(BLOCK):
            out.write(block)
    os.replace(target + ".part", target)


class Remote(io.RawIOBase):
    """A file on a server that answers range requests, read in blocks of four megabytes."""

    def __init__(self, url):
        # The server answers a HEAD request with a page of its own and redirects only a GET, so
        # the size is read from the range of the first byte, and the address after the redirect
        # is kept so that no block is asked for twice.
        with urllib.request.urlopen(urllib.request.Request(url, headers={**AGENT, "Range": "bytes=0-0"})) as reply:
            self.url = reply.geturl()
            self.size = int(reply.headers["Content-Range"].rsplit("/", 1)[1])
        self.at = 0
        self.have = (-1, b"")

    def seekable(self):
        return True

    def readable(self):
        return True

    def tell(self):
        return self.at

    def seek(self, offset, whence=io.SEEK_SET):
        self.at = {io.SEEK_SET: 0, io.SEEK_CUR: self.at, io.SEEK_END: self.size}[whence] + offset
        return self.at

    def readinto(self, buffer):
        first = self.at // BLOCK * BLOCK
        if self.have[0] != first:
            last = min(first + BLOCK, self.size) - 1
            request = urllib.request.Request(self.url, headers={**AGENT, "Range": f"bytes={first}-{last}"})
            with urllib.request.urlopen(request) as reply:
                self.have = (first, reply.read())
        chunk = self.have[1][self.at - first:self.at - first + len(buffer)]
        buffer[:len(chunk)] = chunk
        self.at += len(chunk)
        return len(chunk)


def source(name, head, cache):
    """The path of a head's SOFA file, fetched to the cache, and what it was fetched from."""
    if name == "sadie2":
        label = head.upper()
        archive = os.path.join(cache, f"{label}_HRIR_SOFA.zip")
        url = ZENODO.format(label)
        fetch(url, archive)
        with zipfile.ZipFile(archive) as zipped:
            member = next(m for m in zipped.namelist() if m.endswith("_48K_24bit_256tap_FIR_SOFA.sofa"))
            return zipped.extract(member, os.path.join(cache, name)), url
    if name == "mit":
        url = MIT.format(head)
        target = os.path.join(cache, f"mit_{head}.sofa")
        fetch(url, target)
        return target, url
    target = os.path.join(cache, f"{head}_HRIRs_measured.sofa")
    if not os.path.exists(target):
        print(f"reading {head} from the archive {HUTUBS}", file=sys.stderr)
        with zipfile.ZipFile(io.BufferedReader(Remote(HUTUBS), BLOCK)) as zipped:
            with zipped.open(f"HRIRs/{head}_HRIRs_measured.sofa") as member, open(target, "wb") as out:
                out.write(member.read())
    return target, HUTUBS


def read(path):
    """The responses, directions, rate and global attributes of a SimpleFreeFieldHRIR file."""
    with h5py.File(path, "r") as sofa:
        responses = np.asarray(sofa["Data.IR"][...], dtype=np.float64)
        rate = float(np.ravel(sofa["Data.SamplingRate"][...])[0])
        delay = np.broadcast_to(np.asarray(sofa["Data.Delay"][...], dtype=np.float64), responses.shape[:2])
        position = np.asarray(sofa["SourcePosition"][...], dtype=np.float64)
        units = text(sofa["SourcePosition"].attrs["Units"])
        kind = text(sofa["SourcePosition"].attrs["Type"])
        attributes = {name: text(sofa.attrs[name]) for name in sofa.attrs}
    if kind != "spherical" or not units.startswith("degree, degree"):
        raise SystemExit(f"{path}: the source positions are {kind} in {units}, not spherical degrees")
    if responses.ndim != 3 or responses.shape[1] != 2:
        raise SystemExit(f"{path}: the responses are not a pair of ears")
    return responses, rate, delay, position[:, 0] % 360.0, position[:, 1], attributes


def group_delay(response, rate):
    """The group delay of the response in samples over `ARRIVAL_BAND`, weighted by the energy.

    A crossing of a share of the peak, of the raw response or of its envelope, lands on a ripple
    before the main lobe in one direction and on the lobe in the next, tens of samples apart, and
    responses lined up so comb when they are mixed. The group delay is a sum over the whole
    response and moves smoothly from one direction to the next, within a third of a sample of the
    shift that lines the neighbors up by cross correlation.
    """
    size = 1024
    ramp = np.arange(len(response))
    spectrum = np.fft.rfft(response, size)
    ramped = np.fft.rfft(response * ramp, size)
    frequency = np.fft.rfftfreq(size, 1.0 / rate)
    band = (frequency >= ARRIVAL_BAND[0]) & (frequency <= ARRIVAL_BAND[1])
    energy = np.sum(np.abs(spectrum[band]) ** 2)
    return float(np.sum(np.real(np.conj(spectrum[band]) * ramped[band])) / energy)


def advance(response, shift):
    """A response moved earlier by a fractional number of samples, by a phase shift."""
    size = len(response)
    spectrum = np.fft.rfft(response, 2 * size)
    spectrum *= np.exp(2j * np.pi * np.arange(spectrum.size) * shift / (2 * size))
    return np.fft.irfft(spectrum, 2 * size)[:size]


def convert(responses, rate, delay):
    """The responses with their onsets removed, the delay of each ear and the scale of the set."""
    count, _, taps = responses.shape
    onsets = np.empty((count, 2))
    aligned = np.empty_like(responses)
    for d in range(count):
        for ear in range(2):
            onsets[d, ear] = group_delay(responses[d, ear], rate)
    # The pulse leads the group delay by about the same samples in every direction of a set, so
    # the median of the lead puts the pulse near `LEAD` and the group delay keeps the neighbors
    # lined up.
    onsets += np.median(np.argmax(np.abs(responses), axis=2) - onsets)
    for d in range(count):
        for ear in range(2):
            aligned[d, ear] = advance(responses[d, ear], onsets[d, ear] - LEAD)
    delays = onsets + delay
    delays -= delays.min()

    magnitude = np.abs(np.fft.rfft(aligned, axis=2))
    frequency = np.fft.rfftfreq(taps, 1.0 / rate)
    band = (frequency >= BAND[0]) & (frequency <= BAND[1])
    aligned /= magnitude[:, :, band].mean()
    return aligned, delays


def lowpass(rate):
    """A windowed sinc low pass at the cutoff the figures are read through, with odd taps."""
    taps = int(round(0.00265 * rate)) | 1
    n = np.arange(taps) - taps // 2
    kernel = np.sinc(2.0 * CUTOFF / rate * n) * np.hanning(taps + 2)[1:-1]
    return kernel / kernel.sum()


def figures(responses, rate, delay, azimuth, elevation):
    """The interaural time in microseconds and level in decibels at each probe direction.

    The time is the lag of the peak of the cross correlation of the two ears' responses, each
    low passed at 1.5 kHz, taken with the difference between the delays the file gives them, and is
    positive where the left ear hears later. The level is the energy of the left response against
    the right in decibels, positive where the left is louder. Both are read from the responses as
    the file has them, before the onsets are found and removed.
    """
    kernel = lowpass(rate)
    reach = int(0.0013 * rate)
    lines = []
    for az, el in PROBES:
        a, b = np.radians(azimuth - az), np.radians(elevation - el)
        cosine = np.sin(np.radians(elevation)) * np.sin(np.radians(el)) \
            + np.cos(np.radians(elevation)) * np.cos(np.radians(el)) * np.cos(a)
        d = int(np.argmax(cosine))
        left, right = (np.convolve(responses[d, ear], kernel) for ear in range(2))
        lags = np.arange(-reach, reach + 1)
        padded = np.concatenate([np.zeros(reach), right, np.zeros(reach)])
        correlation = np.array([np.dot(left, padded[reach + lag:reach + lag + len(left)]) for lag in lags])
        k = int(np.argmax(correlation))
        if 0 < k < len(lags) - 1:
            y0, y1, y2 = correlation[k - 1:k + 2]
            k = k + 0.5 * (y0 - y2) / (y0 - 2.0 * y1 + y2)
        lag = np.interp(k, np.arange(len(lags)), lags)
        itd = (delay[d, 0] - delay[d, 1] - lag) / rate * 1e6
        ild = 10.0 * np.log10((responses[d, 0] ** 2).sum() / (responses[d, 1] ** 2).sum())
        lines.append(f"{azimuth[d]:.4f} {elevation[d]:.4f} {itd:.2f} {ild:.2f}")
    return lines


def write(path, rate, azimuth, elevation, aligned, delays):
    """The flat file."""
    count, _, taps = aligned.shape
    scale = float(np.abs(aligned).max()) / 32767.0
    samples = np.round(aligned / scale).astype("<i2")
    with open(path, "wb") as out:
        out.write(MAGIC)
        out.write(struct.pack("<IIIIIf", VERSION, int(round(rate)), taps, count, LEAD, scale))
        out.write(np.stack([azimuth, elevation], axis=1).astype("<f4").tobytes())
        out.write(delays.astype("<f4").tobytes())
        out.write(samples.tobytes())


def notice(name, head, url, attributes, taps, rate, count):
    """The notice kept beside a head's file, with what the file's author says of the license."""
    info = SETS[name]
    return (
        f"{info['title']}, head {head}: {info['heads'][head]}\n\n"
        f"{info['terms']}\n\n"
        f"The flat file {head}.ahrf was written by scripts/hrtf.py from the SOFA file at\n"
        f"{url}\n"
        f"and is changed from it. The {count} responses of {taps} samples at {rate:.0f} Hz are\n"
        "advanced so that the onset of each lies at a fixed sample and the delay of each ear is\n"
        "stored apart, the responses are scaled by one number so that the mean magnitude from 200\n"
        "to 600 Hz is one, and the samples are stored as 16 bit integers. Nothing else is changed.\n\n"
        f"What the file says of itself. License: {attributes.get('License', 'none given')}\n"
        f"Organization: {attributes.get('Organization', 'none given')}\n"
    )


def build(name, head, out, cache):
    """Fetches a head and writes its files, and returns the seconds the conversion took."""
    path, url = source(name, head, cache)
    started = time.perf_counter()
    responses, rate, delay, azimuth, elevation, attributes = read(path)
    aligned, delays = convert(responses, rate, delay)
    folder = os.path.join(out, name)
    os.makedirs(folder, exist_ok=True)
    write(os.path.join(folder, f"{head}.ahrf"), rate, azimuth, elevation, aligned, delays)
    lines = figures(responses, rate, delay, azimuth, elevation)
    with open(os.path.join(folder, f"{head}.figures"), "w", encoding="utf-8", newline="\n") as f:
        f.write("# azimuth and elevation of the direction in degrees, interaural time in\n")
        f.write("# microseconds, positive where the left ear hears later, and interaural level in\n")
        f.write("# decibels, positive where the left ear is louder, read by scripts/hrtf.py from\n")
        f.write("# the responses of the SOFA file as it is.\n")
        f.write("\n".join(lines) + "\n")
    with open(os.path.join(folder, f"{head}.notice.txt"), "w", encoding="utf-8", newline="\n") as f:
        f.write(notice(name, head, url, attributes, responses.shape[2], rate, responses.shape[0]))
    info = SETS[name]
    if info["license"]:
        fetch(info["license"], os.path.join(folder, info["license_file"]))
    return time.perf_counter() - started, os.path.getsize(os.path.join(folder, f"{head}.ahrf"))


def main(argv):
    parser = argparse.ArgumentParser(prog="hrtf.py", description=__doc__.split("\n")[0])
    sub = parser.add_subparsers(dest="command", required=True)
    sub.add_parser("list")
    made = sub.add_parser("build")
    made.add_argument("--set", dest="name", choices=sorted(SETS))
    made.add_argument("heads", nargs="*")
    made.add_argument("--shipped", action="store_true")
    made.add_argument("--out", default=os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "data", "hrtf"))
    made.add_argument("--cache", default=os.path.join(tempfile.gettempdir(), "acoustics-hrtf"))
    args = parser.parse_args(argv)

    if args.command == "list":
        for name, info in SETS.items():
            print(f"{name}: {info['title']}")
            for head, what in info["heads"].items():
                print(f"  {head}{'*' if head in info['held'] else ' '} {what}")
        print("* is held by the repository")
        return

    if args.shipped:
        jobs = [(name, head) for name, info in SETS.items() for head in info["held"]]
    elif args.name:
        jobs = [(args.name, head) for head in (args.heads or SETS[args.name]["held"])]
    else:
        parser.error("give --shipped or --set")
    os.makedirs(args.cache, exist_ok=True)
    for name, head in jobs:
        if head not in SETS[name]["heads"]:
            parser.error(f"{name} has no head {head}")
        seconds, size = build(name, head, os.path.normpath(args.out), args.cache)
        print(f"{name}/{head}.ahrf {size} bytes, converted in {seconds:.1f} s")


if __name__ == "__main__":
    main(sys.argv[1:])
