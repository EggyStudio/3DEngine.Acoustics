# Acoustics devlog

What landed in Acoustics, by day and newest first, with the pictures taken on the way, the captures
the repository keeps under `.github/assets` and the pictures made while an item was built, kept
under `.github/assets/readings` as WebP files named by their day, each on the day its name says, and
the notes written beside them as Markdown files named the same way. A line under Done names the item
of .github/REVIEW.md or .github/REVIEW-ARCHIVE.md and the commit that closed it.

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
