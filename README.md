[Devlog](https://github.com/EggyStudio/3DEngine.Acoustics/blob/main/DEVLOG.md) [Cheatsheet](https://github.com/EggyStudio/3DEngine.Acoustics/blob/main/CHEATSHEET.md)

# Acoustics

![The impulse response of a room, its first echoes and the fall of its tail](.github/assets/readings/2026-11-30-item-7-impulse.webp)

The impulse response of a plaster room as the renderer gives it, the direct sound, the first echoes and a tail that falls by 60 dB in 1.2 seconds.

Acoustics is a library an engine takes as a git submodule, for the sound of a three-dimensional
world as numbers and samples. It answers how a sound reaches a listener through a world that
changes, blocked by a wall, muffled through it, bent round a corner and carried on by the room. It
references no engine, and an engine binds it by giving it the world and playing what it returns.

## What it holds

The way a sound travels from a source to the listener, in parts that this table lists as each
lands.

| Type | Gives |
|---|---|
| `IAcousticWorld`, `IAcousticField` and `AcousticHit` | What the module asks of a host, a call that answers where a ray first meets a surface, or a field of signed distances, and the hit with its distance, point, normal facing against the ray, surface id and whether the ray began inside a solid |
| `Listener` and `SoundSource` | Where the sound is heard from and where it comes from, with velocities for a Doppler shift, the host's own axes and the listener's handedness |
| `AcousticSurface` and `AcousticSurfaces` | What each surface id does to sound, a wall's loss by band at the thickness it was measured at and scaled by 6 dB for a doubling, or by the mass law from its density where there is no measurement |
| `Air` | The speed of sound and the absorption by octave band of ISO 9613-1 at a temperature, humidity and pressure, held to a printed table in the tests |
| `FieldCaster` | A field of distances sphere traced into a world that answers a ray |
| `Propagation` | `Update`, which gives each source a `PathSet` with its direct path, or its transmitted path where walls lie between, a diffracted path round them and the echoes of the first and second order that the walls give back, and the room's `Room`, traced from `RoomRays` rays and given to each source as a `Send`, with the updates spread over ticks by `TickFrames`, `RayBudget`, `RoomTicks`, `EchoMove` and `EchoTurn`, and the rays each part spent in `Cost`, an `UpdateCost` |
| `Diffraction` | The decibels an edge holds back at a Fresnel number, the Kirchhoff half-plane integral worked in code |
| `PathSet`, `AcousticPath`, `PathKind` and `Room` | What comes back, each path's length, delay, gain by band, direction of arrival and a key that is the same across updates, the occlusion of the direct line, and the tail of the room |
| `Renderer` | The samples a host without a mixer plays, which reads each source's block through each path's delay, glided so a moving path shifts in pitch, and through the path's gains by band, with the tail of the room added as a feedback delay network of eight lines whose decay follows the room's |
| `HrtfSet` | A measured head, read from the module's flat file by set and head name, which gives for any direction the response of each ear and the delay between them, mixed from the three measurements that surround it, so that a `Renderer` given it as its `Head` renders for the ears in `Render(int, ReadOnlySpan<float>, Span<float>, Span<float>)` and `RenderTail(Span<float>, Span<float>)` |
| `SpeakerLayout` | Where a host's speakers stand round the listener, a pair for stereo, a ring or a sphere, and the gain each takes of a sound from a direction, by constant-power pan, by vector-based amplitude panning over a ring's pair or a sphere's triangle, with the power kept whatever the direction |
| `ModalBody`, `Mode`, `LossFactors` and `LossFactorRow` | The ring of a struck bar or plate, whose modal frequencies, strengths and decays come from its density, its Young's modulus, its size and a loss factor, with a table of loss factors that gives each row's figure and its source and a default for a material without a row, and `Add(Span<float>, long, int, float)` to write the ring into a block of samples |
| `Contact`, `ContactBody`, `ContactPulse` and `Impact` | The contact of two bodies by Hertz's theory, from the two moduli, the densities, the radius of the ball and the normal speed, which gives the time the contact lasts, its peak force, its impulse and its spectrum, and `ModalBody.Struck(ContactPulse)` to ring a body with it, and the impacts of a bouncing ball |
| `MadeSource` | A source that makes its own block of samples with no recording, the rings of struck bodies from `Strike` and noise from `SetNoise` shaped by a high-pass and a low-pass, and the rubbing of `SetRub`, into the mono block `Render(int, ReadOnlySpan<float>, Span<float>)` takes, with a clock that `Fill` and `Skip` move so that any split of the blocks gives the same samples |
| `Rubbing` | The force density that sliding or rolling puts into a body from the friction, the load, a stated roughness per class of surface and the speed, by the law of the level that two published measurements fit, which `MadeSource.SetRub(ModalBody, float)` takes to excite the body's rings |

The module takes the Materials module as a git submodule, `modules/Materials`, for the type of a
number by octave band and the published figures of walls.

## Heads

A `Renderer` given a `HrtfSet` as its `Head` renders for the ears. Each path and each of the
tail's lines is placed from the direction it arrives at, relative to the listener's axes. The
strongest 16 paths each have a filter of their own for each ear, with the interaural delay put
back as a fractional delay, and the rest are carried with the tail on a fixed bed of twelve
virtual speakers whose responses are baked from the head. A path closer than about 1.4 ms, 0.49 m
of path, is heard late, since the responses begin that long into their samples so that the
low-frequency swell before each pulse is kept.

A head is named by its set and its head, as in `sadie2/d1`, and `HrtfSet.Open` takes the name, the
sample rate the host plays at and the folder of the files, which is `data/hrtf` beside the library
where the project copies it. The default is `sadie2/d1`, the Neumann KU100 of SADIE II. The files
are written by `scripts/hrtf.py` from the published SOFA files, each with the license of its set
beside it and a note of the conversion.

| Set | Licensed under | The repository holds | `scripts/hrtf.py` fetches |
|---|---|---|---|
| SADIE II, University of York | Apache 2.0 | `d1`, the Neumann KU100, and `d2`, the KEMAR | `h3` to `h20`, the human subjects |
| MIT KEMAR | Free with attribution | `normal` and `large`, the two pinnae | |
| HUTUBS, TU Berlin | CC BY 4.0 | `pp96`, the FABIAN head and torso simulator | `pp1` to `pp95` |

HUTUBS is never held in the repository in full. To write a head that it does not hold, run
`python3 -I scripts/hrtf.py build --set sadie2 h3`, with `list` to see the heads of each set. The
script needs numpy, and either h5py or pyfive to read the files.

## The ring of a struck body

`ModalBody.Bar` and `ModalBody.Plate` give the modes of a bar, bending or lengthwise, or of a
hinged rectangular plate. Each `Mode` holds a frequency, the strength at the pickup per newton
second of an impulse where the strike and the pickup stand, and a decay in nepers a second, and
`ModalBody.Add` writes the sum into a block from the absolute sample, so that the blocks of one ring
join without a seam. The frequencies follow the closed-form formulas and are held to the speed of
sound in steel, glass and wood. A decay is the loss factor of the material alone, pi times the loss
factor times the frequency, so a body held in a hand, hung from a thread or joined to another
rings shorter than it gives.

`LossFactors` is the module's own table until the Materials module holds a loss factor. Each row
names a source that was read and keeps the figure as the source prints it, a range or one figure.
The metals, the glass, the concrete and the brick are read from the tables of Tom Irvine's
tutorial "Damping Properties of Materials", which copies Cremer and Heckl's Structure-Borne Sound,
and the wood from the abstract of Bremaud et al. 2012. A material without a row, stone among them,
takes `LossFactors.Default`, 0.005, a figure the module chooses and no source prints.

![Three bars rung](.github/assets/readings/2026-12-02-item-11-rings.webp)

## The contact of two bodies

`Contact.Hertz` takes two `ContactBody` values, a flat of a modulus and a Poisson's ratio or a ball
of a density, a modulus, a Poisson's ratio and a radius, and the speed at which they meet along
the normal. It gives a `ContactPulse`, the time the bodies stay together, 2.9432 times the
compression over the speed, the peak force, the impulse and the spectrum of the force. The
duration follows the speed to the power of minus one fifth, so a faster strike is shorter and
rings the high modes more. A ball that loses energy to the contact, a restitution
under 1, has an impulse of (1 + e) times its mass times its speed and the same pulse shape scaled
by half of (1 + e). Each body is struck with the same pulse, since the force is the same on both, so
`ModalBody.Struck(ContactPulse)` gives each its ring, and `Contact.Bounces` gives the impacts of a
ball falling again and again at the speed of e times the one before.

An `AcousticSurface` made from Materials carries the material's modulus and bounce, so
`AcousticSurface.Flat` gives the flat of a contact and `AcousticSurface.Falls` the impacts of a ball
that keeps the bounce of its speed at each. A struck wall is heard from its far side with
`ModalBody.Through`, which holds each mode back by the wall's reduction index at the mode's
frequency, read in a straight line of decibels over the logarithm of the frequency between the band
centers, and by 6 dB more for a wall twice as thick. Materials gives no Poisson's ratio, so a host
passes it to `Flat`.

The mass of a flat is taken as infinite, which is a plate far heavier than the ball, and the delay
of half the contact between the force's center and the ring's start is not applied.

## A source made with no recording

`MadeSource` fills the mono block that the renderer takes, with nothing recorded behind it. A
`Strike` begins the ring of a `ModalBody` at a moment from the source's clock, the body as
`ModalBody.Struck` leaves it for a contact, and the ring is added to each block from its own start
until every audible mode has fallen below one millionth, 120 decibels, when it is dropped.
`Contact.Bounces` gives the moments of a ball that falls again and again, and a host strikes the
board once for each.
`SetNoise` gives white noise through a second-order Butterworth high-pass at its low edge and
low-pass at its high edge, whose level moves over 10 ms when it changes.

The noise of a sample is a hash of the sample's number, and the filters run in order, so a second
filled in one block or in 7000 gives the same samples to the rounding of a float, and a host that
leaves a source unrendered calls `Skip` so the clock keeps to the world's. The unit is the surface
speed in meters a second at the pickup, and the host scales the block before it renders.

![A ball bouncing on an oak board, and noise](.github/assets/readings/2026-12-02-item-13-made.webp)

An oak board struck by a steel ball of 1 cm dropped at 1 m/s, the bounces as the source writes them and through a path of 20 ms and a gain of 0.5, the noise in two bands and in the two ears, and the independence of the blocks.

## Rubbing, sliding and rolling

`Rubbing.ForceDensity` gives the spectral density of a white force from the friction coefficient, the
load in newtons, the roughness Ra in meters and the sliding speed. It follows the law of the level
that Yokoi and Nakai (1982) and Ben Abdelounis and others (2010) fit to measured sliding noise,
20 log10 of the roughness to the power m times the speed to the power n, with m of 1 and n of 0.85
inside both of their printed ranges, so the noise rises by 17 decibels for each tenfold of the speed
and by 20 for each tenfold of the roughness. `MadeSource.SetRub` hands that density to a
`ModalBody`, whose every mode below the Nyquist frequency answers the force as a two-pole
resonator, so the noise carries the body's own pitches. The level moves over 10 ms when it changes,
and a density of zero lets the rings fall until they are inaudible and then drops them.

The roughness classes are ground steel at 0.4 micrometers and lapped steel at 0.1, from KEYENCE's
chart of surface finish, and sanded wood at 1.97, which Cao and others measured on birch and not
oak. The kinetic frictions are the Engineering ToolBox's. Three things are the module's own and no
source read prints them: how loud the noise is against the unit of the block, the friction force
as the measure of how hard the rubbing is, and the white spectrum. A faster rubbing meeting a given
wavelength of the roughness at a higher frequency is not modeled. Only the ratios between sounds are
read against the published law, since no published spectrum by speed was read.

![Three pairs of surfaces rubbing at two speeds](.github/assets/readings/2026-12-02-item-14-rub.webp)

A load of 10 N rubbing ground steel, lapped steel and sanded oak at 0.1 and 1 m/s, the spectrum of each, and the decibels each rises by for a tenfold of the speed against the two printed ranges.

## Taking it into an engine

An engine adds the repository as a git submodule under `modules/` and references its project, here
from a project one folder below the engine's root.

```bash
git submodule add https://github.com/EggyStudio/3DEngine.Acoustics.git modules/Acoustics
```

```xml
<ProjectReference Include="..\modules\Acoustics\Acoustics\Acoustics.csproj" />
```

The project builds the assembly `3DEngine.Acoustics`, whose types are in the namespace `Acoustics`.
The package is not published, so the submodule is the one way to take the module.

A clone of the engine fetches the module with `git clone --recurse-submodules`, or with
`git submodule update --init` in a clone made without it, and a workflow checks it out with
`submodules: true` on `actions/checkout`. A change the engine uses is committed and pushed here
before the engine's commit that moves its pointer, so the engine's history never names a commit
this repository does not have.

## What a host gives and takes

The module plays nothing and keeps no thread. A host gives it the world as a field of distances or
a call that answers a ray, the listener, the sources and the contacts, and takes back gains,
delays, filters and blocks of samples for its own playback. What the module needs of the host is an
interface it declares, which the host implements where it binds the module.

## Building and testing

The tests take the checks every module keeps from the Tools module, a git submodule under
`modules/Tools`, so a clone fetches it with `git clone --recurse-submodules`, or with
`git submodule update --init` in a clone made without it. With the .NET 10 SDK:

```bash
dotnet build Acoustics.slnx -warnaserror
dotnet test Acoustics.Tests
```

The tests need no window and no GPU. The build workflow builds with warnings failing the build and
runs the tests on Linux, Windows and macOS on every push.

## License

The Mozilla Public License 2.0, in [LICENSE](LICENSE).
