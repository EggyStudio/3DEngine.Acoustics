# Acoustics devlog

What landed in Acoustics, by day and newest first, with the pictures taken on the way, the captures
the repository keeps under `.github/assets` and the pictures made while an item was built, kept
under `.github/assets/readings` as WebP files named by their day, each on the day its name says, and
the notes written beside them as Markdown files named the same way. A line under Done names the item
of .github/REVIEW.md or .github/REVIEW-ARCHIVE.md and the commit that closed it.

## 2026-12-02

![](.github/assets/readings/2026-12-02-item-11-rings.webp)
Three bars of 30 by 2 by 0.5 cm, one each of steel, glass and fir, with the loss factors of
Materials' published table, 7.7e-5, 1.1e-3 and 8e-3, struck at 0.3 of their length and read at 0.7,
each bending mode a stem of its velocity at the pickup per newton second on the first three charts,
and the seconds each mode takes to fall 60 dB on the fourth, fir ringing about a hundredth as long
as steel.

![](.github/assets/readings/2026-12-02-item-12-contact.webp)
A steel ball of 1 cm radius meeting a plate of glass, oak and granite, the force over time and its
spectrum at 1 m/s on the first two charts, the contact time against the speed from 0.1 to 10 m/s
with the closed form on it on the third, and on the fourth the duration, peak force, impulse and
approach of the nine contacts at 0.5, 1 and 2 m/s, oak lasting about 1.8 times as long as glass and
the impulse the same for all three.

![](.github/assets/readings/2026-12-02-item-13-made.webp)
A steel ball of 1 cm dropped at 1 m/s with a restitution of 0.8 on an oak board of 0.30 by 0.20 by
0.01 m, the six bounces the source writes as the peak of each millisecond on the first chart and the
same through a path of 20 ms and a gain of 0.5 on the second, the spectrum of white noise and of two
bands of it on the third, 2 to 8 kHz noise from the left in the two ears of the KU100 on the fourth,
the worst difference of one second filled in blocks of 7, 480, 4800 and 48000 samples in the first
table and the times and speeds of the six impacts in the second.

![](.github/assets/readings/2026-12-02-item-14-rub.webp)
A load of 10 N rubbing a steel bar of 0.40 by 0.03 by 0.01 m ground and lapped and an oak board of
0.30 by 0.20 by 0.01 m sanded, the spectrum of the noise at 0.1 and 1 m/s on the first three charts,
and in the table the level of each at the two speeds and the decibels it rises by for a tenfold of
the speed, 17 in all three against the 12 to 22 and the 14 to 19 the two measurements print.

Commits that day

- `5244280` The wall ring tests pass their expected values first, which the strict build of the
  tests asks for.
- `6937700` The acoustic surface carries the modulus and the bounce of its material, and a struck
  body rings through a wall held back by the wall's own reduction index at each mode.
- `90543c8` Rubbing gives the force that sliding and rolling put into a ringing body from the
  friction, the load, a stated roughness and the speed, by the printed law of the sound level.
- `246d1af` A source that makes its own samples from the rings of struck bodies and from filtered
  noise fills the mono block the renderer takes, the same in any split of its blocks.
- `55348bd` The sound of two bodies in contact is set by the Hertz contact time from their moduli,
  their densities and the speed, which scales and shapes the rings of both, with a sheet of a steel
  ball on glass, wood and stone at three speeds.
- `8908392` The modal frequencies, strengths and decays of a struck bar or plate come from its
  density, its stiffness, its size and a table of loss factors with its sources, with a sheet of
  steel, glass and wood rung.
- `077ca43` The renderer places each path and the tail for the two ears from a measured head, SADIE
  II, MIT KEMAR or HUTUBS, chosen by name with the Neumann KU100 as the default.

## 2026-11-30

![](.github/assets/readings/2026-11-30-item-7-impulse.webp)
The impulse response of a plaster box room as the renderer gives it at 48000 samples a second, an
impulse sent from 5.7 meters, the first 300 ms from 5 ms before the direct sound above and the
energy of every 20 ms below, falling about 49 dB a second, which is 60 dB in 1.2 seconds.

Commits that day

- `54a5203` The free cells are anchored to the world in shared chunks, so the cells one search reads
  serve the next source and place and give the same paths.
- `af8884e` The tightening keeps the vertex it adds where it was lifted while its neighbors are
  polished, which lifts two grazed corners together.
- `2a8d658` The polish moves two neighboring vertices together, so a pair at an edge comes down the
  edge to the taut path.
- `d68493c` The polish of a vertex steps along its two legs as well as in the compass directions and
  the release repeats its sweeps until none drops a vertex, which brings a vertex left a quarter
  meter from a surface in to the surface that holds it.
- `74f24c2` The path finder passes over a polish step that cannot shorten the legs before casting a
  ray and remembers the legs the tightening has tried, so the paths are the same and cost fewer
  rays. Claude-Session: https://claude.ai/code/session_01MawZooZHc7GhfLTbqXcryT
- `6d6642b` An end shut in by walls gives no path at once, found by flooding the two ends over the
  cells the search steps between, and a path round an edge is kept while the source and the listener
  together move less than a cell.
- `6f6b561` Every leg of a diffracted path is clear of surfaces, since the coarse steps are traced
  along their length and a path with a blocked leg is given up.
- `cf0f424` The path finder drops a vertex no surface holds or lets it fall to the corner the path
  bends round, so every vertex of a taut path lies within four clearances of a surface.
- `74db722` The speakers are a layout of stereo, a ring or a sphere that pans a sound by its
  direction with its power kept, and the listener turns the host's axes into its own.
- `0880a72` The renderer plays a source through each path with gliding delays and band filters, adds
  a feedback delay network tail that follows the room, and the room is traced in sixteen slices.
- `4b88fba` The world is retraced on ticks with a ray budget a frame, sources taking turns by
  loudness and movement, echoes reused within 5 cm and 2 degrees, and the room on a tick in sixteen.
- `82e4cc7` The module traces the room's decay time, level, volume, area, mean free path and
  openness from 512 rays and gives each source a send to the room's tail.
- `90ec640` The module finds the echoes of the first and second order that a source has off the
  planes a fan of rays from the listener meets, each charged by the absorption and scattering of its
  bounces.
- `698f64b` Add the diffracted path, found through the field or by rays and charged by the Kirchhoff
  half-plane integral.
- `339347b` The module follows a sound from a source to a listener through the world as a direct or
  transmitted path with spreading, air and wall loss, on the shapes the design asked for and the
  Materials band values.
- `9fb1388` The module gains its solution, its library and its xunit tests, built with warnings as
  errors and run on Linux, Windows and macOS by the build workflow.
- `4382528` The repository gains its documents, its ignore and attribute files and the Tools module
  as a submodule, so a contributor finds the module's rules and an engine its way of taking it.
