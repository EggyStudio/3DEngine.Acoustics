# Review

The repository holds its license alone. No run yet, the workflow coming with item 2.

## Now

The module is the sound of a three-dimensional world as numbers and samples, for any host. It
answers how a sound reaches a listener through a world that changes, blocked by a wall, muffled
through it, bent round a corner and carried on by the room, it gives each material the numbers of
how it takes and passes sound and how it sounds when struck or rubbed, it makes the sounds of bodies
meeting from a contact's speeds and the two materials with no recording, and it makes sources from
their state, an engine from its turns and load, a shot with its tail shaped by the room, wind, rain
and thunder from the weather. It plays nothing. A host gives it the world as a field of distances or
a call that answers a ray, the listener, the sources and the contacts, and takes back gains, delays,
filters and blocks of samples for its own playback. Inside the module no engine is named or
targeted. The order is the other modules', the documents, the skeleton, the design, then the code a
part at a time, the way a sound travels first.

1. **The documents, one commit.** AGENTS.md, README.md with the link row first (`[Devlog]` and
    `[Cheatsheet]` to this repository's files, a blank line, then `# Acoustics`),
    `.github/STYLE.md`, `COMMITS.md` and `CODE_OF_CONDUCT.md`, `.gitignore` with `/.github/dump/` in
    it and `.gitattributes`, each as Materials and Diagnostics have them with the module's name in
    place. DEVLOG.md and CHEATSHEET.md begin here, the cheatsheet listing nothing the module does
    not have yet. The Tools module comes as a submodule at `modules/Tools` for the scripts every
    module keeps.

2. **The skeleton, one commit after item 1.** `Acoustics.slnx`, `Acoustics/Acoustics.csproj` with
    the assembly and package id `3DEngine.Acoustics` and the namespace `Acoustics`,
    `Acoustics.Tests` on xunit, the build with warnings as errors, and the workflow that builds and
    tests on the three systems, as the other modules have it. The package is never published.

3. **The design, as the first Reply, written beside items 1 and 2, with no code of the module before
    it is reviewed.** The Reply lays out the surface for the way a sound travels, what a host gives
    and what it takes back, with the shapes as code blocks. It covers the direct path with its
    blocking and its passing through a wall by the wall's material and thickness, the bending round
    an edge, the early echoes and the room's tail from the room's size and its surfaces, how each
    changes as the world changes and at what cost a source, and how the answer is kept free of
    clicks as it changes. It names what it takes from the Materials module, absorption and passing
    by band beside the physical numbers of friction, bounce, density and hardness that module gains,
    and the one record of a contact both hosts can fill, the two materials, the speeds of impact,
    sliding and rolling, the force and the place. It says how a result is checked with no ear, by
    known rooms' decay times, a wall's measured loss, energy kept, and spectra and waveforms as
    pictures on white ground, and what remains for a listener's ear to judge. Sounds of contact,
    made sources and weather are named with their order and left for later items.

4. **The surface and the direct path, one commit after Materials' item 5 lands.** The shapes of the
    design Reply as code, the world and field interfaces, the hit, the listener, the source, the
    surface and its table, the path, the path set and the room, `BandValues` taken from Materials at
    `modules/Materials` pinned to the commit that gives it, `Air` from ISO 9613-1 with the speed of
    sound and the absorption by band at a temperature, humidity and pressure, `FieldCaster` sphere
    tracing a field to a cast, and `Propagation.Update` giving each source its direct or transmitted
    path, the spreading, the air and each wall crossed by its reduction index scaled to the ray's
    thickness or by the mass law from its density. Tests hold the air's table against the standard's
    figures, the five walls' loss within 5 dB a band and 6 dB more for a doubled thickness, the
    thickness read from a closed solid against a single face, and a test host with a box of six
    quads and no engine. Done at 339347b on 2026-11-30, pushed at 18:46, 54 tests; Materials pinned
    at 8657bed, the air formulas held to the measured 1967 table within a band of 0.65 to 1.35 whose
    origin the Reply gives, two walls within 5 dB a band and three dropped for want of a free table.

5. **The bending round an edge, one commit.** The diffracted path as the Reply has it, the coarse
    path across the field's free cells pulled taut with rays, the vertices offset by a clearance,
    the loss by the Fresnel number through the Kurze and Anderson form, the Reply's attribution
    corrected from Maekawa to it, and the arrival at the last vertex; the fallback from rays alone
    where no field is given, one edge. Tests hold the loss against the half-plane integral within 1
    dB for N from 0.2 under to 10, the arrival at the edge, a source round one corner and round two,
    and the path's key stable as the listener moves. Done at 698f64b on 2026-11-30, pushed at 18:57,
    65 tests; the loss is the half-plane integral held to 1 dB of the test's own reference and the
    closed form held 2 to 3.5 dB under it, the attribution corrected. One reading left open under
    this item, for its own commit after item 8: for some listener places the path keeps a loose
    extra vertex away from any surface, which costs no length and keeps the key, and the path finder
    should drop a vertex that no surface holds. The loose vertex is closed in cf0f424, pushed at
    21:06, 134 tests, the finder dropping a vertex no surface holds or letting it fall to the corner
    within three clearances, a scan holding every vertex to four clearances where before the worst
    stood 1.07 m off the slab and 1.35 m off the two walls. The scan found a second fault, item 9.

6. **The early echoes and the tail, two commits.** First the echoes, the listener's shared fan, the
    image-source mirroring to the second order, each bounce charged by its absorption and its
    scattering share sent to the room, paths within 0.3 ms merged, with the test listing Allen and
    Berkley's six and twelve images for a box exactly. Second the room, 512 rays followed to 60 dB
    down or two seconds, Schroeder's backward integration and the slope from 5 to 25 dB below the
    start, the mean free path, the volume and area from it, the openness, and the send per source,
    with the test against Eyring and Sabine within 10 percent a band for a small room, a hall and a
    corridor and the energy's bound in every band. The first commit is 90ec640 on 2026-11-30, 73
    tests; the box's second order is 18 images and not twelve, 12 off perpendicular pairs and 6 off
    opposite pairs, the item's count corrected by the test, which lists all 24 from the published
    formula to 1 mm; each bounce charged by the square root of the kept share of both absorption and
    scattering, the scattered share held for the room's send; a plane too small to take a fan ray
    gives no echo, a stated limit. The second commit is 82e4cc7, amended before the push on two
    rulings, the send not clamped by the direct gain since that gain is a normalization to one meter
    and not a share of the emitted energy, and the rays followed to 30 dB down, ten seconds or 5,000
    bounces so a cathedral reads its own time; 90 tests, the energy balance within 0.1 percent a
    ray, the traced decay over Eyring with the air added from 0.957 to 1.082 by band over a small
    room, a hall, a corridor and a cathedral at scattering 0.5, specular boxes up to 12 percent off
    as the Reply explains, the trace 61 to 188 ms an update until item 7's ticks. Done.

7. **The ticks and the renderer, two commits.** First the ticks, the budget of rays a frame, the
    sources taking turns by loudness and movement, a source's echoes reused within 5 cm and 2
    degrees, the room on a tick in sixteen, and the benchmark giving each part's rays and its time
    on the machine as a line in the Reply. Second the renderer for a host without a mixer, each path
    a delay line under its key gliding at the closing speed with Hermite interpolation, 20 ms fades,
    gains interpolated in decibels with the filter redesigned every 64 samples, the eight-line
    feedback delay network with its Householder matrix and per-band decay filters, the crossfade to
    a second network past a quarter of volume, and the key's rule for a swapped plane; with the
    click test, a swept source, a listener walking out and a wall appearing, rendered and bounded by
    the unchanged sound's own step, and the first impulse response picture as the README's capture.
    Done on 2026-11-30, 4b88fba the ticks (pushed 19:24, 106 tests, 32 still sources at 0.24 ms an
    update) and 0880a72 the renderer (pushed 19:53, 122 tests), the room traced in sixteen slices so
    the slowest tick pays 3.8 to 10.7 ms against 56 to 76 ms whole and the decay lags a room change
    by up to sixteen ticks, the click tests with their margins, the band filter's overshoot between
    bands the largest departure in the Reply, and the first impulse response as the README's
    capture, the direct sound, the echoes and a tail falling 80 dB over 1.6 s.

8. **The spatializing, two commits.** First the speakers, the layout, vector-based amplitude panning
    over a ring's pair and a sphere's triangle and the constant-power stereo pan, with the test that
    a source swept round a ring keeps its power within 0.1 dB. Second the ears, the flat file of
    directions and responses the script under `scripts/` writes from a SOFA file, the three
    directions about a path mixed with the delay removed and the interaural delay put back as a
    fractional delay, the strongest 16 paths with a filter of their own and the rest with the tail
    over the fixed bed of twelve, the test of interaural time and level against the set's own
    figures, and the set itself only once the choice of set is made above this review and its
    license read and kept beside the file. The first commit is 74db722 on 2026-11-30, pushed at
    19:58, 133 tests, the layouts of stereo, a ring and a sphere with the sweep's power within 0.1
    dB on six rings, a sphere's hole under the layout keeping power but not continuous at its edge
    as the Reply says. The second commit, the ears, is held on the choice of set above this review
    and nothing of it is written.

    The choice of set is made, Decision 5 of 2026-12-02: all three measured sets ship, SADIE II, MIT
    KEMAR and HUTUBS, each converted by the script with its license beside it, the game choosing by
    name and SADIE II's first dummy head, the Neumann KU100, the default. The second commit reads
    each set's interaural time and level against the set's own figures, states each flat file's size
    and the time the script takes, and keeps the files under the module's data folder named by set
    and head.

9. **A diffracted path never crosses a surface, one commit.** Found on 2026-11-30 by item 5's scan.
    With two thin offset walls, 409 of 1,165 scanned listener places give a path with a leg that
    crosses a wall, the same before cf0f424, so the scan reads only paths whose legs are all clear.
    A path whose leg is blocked is no path; the finder either bends it round the wall it crosses,
    adding the vertex the coarse path through the field missed, or gives the transmitted path alone
    where no bend exists within the reach. The commit reads why the taut pull crosses a thin wall
    the field holds (a cell coarser than the wall, or a pull that tests the ray's ends and not its
    length), mends that cause, and the scan holds every leg of every path clear at all 1,165 places
    and on the slab and the box, with the count of places that fall to the transmitted path alone in
    the Reply and the cost of the finder before and after. Done at 6f6b561 on 2026-11-30, pushed at
    21:33, 135 tests. The coarse step was tested at its middle only, so a 0.02 m wall off the middle
    went unseen; each step is traced along its length, a path with a blocked leg gives none, and a
    vertex is inserted where a leg grazes a surface. The scan holds every leg clear at 1,166 two-
    wall places, 1,274 slab places and 486 round a box, the transmitted path alone covering 2, 7 and
    0 of them. One reading left open for the cost, read before item 8's ears. The scans' serial time
    of 102.6 s over the walls, 27.2 s over the slab and 20.2 s in the closed room is 16 to 88 ms a
    diffracted path, where item 7's budget counts rays and a tick has under 70 ms for everything;
    the benchmark line gains the finder's time a path by scene, split between the coarse search over
    the field's cells and the taut pull's rays, and its movement with the cell size at two sizes,
    read before any change. Read the same night at cell 0.25, ms a path, the coarse search and the
    rest (the pull, the passes, the polish, the tightening and the settling), two walls 44.6 and
    34.2 with 11,779 rays, the slab 8.1 and 15.3 with 9,679, the box 1.5 and 13.4 with 4,620, the
    closed room 52.5 for no path. The cell moves the coarse search alone, 2.5 to 3 times down at 0.5
    and 10 to 13 times at 1, the rest standing at 34 to 37 ms on the walls; cell 1 loses 11 of 292
    wall places and 8 of 319 slab places to the transmitted path. The finder is the module's cost
    lever, at 36 to 92 fans of rays a path, and item 10 takes it.

10. **The finder's cost, two commits, each changing no path.** From item 9's reading. First the
    closed room's 52 ms for no path goes. Before the coarse search, a bounded flood over the field's
    free cells from the source tells whether the listener's cell is reached at all, within a reach
    the budget names, and a room that is closed gives the transmitted path alone in under a
    millisecond; a source that moved less than a cell keeps its last answer. Second the rest's 34 ms
    on the walls, 36 to 92 fans of rays a path, comes down by pulling taut with rays only along the
    steps the coarse path bent and not every step, the passes bounded by a count the Reply
    justifies, and the polish and settling run once; the scan of item 9 holds every path at the same
    vertices within a clearance and every leg clear before and after, so the cuts change no path,
    and the benchmark line gives the time a path by scene before and after. The cell stays 0.25. The
    first commit is 6d6642b on 2026-11-30, pushed at 22:07, amended once before the push for a word
    in its sentence. The closed room reads 12.2 ms a place against 48.1, not under a millisecond,
    since a 4 m room holds about 3,400 cells and the flood reads the field once a cell; the free
    cells' occupancy is built once a tick and shared among the sources in the second commit. All
    3,269 scanned vertices are identical before and after. The second commit is 74f24c2, pushed at
    22:25, the polish and tightening casting a third of the rays, every scanned vertex identical; ms
    a place over the three states, two walls 79.5, 84.1 and 66.1, the slab 24.7, 22.7 and 14.6, the
    box 14.0, 16.2 and 5.3, the closed room 48.1, 12.2 and 10.2, the walls' rays from 11,767 to
    3,876 and the 66 ms left mostly the coarse search. Its message carries a trailer of two lines
    past the form, pushed before the check's verdict was read and left as pushed. A third commit is
    approved, the lattice anchored to the world with the free cells' occupancy built once and
    shared, its drift measured as every path's length within a clearance, the count of places whose
    vertices changed with the largest movement, and a walking source's keys kept against flipped
    under both lattices. Before the lattice, d68493c mends the polish, which stalled on a grazed leg
    since every compass step that shortened the path turned the leg into the edge, so its steps
    include the two legs, and the release sweeps until none drops a vertex after the scan found a
    free vertex passed once; the farthest vertex reads 0.150, 0.121 and 0.105 on the walls, slab and
    box against 0.150, 0.150 and 0.187, no bound relaxed. The lattice is measured on top of it by
    the length rule, a path shorter or equal within a clearance and any longer one a fault listed
    with its cause. Then 2a8d658, found by tracing the places the lattice made longer, a fault in
    the old lattice as well, two vertices 0.1 m apart at an edge sitting high where no single step
    pays, the polish stopping 0.9 m above the taut path; the polish moves two neighbors together by
    one step. Against d68493c no place is longer, 90 wall places and 15 slab places are shorter by
    over 0.05 m, the farthest vertex 0.150, 0.134 and 0.105 against a bound of 0.2, the walls
    casting 4,213 rays a place against 3,854, the walk flipping no key. The lattice then lengthened
    30 slab places by 0.05 m, which is not the lattice's: two legs each graze a top corner at the
    edge of the penalty zone with a vertex hovering 0.12 m above the slab, and the tightening that
    adds a vertex at a graze polished the added one back along the leg toward the other corner, so
    the trial came out 0.002 shorter against a margin of 0.001 and was dropped. The added vertex
    stays where it was lifted while its neighbors are polished, from af8884e on. Against 2a8d658 on
    the old lattice no place is longer by over 0.05 m, the slab's worst reading +0.049, the walls'
    +0.028 and the box's +0.006, the mean change +0.003, +0.010 and +0.003 m, so the paths are a
    little longer on the whole and none by a clearance; the farthest vertex reads 0.119, 0.132 and
    0.074, and the walls cast 3,497 rays a place against 4,213, the walk flipping no key. The third
    commit is the lattice, af8884e being the tightening before it. Against af8884e's old lattice,
    over 486 box, 1,274 slab and 1,166 wall places, no slab or wall place is longer by over 0.05 m,
    the worst reading +0.012 and +0.028 m, the mean change +0.0004 and +0.0005 m, and every place
    the old one gave none for gives a path, 6 slab and 2 wall. On the box 5 places are shorter by
    over 0.05 m and 2 are longer, 0.066 m each, the places (4, 1, -1.5) and (4, -1.5, 1), a fault
    listed with its cause: the coarse path over the lattice's cells takes the horizontal edge of the
    box where the old one took the vertical edge, two routes within 0.07 m of each other, and the
    polish keeps the edge it is given since moving to the other is a change of route and no step of
    a vertex. The farthest vertex reads 0.150, 0.145 and 0.069 on the walls, slab and box against a
    bound of 0.2, and the walk of a source along each axis of each scene flips no key, its length
    changing by no more than 0.25 m a step. The walls cast 4,006 rays a place, the slab 1,224 and
    the box 828, against 3,497, 1,300 and 828. A test holds that a store shared among the places
    reads the field less than half as often as a search that has none, with the same paths. The ms a
    place were taken under a load that moved the closed room's from 6.0 to 18.8 between runs, so
    they are not given. Then af8884e, the tightening keeping its added vertex where it was lifted
    while its neighbors are polished, found by tracing the lattice's longer slab places, after which
    no place is longer by over 0.05 m against 2a8d658. The third commit is 54a5203, pushed at 23:25
    with it, the free cells anchored to the world in chunks shared across sources and places;
    against af8884e no slab or wall place is longer (worst 0.012 and 0.028 m), 6 slab and 2 wall
    places gain a path, the farthest vertex reads 0.150, 0.145 and 0.069 against 0.2, the walk flips
    no key, and two box places are 0.066 m longer where the coarse path takes the horizontal edge
    for the vertical, two routes within 0.07 m the polish cannot switch, listed as the one fault;
    143 tests. Accepted on the length rule with that fault listed. The benchmark line gives the time
    a path by scene for the three states and the store's cold and warm cost, taken under a load that
    was not quiet, the walls from 82.7 to 79.9 to 60.4 ms alone and 40.4 shared, the slab 16.6,
    15.5, 13.4 and 9.1, the box 7.6, 6.7, 6.3 and 5.8, the closed room unchanged by paths as the
    control. Done. Done at 943052e on 2026-12-01, pushed at 00:20 after one amend for an item's
    number in its sentence, 143 tests. Processor ms a place over 2a8d658, af8884e, 54a5203 alone and
    shared, the walls 82.7, 79.9, 60.4 and 40.4, the slab 16.6, 15.5, 13.4 and 9.1, the box 7.6,
    6.7, 6.3 and 5.8, the closed room 14.7, 14.1, 15.8 and 6.5, read under a load of 8 to 9 with the
    closed room as the control so the figures stand in order only; the shared store cold and warm,
    the walls 70.9 and 36.9, the slab 63.9 and 49.5, the box 12.4 and 3.6, the closed room 20.3 and
    6.6.

## Verdicts

No verdict is open.

## Decisions

1. **The module plays nothing and names no host.** It gives numbers and samples, and each host keeps
    its own playback and its own physics, which fill the module's contact record.

2. **The world reaches the module as a field of distances or a call that answers a ray,** the same a
    host's lighting reads, so no second copy of the world is kept for sound.

3. **No physics module is made.** The physical numbers of a material go into the Materials module,
    and the contact record and what is worked from it live here while sound is their one reader.

4. **The way a sound travels comes first,** then the materials' sound, then the sounds of contact,
    then made sources, each its own item after the one before is reviewed.

5. **The ears ship with every measured set, the game choosing.** Chosen on 2026-12-02 at 08:40 for
    item 8's second commit. The module carries the SADIE II set (University of York, Apache 2.0, the
    license text, the copyright notice and a note of the conversion kept beside the files), the MIT
    KEMAR set (free with attribution) and the HUTUBS set (TU Berlin, CC BY 4.0), each written by the
    module's script to its flat file with the set's license and attribution kept beside it, a game
    choosing a set and a head by name with SADIE II's first dummy head, the Neumann KU100, as the
    default where none is chosen. The phase-weighted first order of the Atmosphere module is a
    matter of that module's Decision 11.

## Replies

Item 3's first Reply, the design, read against 3DEngine's `dd285ce8` and BevyCSharp's `495db630`,
whose contact events (`ContactStarted`, `ContactEnded`), ray casts and friction and bounce the
record and the world below are shaped to, and against Materials' and Vegetation's `AGENTS.md` for
how a module takes another. Every type is in the namespace `Acoustics`. The module plays nothing, so
every shape below is a number or a block of samples that crosses the module's edge, and no code of
the module is written before this Reply is reviewed.

**The units** are meters, seconds, hertz, kilograms and newtons, and an amplitude gain is relative
to the free field at one meter. A sound is analyzed in eight octave bands, 63, 125, 250, 500, 1,000,
2,000, 4,000 and 8,000 Hz, a `BandValues` of eight floats with an indexer, since absorption and
passing are published by octave band and a filter fitted to eight gains is cheap. The axes are the
host's own, and the listener says whether they are right-handed, so a left and a right are never
guessed.

**What a host gives** is a world, a listener, sources, and a table of what its surfaces are made of.

```csharp
public interface IAcousticWorld
{
    // The first surface along a ray, or false where it meets none within maxDistance.
    bool Cast(Vector3 origin, Vector3 direction, float maxDistance, out AcousticHit hit);
}

public interface IAcousticField          // optional, the signed distance to the nearest surface
{
    float Distance(Vector3 point);       // negative inside a solid
}

public readonly record struct AcousticHit(
    float Distance, Vector3 Point, Vector3 Normal, int Surface, bool FromInside);

public readonly record struct Listener(
    Vector3 Position, Vector3 Forward, Vector3 Up, Vector3 Velocity, bool RightHanded = true);

public readonly record struct SoundSource(
    int Id, Vector3 Position, Vector3 Velocity, float Radius = 0f, float MaxDistance = 100f);

public readonly record struct AcousticSurface(
    BandValues Absorption,    // the share of energy a bounce takes, 0 to 1 by band
    BandValues Reduction,     // the sound reduction index in dB a wall of ReferenceThickness gives
    float ReferenceThickness, // meters, and zero where Reduction is worked from Density instead
    float Density,            // kg per cubic meter, for the mass law where Reduction is absent
    float Scattering,         // 0 for a mirror, 1 for a surface that sends all of it every way
    float Thickness);         // meters of a face the world gives with no inside, else zero
```

The world is one interface, so a ray call is the whole of it. A host that keeps a field of distances
and no ray call wraps it in the module's `FieldCaster(IAcousticField, surfaceAt)`, which sphere
traces the field to a `Cast`, and a host with a ray call and no field gives none. The field is read
for one thing only, the bending round an edge below, and the module finds that path from rays alone
where no field is given, at a coarser answer. No second copy of the world is made, because a `Cast`
reads the host's own. The surface a hit names is an id the host fills, and `AcousticSurfaces` maps
an id to an `AcousticSurface` the host has read from its materials. `Thickness` is for a world of
single faces, a level made of quads. In a world of closed solids the thickness of a wall is the
length of the ray inside it, from the hit that enters to the hit that leaves, which `FromInside`
tells.

**What the module works out** is a `PathSet` for each source, each path with the delay, the gain by
band and the direction it reaches the listener from, and a `Room` for the listener.

```csharp
public enum PathKind { Direct, Transmitted, Diffracted, Reflected }

public readonly record struct AcousticPath(
    int Key,               // the same path found again has the same key, so it can be glided
    PathKind Kind,
    float Length,          // meters along the path, which sets Delay at the speed of sound
    float Delay,           // seconds
    BandValues Gain,       // amplitude by band, with spreading, air, walls and bounces charged
    Vector3 Arrival,       // the unit vector from the listener toward where the sound comes from
    int Order);            // the bounces of a reflection, zero otherwise

public sealed class PathSet
{
    public ReadOnlySpan<AcousticPath> Paths { get; }
    public BandValues Send { get; }     // what the source feeds the room's tail, amplitude by band
    public float Occlusion { get; }     // 0 open to 1 shut, the direct path's loss at 1 kHz,
                                        // for a host that needs one low-pass and no more
}

public readonly record struct Room(
    BandValues DecayTime,   // seconds for the sound to fall by 60 dB, by band
    BandValues Level,       // the tail's level at the listener, against the direct sound at 1 m
    float PreDelay,         // seconds from the direct sound to the first of the tail
    float Volume, float SurfaceArea, float MeanFreePath,
    float Openness);        // the share of rays that never met a surface, 0 enclosed to 1 open
```

`Propagation` runs the analysis, `Update(world, listener, sources, seconds)`, and gives each
source's `PathSet` and the `Room`. A host that has its own playback reads these and nothing else,
which is the "gains, delays, filters" half of what the module gives. The other half is the playback
the module also offers, `Renderer`, which takes a block of mono samples for each source and writes a
block for each speaker or two for the ears, so a host without a mixer needs no more.

**The direct path** is a ray from the source to the listener. Where it is clear the path is `Direct`
with `Length` the distance, its gain `1 / max(Length, 1)` times air absorption by band (ISO 9613-1,
from `Air(temperature, humidity, pressure)` with 20 C, 50% and one atmosphere as the default). Where
a wall lies across it, the path is `Transmitted`, and each wall crossed takes its sound reduction
index. A material gives either a measured `Reduction` at a `ReferenceThickness`, scaled to the
thickness the ray measures by `R(d) = R_ref + 20 log10(d / d_ref)`, which is the mass law's six
decibels for a doubling, or a `Density`, from which the mass law for random incidence `R = 20
log10(f m) - 47`, with `m` the density times the thickness, is worked for each band. The transmitted
path is always kept beside any other, and its gain is the product of each wall's amplitude loss, so
a stack of three walls costs three.

**The bending round an edge** is a `Diffracted` path, the shortest path from source to listener that
stays out of the surfaces, found through the field where the host gives one. The module takes a
coarse path across a grid of the field's free cells, pulls it taut with rays between the cells'
corners, and keeps the corners as the path's vertices, each offset from its surface by a small
clearance. Its length gives the delay, its last vertex gives the direction the sound arrives from,
so a source round a corner is heard at the corner, and its path difference `delta`, the length taken
less the straight distance, gives the loss for each band from the Fresnel number `N = 2 delta f / c`
by the Kirchhoff half-plane integral worked in code, 6.02 dB at `N = 0`, and none below `N = -0.5`.
Kurze and Anderson's `5 + 20 log10(sqrt(2 pi N) / tanh sqrt(2 pi N))` dB, which was given here to
Maekawa, is the closed form about 3 dB under it, and is the test's second check. A bend of several edges is charged by its total path difference, which over-charges a little. With
no field the module finds the vertices by casting from the source and the listener to the corners of
the surfaces its rays met, which finds one edge and not a path round several.

**The early echoes** are the specular paths of first and second order. From the listener the module
casts a fan of rays (the same fan serves every source), each hit naming a plane, and for each source
mirrors it across the plane, as Allen and Berkley's image-source method does for a box. A cast from
the listener toward the image is valid where it meets that plane near the plane's hit, and for a
second order the image is mirrored again and each plane checked in turn. Each valid path is charged
`sqrt(1 - absorption)` by band at every bounce and the spreading of its whole length, and a share
`Scattering` of each bounce's energy leaves the specular path and goes to the room's tail. Paths
within 0.3 ms of one another with the same arrival are one path. The image-source result is also
what the module's own test checks, in a box where every image can be listed exactly (Checks).

**The tail** is a feedback delay network of eight lines, a Householder matrix, delay lengths
mutually prime and spread over the room's mean free path, and in each line a filter fitted to the
eight gains `10^(-3 tau / T60(band))` for the line's delay `tau`, so each band falls by 60 dB in its
own `T60`, with the tail's pre-delay and a first-order low-pass for the air. The `DecayTime` is read
from the rays: the listener casts 512 rays, follows each through bounces charged by band until its
energy is 60 dB down or two seconds old, and keeps the energy by arrival time in each band, from
which Schroeder's backward integration gives a decay curve and a fit of its first 5 to 25 dB below
the start (the slope ISO 3382 calls T20) gives `T60`. The same rays give the volume and surface area
as their mean free path `4V / S` and the share that escaped as `Openness`, which scales the tail's
level, so a field has no tail and a hall has one. A source's `Send` is its energy in the room
against the direct sound, `4 (1 - a) / (S a)` for the diffuse field, scaled by the energy that
reaches the room's air through the walls and bends in front of the listener. One tail is kept, the
listener's room. The coupling of a source's own room, a shot in a hall heard from the street, is
named as a later item.

**How it changes as the world changes** is by retracing, a tick at a time, never on every frame. A
tick re-casts the listener's fan and each source's direct, transmitted and diffracted path, and
reuses a source's echoes while the listener and source have moved less than 5 cm and 2 degrees,
which the host can change. A tick runs every four frames by default, the sources taking turns in the
order of how loud they would be and how far they moved, within a ray budget a frame the host sets
(`Propagation.RayBudget`), and a source over its turn keeps its last answer, so the cost is the
budget however many sources there are. The module states a source's cost as a count of rays, and not
as a time. For a tick, per source, a direct path is one ray, plus two for each wall it crosses, a
diffracted path is up to sixteen more of a coarse path's pulls (none where the straight path is
clear and the cache holds), and the echoes are one ray for each plane the fan found, to a cap of 24,
and one more for each order. The fan is 128 rays for each tick, shared, and the 512 rays of the
room's decay run on a tick in sixteen, since a room changes more slowly than a source does. These
are the starting budgets, and the module's benchmark gives the measured cost of each on the machine
it runs on, which this Reply does not claim (N 3.6). A change shows within a tick, which is under 70
ms at 60 frames a second, and the rules below keep the change from being heard as a click.

**How it stays free of clicks** is that nothing a listener hears jumps. The renderer holds each path
under its `Key`, and a new answer changes the old one by these rules.

- A path whose key is found again keeps its delay line and glides to the new `Delay`,
  its read position moving at most as fast as the path's length changes, `v / c` samples a sample
  for a closing speed `v`, with a four-point Hermite interpolation. A moving source or listener then
  pitches as the Doppler effect has it, and a step of the world is glided and does not click.
- A path that appears fades in and a path that goes fades out, each over 20 ms, so a door opening
  does not cut in.
- A band gain changes linearly in decibels across the block, and the filter fitted to the eight
  gains is redesigned every 64 samples from the interpolated values, so no gain steps.
- The tail's decay times change the line filters the same way, and the line delays are fixed while
  the room's volume changes by less than a quarter, so a change of room moves the tail's decay
  and not its pitch. Past that the module crossfades to a second network over 100 ms.
- A path's key is a hash of its kind and of the surfaces or edges it meets, and a path whose key
  changes beside one that has gone within 1 ms of delay is taken as the same, so an echo that swaps
  planes as the listener walks is glided, not faded.

**The spatializing** comes last, from each path's `Arrival` taken into the listener's frame, as
azimuth and elevation. For speakers, `SpeakerLayout` gives each speaker's direction and the module
pans by vector-based amplitude panning, over the pair on a ring and the triangle on a sphere, and a
stereo layout is the ordinary constant-power pan. For headphones, an `HrtfSet` gives a head-related
impulse response for each of its measured directions, as the SOFA format (the AES69 standard) stores
them, and the module picks the three directions around a path, removes the delay from each response,
mixes them by their weights, and puts the interaural delay back as a fractional delay, so turning
the head makes no seam. The strongest 16 paths of all sources take a filter of their own, and the
rest of the paths and the eight lines of the tail go to a fixed bed of twelve virtual speakers whose
responses are fixed, so the cost of an ear has a ceiling. The module reads one format of its own, a
flat file of the directions and the responses, which a script under `scripts/` writes from a SOFA
file. This is the open question under Held below.

**What it takes from Materials** is the numbers of how a surface takes and passes sound, by band,
and the physical numbers beside them, none of which Materials holds today. Materials gains them in
its own item, and these are the shapes this module reads.

```csharp
public sealed record MaterialSound(
    BandValues Absorption,      // the share of energy a bounce takes, by band
    BandValues Reduction,       // the sound reduction index in dB at ReferenceThickness
    float ReferenceThickness,   // meters
    float Scattering);          // 0 to 1

public sealed record MaterialBody(
    float Density,              // kg per cubic meter
    float Friction,             // as the engines mix it, zero for ice upward
    float Bounce,               // the share of its speed a body keeps coming back out, 0 to 1
    float Hardness);            // Young's modulus in pascals, which sets how bright a strike rings
```

`BandValues` has to be one type in both modules, since neither may name the other's. It lives in
Materials, which Acoustics takes as a submodule at `modules/Materials` as Vegetation does, and
nothing else of Materials is read. Both engines already keep friction and bounce, as
`PhysicsMaterial` in BevyCSharp and the friction and restitution the 3DEngine's narrow phase mixes,
so a host fills `MaterialBody` from what it has and the module needs no physics. Acoustics does not
change Materials. The numbers Materials gains are its own review's to place.

**The contact record** is the one both hosts fill from their physics step, the pair's two materials,
how fast they met, slid and rolled, how hard they push, and where. Both engines' contact events give
the point, the normal and the speed they closed at. The slide and roll speeds come from the two
bodies' velocities at the point, which a host takes in a line, and the force from the solver's
impulse over the step.

```csharp
public readonly record struct Contact(
    long Key,            // the same pair touching again has the same key, so a slide keeps going
    int MaterialA, int MaterialB,
    float ImpactSpeed,   // m/s along the normal as they met, zero for a pair already touching
    float SlideSpeed,    // m/s of the two surfaces against each other, along the surface
    float RollSpeed,     // m/s of the rolling body's surface where it touches, from its spin
    float Force,         // N pressing the two together
    Vector3 Point, Vector3 Normal,
    float Mass,          // kg of the lighter body, which sets how hard it strikes
    float Size);         // meters across the smaller surface, which sets how low it rings
```

`Mass` and `Size` are two fields past the list this item gave, since a strike's loudness and its
pitch come from the body and not from the surface. A host that has neither gives zero and the module
takes a default per material. Which to keep is a question under Held. The record is what the later
item of the sounds of contact reads, and this item only names it.

**How a result is checked with no ear** is by what the physics fixes, each a test with its tolerance
written beside it and its source named (N 3.6).

- A shoebox room of uniform absorption traced for its decay time agrees with Eyring's
  `T = 0.161 V / (-S ln(1 - a))` and with Sabine's `T = 0.161 V / (S a)` where `a` is small, within
  10% in each octave band, for three boxes (a small room, a hall and a long corridor).
- The first-order echoes found for a box equal Allen and Berkley's six images exactly, in delay and
  in gain, and the second order's twelve to within the sample, and none is missing or extra.
- A wall's loss through a ray equals its published reduction index in a table of five walls (a
  100 mm concrete wall, a 12 mm plasterboard, a 6 mm glass pane, a hollow brick and a solid
  timber door) within 5 dB per band, and is 6 dB more for a doubled thickness.
- An edge's loss equals the Fresnel half-plane integral worked in the test from the Cornu spiral
  within 1 dB where `N` is between -0.2 and 10, and the arrival direction is the edge's.
- Energy is kept. The sum of a source's paths' energy plus the tail's never exceeds what the source
  emitted in any band, a tail's energy in a closed room without absorption does not decay, and a
  box with a fully absorbing surface has no echo.
- Nothing jumps. A source swept across an open door, a listener walking out of a room and a wall
  that appears are rendered to samples, and the largest step between two neighboring samples stays
  below the same sound's step with no change, so a click is defined by the test and not by a
  listening.
- Pictures are made of each, as spectra, waveforms and impulse responses on white ground with dark
  text, into `.github/dump/<date>/` with a line in the day's `captions.md` (N 4.10), and the
  devlog's chosen ones go to `.github/assets/readings/`. The first impulse response of a
  traced room is the README's capture (N 4.12).

**What a listener's ear has left to judge** is a set of questions no number answers. The tail may
not sound like the room the eye sees. A head-related set of heads other than the listener's may not
read as outside the head. A crossfade of 20 ms may sound better or worse than a longer one. The
diffracted path's loss may not sound right in a corridor, and many echoes may sound different from a
few. The tests catch a click and a wrong decay time, and not these, and the module's README says so.

**The order after the way a sound travels** is Decision 4's, each its own item after the one before
is reviewed. The materials' sound, how each material takes a strike by its hardness, density and
size. The sounds of contact, the `Contact` record read for impacts, sliding and rolling, made from
the two materials with no recording. Then made sources, an engine from its turns and load, a shot
with the tail the room gives it, and wind, rain and thunder from the weather. Each reuses the
renderer here and none changes the surface above.

**Held, for the owner's word.**

1. **The head-related set.** No dataset is chosen, and none enters the repository before its license
   is read and the owner has said which. Candidates to read are MIT KEMAR (Gardner and Martin),
   SADIE II, the ARI database and CIPIC, and each license's text is read from its own page and
   kept beside the file. The reading of a SOFA file means HDF5, which is a package or a converter.
   The Reply recommends the converter script and the module's own flat format, so the module takes
   no new package.
2. **Materials as a submodule.** `modules/Materials` joins `.gitmodules` and AGENTS.md's table, as
   Vegetation has it, and Materials gains `BandValues`, `MaterialSound` and `MaterialBody` in its
   own item.
3. **`Mass` and `Size` in the contact record,** two fields beyond the item's list.
4. **One tail,** the listener's room, with the source's room coupled in a later item.

Item 4's Reply, the way a sound travels through walls, with the pin on `modules/Materials` at
`8657bed`. The shapes of the design are code, `Air` is ISO 9613-1, `FieldCaster` sphere traces a
field, and `Propagation.Update` gives each source a direct or a transmitted path with spreading,
air and each wall's loss.

**The walls.** Two walls stand in `PublishedReduction.Rows`, the gypsum stud wall and the slotted
concrete block wall, and the walls' test reads them from there and builds a slab of each row's
thickness. The three the design named beyond them, glass, a timber door and hollow brick, lacked a
free source for a table by band, and Materials gave no row for them, so none is tested. The sources
give no 8,000 Hz figure, so the test fills that band with the 4,000 Hz value to make the eight
numbers a band value needs and asserts only the bands a row gives. Each given band's loss is held
within 5 dB of the row, and a doubled thickness adds 6.02 dB within 0.1 dB, on a surface of one
measured thickness. The mass law is held to its own formula where a surface has no measurement. A
hollow wall is not a mass-law wall, per Materials' remarks, so a host gives it the thickness it was
measured at and no other.

**The thickness** is read from a closed solid as the distance between the hit that enters and the
hit that leaves with `FromInside`, and from a wall that is one face as its `Thickness`. The tests
give the same loss from a slab and from a face of the same thickness, a box of six faces charging
the two it is crossed by, and two walls in a row adding.

**The air check.** The formula is held to the printed table of Harris, "Absorption of Sound in Air
versus Humidity and Temperature", NASA CR-647, Columbia University, January 1967, Appendix I, the
column of decibels per 100 meters, at the printed pages 87, 90 and 94 for 0 degrees, 115, 118 and
122 for 10 and 143, 146 and 150 for 20 (the PDF's pages are six more). It is read at 2, 4 and 8 kHz
in that order, 20, 50 and 80 percent humidity, 27 figures, which are the frequencies the paper
measured. Its figures at 125 to
1,000 Hz are extrapolated, 63 Hz is absent, and 30 degrees is outside its measured range of -0.5 to
25.1 degrees, so none of those is held to it. The formula's ratio to the table runs 0.70 to 1.30
over the 27, and the test holds it to 0.65 to 1.35. The paper states no spread of its own, and names
an error in the humidity scale, which moves the relaxation peak, as the cause of the misses it
finds, so the band is set from the observed run with the margin, and not from a number the paper
gives. The speed of sound is held to the same table, its tenth column over its eighth, within 0.5
m/s at 0, 10 and 20 degrees.

**What the code does that the design left open.** A ray restarts `Skin` (2 mm) past each hit and
`FieldCaster`'s tolerance is 1 mm, so a restart is past the surface it left. At most 16 walls are
crossed to a source. The `Room` is its default and `Send` is zero until item 6, and `seconds` is
validated and read by item 7's ticks. A surface the table lacks is a `KeyNotFoundException` naming
the id.

**Item 5 corrects an attribution.** The design Reply gave the edge loss to Maekawa, where the
closed form it named is Kurze and Anderson's, and the commit that adds diffraction corrects the
text. The module's loss is the Kirchhoff half-plane integral, and the formula is the second
check on it.

**Item 5, the diffracted path.** Where the straight line crosses a wall, a `Diffracted` path is
added beside the `Transmitted` one. Through a field, `Propagation.Field` or the field of a
`FieldCaster`, a grid over the two ends padded by the larger of 2 m and half the reach is searched
by A* over 26 neighbors for cells whose center and edge midpoints are at least `Clearance` (0.05 m)
from a surface, with a cell of `CellSize` (0.25 m) or a fortieth of the longest side, capped at
60,000 expansions. The path is pulled taut by rays, each vertex is slid along the surface it bends
round, then moved by steps from 0.2 m down to a millimeter, and a vertex is dropped where its
neighbors see past it with half the clearance kept. With no field a one-edge search by rays finds
the edge nearest the line, and charges a box one vertex, so its length is over by what the box
adds, which the test bounds at 0.1 m for a slab. The gain is the spreading of the straight
distance, the air over the whole length, and the loss at the Fresnel number of each band. The
sound arrives from the first vertex from the listener. The key names the surface each vertex bends
round and no vertex count, so it holds as the listener moves, and a surface that follows itself is
named once.

The integral is held to 1 dB of the test's own Simpson integration of the Fresnel integrals with
200,000 intervals, for `N` from -0.2 to 10 in steps of 0.05. The closed form is held to between 2
and 3.5 dB under it for `N` from 0.01 to 10, and to between 2.8 and 3.5 from 0.05. The figures
below come from that integration, and the closed form of the table is Kurze and Anderson's.

| N | integral dB | closed form dB | difference |
|---|---|---|---|
| 0.01 | 7.25 | 5.18 | 2.07 |
| 0.05 | 8.73 | 5.85 | 2.88 |
| 0.1 | 9.81 | 6.59 | 3.22 |
| 0.2 | 11.27 | 7.84 | 3.42 |
| 0.5 | 13.86 | 10.47 | 3.39 |
| 1 | 16.32 | 13.10 | 3.23 |
| 2 | 19.09 | 16.01 | 3.08 |
| 5 | 22.97 | 19.97 | 3.00 |
| 10 | 25.97 | 22.98 | 2.99 |

Two things in the tests are looser than the first plan. The slab's length is held to 0.05 m of the
two-corner path, since a taut path of one vertex over the middle keeping half the clearance from
the corners is 0.02 m longer. The loss is continuous to a step of 0.5 dB over a grid of 0.001,
since the integral's own slope near `N = 0` is steep.

**Item 6, the early echoes.** A fan of 128 rays from the listener, spread by the golden spiral and
shared by every source in an update, meets the world, and a hit joins a plane found before it where
its normal is within a degree and its offset within 2 cm, so a wall met a hundred times is one
plane. The planes are kept by how many rays met them, most first, to 24, so a curved surface that
gives each ray a plane of its own does not crowd the walls out. `EchoOrder` is 0 to 2 and defaults
to 2, and `FanRays` is 1 to 4096.

A source is mirrored across each plane, and its image across each other plane for the second
order. An echo is kept only where the line from the listener to the image meets a surface within
five skins of where the plane puts it, with that plane's normal, and the line on from there to the
source, or to the first bounce for the second order, is clear. The planes are infinite for the
mirroring and the casts find where a wall ends, so a floor that stops short of the bounce gives
no echo.

Each echo is charged the spreading of its whole length, the air over it, and the square root of
(1 - a)(1 - s) in each band at each bounce, with the absorption `a` and the scattering `s` of the
surface the cast found. The scattered share of a bounce leaves the specular path and is the room's, so the
tail commit sends it to `Send` and the energy the paths and the tail hold together stays under the
source's. Echoes of one order within 0.3 ms of each other that arrive from within 2 degrees are
one. The key names each bounce by its surface, its normal to a tenth and its offset to a quarter
meter, so two parallel walls of one material have two keys, and it stays the same as the source
and the listener move.

The six and twelve of the item are the first order and the perpendicular pairs of the second. A
box also has six second-order images between opposite walls, a pair of walls that face each
other giving one for each order they are taken in, so its second order is 18 and its two orders
together 24. The test lists all 24 from
Allen and Berkley's formula, worked apart from the library, and holds the lengths to a
millimeter.

The fan's reach is a limit. A plane too small to take a ray of 128 gives no echo, which the test
of a low wall on a floor shows, and a host that needs more of them raises `FanRays`.

**Item 6, the room.** `RoomRays` is 0 to 8192 and defaults to 512, and 0 gives no room and no
send. Each ray is followed to its strongest band 30 dB down, ten seconds, 5,000 bounces or a gap,
and a bounce is thrown about the normal by the cosine law with the chance the surface's
`Scattering` gives and is a mirror's otherwise, from a generator seeded by the ray, so a room that
has not changed gives the same numbers. The energy in flight is added to 2.5 ms bins by band, and
`DecayTime` is the line fitted from 5 to 25 dB below the start of Schroeder's backward sum, as ISO
3382 reads T20, with the two crossings where fewer than three bins fall between them.

**The volume and the area are not summed from the angles the rays meet the walls at.** The first
form of the area, the sum of `r^2 / cos` over the first hits, came out far too high for the
30 by 3 by 2 m corridor, because a few hundred grazing rays weigh too much in it. The volume is the sum of `r^3` over the first hits by the solid angle each stands for, the area
is `4V / MFP` from the mean distance between two bounces, and both are within 0.5 percent of the
box for the three rooms and the cathedral the test holds. The form holds for a convex room and is a
mean for any other.

**The decay of each box against Eyring**, the surfaces scattering by a half and absorbing
0.05, 0.06, 0.08, 0.1, 0.12, 0.15, 0.2 and 0.3 from 63 Hz to 8 kHz, as the ratio of the traced
time to Eyring's with the air's loss added to it, by band.

| room | 63 | 125 | 250 | 500 | 1k | 2k | 4k | 8k |
|---|---|---|---|---|---|---|---|---|
| small, 5 by 3 by 4 m | 0.957 | 0.991 | 1.008 | 1.018 | 1.024 | 1.027 | 1.032 | 1.038 |
| hall, 30 by 10 by 20 m | 0.965 | 1.001 | 1.022 | 1.030 | 1.032 | 1.034 | 1.040 | 1.035 |
| corridor, 30 by 3 by 2 m | 0.976 | 1.014 | 1.033 | 1.036 | 1.036 | 1.043 | 1.062 | 1.082 |
| cathedral, 40 by 20 by 30 m, 0.04 | 0.964 | 0.971 | 0.986 | 0.997 | 1.002 | 1.004 | 1.003 | 1.000 |

The Eyring times are 2.00 to 0.25 s for the small room, 8.51 to 0.71 s for the hall, 1.81 to 0.23 s
for the corridor and 17.97 to 1.52 s for the cathedral, so the test reads a decay to 18 s. The
fit is a little short at 63 Hz, 3 to 4 percent, because the strongest band's rays stop at 30 dB
and the backward sum of it is cut there, which lowers the curve at 25 dB by about 1.6 dB. Specular surfaces, with no
scattering, are up to 12 percent off in the small room, since a mirror's rays in a box fall into a
few repeating orbits and do not fill the room, so the diffuse field Eyring assumes does not exist.
That is the physics and not a fault of the count, and a host that needs a number near Eyring from
a bare box gives its surfaces some scattering.

**A decay that has not fallen 25 dB in the ten seconds is 20 seconds.** A band whose last 40 bins
hold more than a 316th of its first 40 has no slope to read, and the sum cut off at the end would
lie about it, so its `DecayTime` is the cap of 20 s. That is a room without absorption in the
bands the air leaves above ten seconds, and a room whose time is over about 22 s. A room without
absorption follows the air alone, 60 dB at its attenuation and the speed of sound, within 10
percent where that is under 15 s, and the bands above 25 s are the cap, which the test holds.

**The send is the room's level and does not give way to the direct sound.** `Send` in a band is
`Level x coupling`, with the `Level` of the room
`min(sqrt(16 pi (1 - a) / (S a)), 100) x (1 - Openness)` for the mean absorption `a` over every
bounce, and the coupling the larger of what the walls let through and what the diffracted path
keeps in the band. The direct gain of 1 at a meter is the free field's normalization and not a
share of what the source emits, so the send does not depend on where the listener stands, and a
source at the listener's side feeds the tail at the room's level, which the test holds for
sources 0.3 m to 9 m away in the hall. The scattering reaches the send through the traced bounces,
which take the surfaces' absorption at the rate the rays meet them and are thrown diffusely by it,
and no second term is kept for it.

**The energy test is the room's own balance.** The trace sums where the energy of every ray went,
into the surfaces, into the air, out through a gap and still carried when the ray was stopped, and
the four are not negative and add to one unit a ray within 0.1 percent in the three boxes and a box
without its roof. `InternalsVisibleTo` for the tests is added to the project for it, since no host
reads that account.

**The cost** is the rays times their bounces on every `Update`, 512 rays to as many as 5,000
bounces each, 60 to 190 ms for the four rooms above on this machine, until item 7's ticks put the
room on a tick in sixteen and the budget a frame. The tests number 90 with the others. A source
behind a wall of `Reduction` 40 dB feeds the tail under a fifth of what a clear source does at 1
kHz, from the coupling, and a box of a surface with an absorption of one has only the direct path,
no `Level` and no `Send`.

**Item 7, the ticks.** `Update` is a frame. A tick comes every `TickFrames` updates, 4 by default
and 1 to 64, and on it the listener's fan of 128 rays is cast once for every source and every
source is made due. Each update then serves the due sources in priority order until the rays they
have spent reach `RayBudget`, 1,024 by default, and a source that has not had its turn keeps its
last answer. `Cost` is an `UpdateCost` of the last update, the rays of the fan, the room and the
sources, the number of sources served and the number still waiting, which a host reads to set the
budget.

**The order is the source never answered, then loudness, movement and waiting.** The priority is
`1 / max(distance, radius, 1)` times `1 + moved` times `1 + waited`, where `moved` is the change of
the vector from the listener to the source in meters since the source's last answer and `waited` is
the updates it has waited, with a source that has no answer at all put ahead of the rest. The
waiting term is why a quiet far source is not passed over for good, which a test holds with a
budget of 1, a source at 30 m that has moved 1 m and a near one that has not, the far one served
within 200 updates. A source past its
`MaxDistance` is silent, costs no ray and is cleared on the tick without taking a turn.

**The budget is spent in whole sources.** A source is traced from its direct path to its echoes
and not stopped half way, so an update may pass the budget by the last source's cost. The worst
update of 64 sources over 64 updates spent 1,100 rays against 1,024, and a source found with
nothing kept costs 79 rays here. The fan and the room are outside the budget and `Cost` reports
them apart, since the fan is a fixed 128 and the room is a spike the host schedules by `RoomTicks`.

**The echoes of a source are kept** while the epoch, the fan's planes, `EchoOrder`, the source's
`Radius` and `MaxDistance` are as they were, the listener and the source have each moved under
`EchoMove`, 5 cm, from where the echoes were found, and the line between them has turned under
`EchoTurn`, 2 degrees. The kept echoes are the same list, so the keys and the lengths of the
reflected paths do not change while the direct path follows the source. The planes are compared by
an order-free hash of each plane's surface, its normal to 0.01 and its offset to 5 cm, so a wall
that appears or goes changes it and the echoes are found again at the next tick, which a test holds
by adding a wall and finding its image. A table of surfaces or an `Air` that changes is met by the
epoch, which the room's tick starts anew, so such a change reaches the echoes within sixteen ticks
and the room's own at once. The turn matters at a short range, since 4 cm at half a meter is 4.6
degrees, and a test holds it.

**The room is traced on tick 0, 16, 32 and so on.** Its volume and decay stay what they were until
then, which a test holds with a box of twice the size passed after the first update. The 512 rays
of the room, counted with each bounce's cast, are 33,792 casts in a hall of 40 by 24 by 32 m at an
absorption of 0.1, and the update that traces it is the one in 64 that takes longer.

**The benchmark** is `Benchmark_Of_Each_Part` in `TickTests`, which writes this line, the rays
counted by the world's own `Cast` and the times on this machine in a build of the tests:

    fan 128 rays 0.04 ms; room 33792 rays 56 ms; 32 sources found at once 2518 rays 3 to 12 ms;
    32 sources at a budget of 1024 208 rays 0.24 ms an update

The room is 56 to 67 ms over three runs, the fan 0.04 to 0.06 ms, and the 32 sources found at once
3 ms in the best run and 11 ms in the others, since the first call carries the JIT. The 208 rays of
32 sources that have not moved are about 6.5 each with their echoes kept, against 79 each for a
source found anew, so a still scene costs about a twelfth of a new one. The test asserts the rays of the fan and that the others are counted, and
it does not assert a time, since a time is a fact of the machine it ran on.

**The first update serves every source it can.** Every source is new on it and goes ahead of the
others, and 64 new sources at about 79 rays each take about five updates to be served. A host that needs the first frame short gives the budget it needs, since the same sources
come on the next.

**The room's spike is sliced.** The first tick traces the whole room once, since a renderer with no
room has nothing to play a tail from, and each tick after it casts 32 of the 512 rays and adds them
to the histogram, which the sixteenth reads into the room and gives to the sources with the epoch's
count. The decay therefore lags a change in the room by up to sixteen ticks, 64 frames at the
default `TickFrames` of 4, a little over a second at 60 frames a second. The cost beside it is in
the benchmark's line, the whole trace 56 to 76 ms in the hall above and the slowest tick of the
sliced trace 3.8, 8.2 and 10.7 ms over three runs, the high ones carrying the JIT and the
collector. The price is a room read from rays cast from where the listener stood at each slice, so
a listener who walks across the sixteen gives a decay averaged over the walk. A test holds that the
slices of a listener who stands add up to the numbers of one whole trace.

**The tests number 106.** The existing test of a key across a listener's moves sets `TickFrames` to
1, since it updates four times and needs each answer fresh, and the other tests are as they were.

**The renderer, item 7's second commit.** `Renderer` takes a sample rate and gives, for each source,
a delay line of what it played and a voice under each path's key, and one more voice that feeds the
room's tail. `SetRoom` and `SetPaths` take what `Propagation` gives, `Render` adds a source's block to
an output, and `RenderTail` adds the tail of the sources fed so far, so a host calls `Render` for
each source and `RenderTail` once a block, in blocks of one length. A source that is removed is
faded out over the ramp and dropped. The tests number 122.

What is as the item has it. A path glides at the closing speed with four-point Hermite
interpolation, a path that appears or goes fades over 20 ms, the band gains move in decibels with
the filter redesigned every 64 samples, and the tail is eight lines with a Householder matrix,
mutually prime delays over the mean free path, a filter in each line fitted to
`10^(-3 tau / T60(band))`, and the pre-delay. The delays stay for a change of volume under a quarter
and a 100 ms crossfade to a second network follows past it, equal in power. A key that changes
beside another that has gone within 1 ms of delay is the same path, glided and not faded.

The click tests render samples and compare the largest step between neighbors with the step of the
unchanged sound. A source swept across an open door steps 0.0135 against the sound's own 0.0144, a
listener walking out of the room 0.0056 against 0.0151, and a wall appearing 0.0170 against 0.0170,
the last with no margin, since the fade of the muffled path is the sound's own slope. The
Doppler test holds the shifted pitch of a lengthening path to `f (1 - v/c)` within 0.1 percent. The
samples are the same however a host cuts its blocks, to the last bit between 128 and 480.

Where it differs from the item, each for a reason.

- The band filter is eight biquads, a low shelf, six peaking sections and a high shelf, designed
  from the eight gains by an inverse response matrix and three correction passes against the exact
  cascade. It meets the gains at the band centers to 0.013 dB. Between the centers it overshoots
  where neighboring bands differ a great deal, 4.5 dB for a walk of 3 dB a band and 17 dB for a
  jagged 40 dB shape, and the tail lowers its level by the overshoot so its loop stays under one.
- The filter is redesigned on a phase counted by each voice across blocks, which keeps the
  samples independent of the host's block length.
- The tail has no separate air filter, since the room's decay time by band carries the air.
- One ring per source is read by each of its keys, and each source's feed to the tail is a voice of
  the same kind, so a source's sound enters the network through the gains of its send.
- The ramps run over a fixed 20 ms, and a glide of delay takes the interval since the path's last
  answer, from 20 ms to the longest interval between ticks.
- A room that arrives while a crossfade runs waits for it, and the second network starts empty, so
  the level dips a little as the first one fades.
- The Householder network is fed and read along sign vectors, since a feed along all ones is the
  one direction the matrix only negates.
- The level of the tail against its send is by `Tail.Energy`, fitted to the measured impulse
  responses to within 0.5 dB over mean free paths of 1.5 to 25 m and decay times of 0.15 to 6 s.
  A steady tone's level against the send was -0.02 and -0.09 dB, and the tail falls from 4.1e-2 at
  2 s to 7.4e-9 at 20 s in the test that holds the 60 dB.
- The first passes of the network are sparse, so the first echoes of the tail in an impulse
  response are as loud as the direct sound before the lines fill in, which the picture shows.

The picture is `scripts/impulse_response.py` drawn from the capture test's samples, a plaster box
room with the listener 5.7 m from the source, whose energy falls 49 dB a second. It is the README's
capture and the one reading of this item.

Item 8's first Reply, the speakers, which `SpeakerLayout` and `Listener.ToLocal` hold.

- A direction is turned into the listener's own frame, x to the right, y up, z forward, by
  `Listener.ToLocal`, from the listener's `Forward`, `Up` and `RightHanded`, so left and right are
  never guessed. The `Up` is rebuilt square to `Forward`.
- Stereo is the constant-power pan by the lateral part of the direction, so a sound behind is
  heard as it would be in front, and its two speakers stand at the listener's left and right.
- A ring pans by azimuth between the pair either side, the exact vector-based solution for a gap
  under 170 degrees and the constant-power law by angle for a wider one, since the vector sum of
  two nearly opposite speakers names no direction between them. Near the pole the gains give way
  to an equal share, over the last 0.2 of the direction's horizontal length. The sweep test holds
  five rings, a surround five, a square, four at right angles, a pair and one speaker, within 0.1
  dB at every quarter degree.
- A sphere finds the triangles of the speakers' convex hull by testing each triple, cuts a face
  of four or more speakers into a fan from one corner, and drops a face whose plane passes through
  the listener, which is a hole. A direction that no triangle holds takes the nearest triangle's
  gains with the negative ones set to zero, which keeps the power and is not continuous across the
  hole's edge, and the speaker nearest it where no gain is left. The tests hold the power within
  0.01 dB over a cube, a thirteen-speaker dome swept in half degrees, and a layout with no speaker
  below it.
- A sphere's cell is found by trying every triangle, which is cheap for the dozen speakers of a
  host's layout and is not meant for hundreds.

The ears, the second commit of this item, wait for the choice of head-related set and its license.

The reading left open under item 5, the loose vertex, which `EdgeSearch.Taut` closes.

- After the polish, a vertex more than three clearances from every surface is dropped where its
  two neighbors see each other, and the neighbors are polished again, which lifts them off the
  corner the line between them grazed. Where the neighbors do not see each other it is let fall to
  the cheapest place within three clearances of a surface that keeps both legs clear, among the
  nearest points of its legs and of the line between its neighbors lifted to the clearance, the
  way down to the surface nearest it, and the places about the foot of that, and it is taken
  only where the path grows by under a tenth of the clearance. The polish is run before this
  because it would carry the vertex back to where the path is a few millimeters shorter.
- The test scans the slab and the two offset walls over listener places a meter apart and holds
  every vertex of a path to four clearances from a surface. Before this change the slab had a
  vertex 1.07 m from any surface and the walls one 1.35 m. The slab's accepted single vertex
  over its top sits 0.164 m above it, which is why the bound is four clearances and not one.
- A second fault turned up and is left open. With the two thin offset walls, 409 of 1165 scanned
  places give a path with a blocked leg, which crosses a wall. It is the same with the code
  before this commit, and the test reads only paths whose legs are all clear.

Item 9, a diffracted path never crosses a surface.

- The cause was the coarse path. A step from one free cell center to the next was tested at its
  middle only, so a wall of 0.02 m that crossed a 0.25 m step off its middle was never met, and the
  pull then kept the steps between neighboring cells without a ray, so the legs it left crossed the
  wall. On a meter lattice the coarse path alone crossed a wall in 78 of 174 places, and the
  pull and the later stages kept every one of those that the polish could not move. A pull that tests whole rays was not the fault.
- Each step is traced along its length by the field's distance, striding by the distance less
  half the clearance and at least that, so no surface is passed unseen, and a step whose two ends
  are far enough from a surface for no wall to fit between them is not traced. The distance of a
  cell is read once and kept, which pays for the trace.
- A bend the coarse path missed needs no vertex added for the wall, since the path does not
  cross one. The scan showed a second fault of the same kind, a path whose single vertex stands
  for two edges, each leg passing one, 0.36 m off a box. The pull only drops vertices, so a new
  step, `Tighten`, inserts a vertex where a leg comes within a clearance of a surface away from its
  own vertices, polishes the vertices about it, and keeps it where the path is shorter.
- Where the finder still ends with a leg a surface crosses, which only a world and a field that
  disagree can give, it returns none, so the host has the transmitted path alone.
- The test holds every leg clear and every vertex within four clearances of a surface at every
  half-meter place with no straight line to the source, 1,166 on the two offset walls, 1,274 on
  the slab and 486 round a solid box of two meters. The places with no path, which fall to the
  transmitted path alone, are 2 of 1,166 on the walls, both behind the right wall at z = 3 where
  the way round lies past the grid's reach, 7 of 1,274 on the slab, as before, and 0 of 486 round
  the box. A hollow closed room, which no path can enter, gives none at all 343 places. A second
  test gives a field that shows no wall where the world has one, and the finder returns none.
- The finder's cost, in seconds over those places taken one at a time, with the code of cf0f424
  and with this change. The walls were 100.8 and 102.6, the slab 22.4 and 27.2, the box 3.8 and
  6.9, and the closed room 69.4 and 20.2. The walls cost the same with 409 more places
  carrying paths of full length. The box and the slab cost more for the vertex `Tighten` adds, and
  the room costs less since a cell's distance is read once. The test runs the places on all cores
  and takes 17 s of the suite.

The finder's cost a path, read and not changed. The times are a mean over the places of each scan
taken one at a time, in a build of the tests on this machine, with the field's reads and the rays
the world's own `Cast` counted. The coarse search is the A* over the field's cells. The rest is the
pull, the slide and shorten passes, the polish, `Tighten`, `Release` and `Settle`, whose rays are
the ones item 7's budget would count. The cell is the setting, which the search raises to a
fortieth of the longest span where the span is over 10 m.

    two walls, 292 places, cell 0.25 coarse 44.6 ms 134k reads, rest 34.2 ms 258k reads 11,779 rays, whole 78.8 ms;
      cell 0.5 coarse 17.8 ms, rest 36.9 ms 11,777 rays, whole 54.6 ms; cell 1 coarse 4.4 ms, rest 37.2 ms 11,289 rays, whole 41.5 ms
    slab, 319 places, cell 0.25 coarse 8.1 ms 19k reads, rest 15.3 ms 152k reads 9,679 rays, whole 23.4 ms;
      cell 0.5 coarse 2.7 ms, rest 19.5 ms, whole 22.3 ms; cell 1 coarse 0.6 ms, rest 19.2 ms, whole 19.8 ms
    box, 243 places, cell 0.25 coarse 1.5 ms 5k reads, rest 13.4 ms 139k reads 4,620 rays, whole 14.8 ms;
      cell 0.5 coarse 0.5 ms, rest 18.4 ms, whole 18.9 ms; cell 1 coarse 0.2 ms, rest 21.3 ms, whole 21.4 ms
    closed room, 86 places, no path at any, cell 0.25 coarse 52.5 ms 71k reads, no rays;
      cell 0.5 coarse 18.0 ms; cell 1 coarse 3.7 ms

- The cell moves the coarse search and nothing else. Its time falls 2.5 to 3 times for the first
  doubling of the cell and 10 to 13 times for the fourfold cell on the walls and the slab, the
  reads falling with it. The rest stays between 34 and 37 ms on the walls and rises from 15.3 to
  19.5 ms on the slab and from 13.4 to 21.3 ms on the box. A coarser path giving the pull and the
  polish more to move would explain that rise, and the reading does not test it.
- The finder is the module's cost lever. One diffracted path takes 15 to 79 ms at the default
  cell, where a tick has under 70 ms for everything, and the budget counts the rays alone. The
  rest is 4,600 to 11,800 rays a path at 1.6 to 2.9 microseconds each, as many rays as 36 to 92
  fans of 128, so three paths found at one tick cost more rays than item 7's room trace of
  33,792 casts.
- The cell is a lever only where the coarse search is the larger part, which is the walls at 57
  percent of the whole at 0.25 and a closed room at all of it. At a meter cell the walls cost
  41.5 ms and lose 11 of 292 places to the transmitted path alone, against 1 at 0.25, and the
  slab loses 8 of 319 against none, so the cell buys at most 1.9 times on the walls for that.
- The closed room takes 52.5 ms a place for no path at all, the whole search spent. A host with
  a source behind a closed room pays that on each find, which is the one cost the finder could
  cut without changing a path, by stopping a search whose open cells cannot reach the goal's. It
  is said here and not done.
- Not read, since it needs a change to the code, is the rest split between its stages, which
  says whether the polish or the slide and shorten passes carry the rays.

The reading ends here, and item 8's ears stay held for the owner's word on the set.

Item 10, first commit, the shut room and the kept answer.

- A search that has not reached the goal in 2,048 expansions is checked for an end shut in. The
  two ends are flooded outward over the cells and steps the search itself takes, each time the
  end with the fewer cells waiting, so a small room is exhausted before much of the space outside
  it is read. Where either end is exhausted without meeting the other the goal cannot be reached,
  and the finder gives none, which is exact since the steps are the search's. Past 8,192 cells
  the flood stops undecided and the search runs on to its limit as it did.
- The flood reads a room's own cells, which is the cost. The shut room of the scan is 4 m across
  and holds about 3,400 cells at 0.25, so a place takes 8 to 12 ms and not under one. An answer
  under a millisecond would need a flood over cells coarser than the search's, which could shut a
  doorway the search would pass, and a path would change. That is not done.
- A diffracted path is kept while the source and the listener together move less than
  `CellSize`, with a finding of none kept the same, until the room's number of ticks have passed
  or the fan meets other planes. A test holds that a source moved 5 cm costs a fourth of the rays
  of the first tick, with the same key and length, and one moved 0.7 m finds the path again.
- Every path of the scan is at the same vertices as before the change, in all 3,269 places, and
  every leg is clear. The scan test, a shut room giving none with a bound on the distances it
  reads (under half of the 59,527 a search to its limit reads), and the transmitted path of a shut
  room are in `DiffractionTests`.

The time of a path by scene, a mean in milliseconds over the places of the item 9 scan taken one
at a time, cell 0.25, in a build of the tests on this machine, before and after.

    two walls, 1,166 places  79.5 -> 84.1
    slab, 1,274 places       24.7 -> 22.7
    box, 486 places          14.0 -> 16.2
    closed room, 343 places  48.1 -> 12.2

The open scenes stay within the noise of a run, which is about 5 ms on the walls, since the flood
runs only where 2,048 expansions did not reach the goal. The first reading of the closed room,
52.5 ms, was a smaller scan.

Item 10, second commit, the polish and the tightening.

- The rest is not the pull. A count of rays by stage over the two walls reads, in milliseconds a
  place and rays a place, the coarse search 56 and 0, the pull about 0 and 29, the slide 2.2 and
  1,008, the polish 17.2 and 3,871, the tightening 16.7 and 6,557, and the release and settling
  0.6 and 297. The pull casts 29 rays a place along the steps the coarse path bent, so there is
  nothing in it to cut, and it is left as it was. The rest is the polish and the tightening.
- The polish passes over a candidate point whose legs are no shorter than the vertex's own before
  any ray is cast, since its cost is the length of the legs and a penalty that is never negative.
  The tightening remembers the five vertices about a leg it has tried, since the same vertices give
  the same answer and the round after a vertex was kept came back to every leg it had left alone.
  Both give the answer they gave before, and the polish and the tightening on the two walls cast
  1,822 and 934 rays a place where they cast 3,871 and 6,557.
- The passes stay at 12. A count of where the slide stops over about 2,900 paths has it stop at the
  second to fourth pass in most, and 7 paths reach the cap, so a lower cap would change paths and a
  higher one none worth the rays. The polish's third round still moves in 929 paths, so three
  rounds stay as well.
- Every path of the scan is at the same vertices as before the commit, in all 3,269 places, by the
  same comparison as the first commit, and every leg is clear.
- A polish that is skipped for a vertex whose neighbors have not moved was tried and left out. It
  moves 88 paths, nine of them by more than 5 cm and the worst by 0.28 m, and saves 34 rays a
  place on the walls.

The time of a path by scene, a mean in milliseconds a place over the item 9 scan taken one at a
time, cell 0.25, before the first commit, after it and after this one, with the rays a place.

    two walls, 1,166 places  79.5 -> 84.1 -> 66.1   rays 11,767 -> 3,876
    slab, 1,274 places       24.7 -> 22.7 -> 14.6   rays 9,590 -> 2,306
    box, 486 places          14.0 -> 16.2 -> 5.3    rays 4,478 -> 1,288
    closed room, 343 places  48.1 -> 12.2 -> 10.2   rays 0

The run noise is about 5 ms. What remains on the walls is the coarse search, about 53 of the 66 ms,
with some 18,000 expansions, 30,000 traced steps and a flood that stops undecided at 8,192 cells
in each place.

- The free cells' occupancy shared among the sources is not in this commit. It needs the cells
  anchored to the world, and sizes quantized so that two sources read the same cell, and the
  paths then move, by a measure of drift the scan can give. A try of it took the walls to 36.7 ms
  shared and 53.6 cold, the closed room to 5.5, and moved vertices. It is offered as a third commit
  with its drift to accept or refuse, and the closed room stays above a millisecond whatever is
  done, since its 3,400 cells are read once.

Item 10, the vertex left 0.29 m off a face, found by the trace of the lattice's box place
(2.5, -0.5, -0.5) and fixed against the old lattice at 74f24c2, so the scan holds without the third
commit. Two faults, each its own cause.

- The polish steps in the twenty-six compass directions only. Where the leg from the source to a
  vertex passes an edge with 3 cm to spare, the path shortens fastest by sliding the vertex back
  along that leg, and every compass step that shortens the path turns the leg into the edge, so
  the search stalls with the vertex a quarter meter below the box. The steps include the two
  directions along the legs. Refine, the path after the pull, is its own function so the test can
  start from the two paths the slide left at that place, `(-0.714, -0.164, -1.145)` and
  `(-0.549, -0.231, -1.260)` between the source and the listener, which the old lattice's coarse
  path never reaches. Both come to within 0.05 m of the box, where the first stayed 0.245 m
  off before the change.
- With that change the scan found a second fault, a vertex 0.265 m from a wall at the place
  (1.5, 4, 0.5) of the two walls. The release drops a free vertex once, from the end, and the
  polish of the neighbors of a dropped vertex had moved one already passed to a place no surface
  holds. The sweeps repeat until none drops a vertex.

The scan, the farthest any vertex lies from a surface, before and after, with the bound of 0.2:

    two walls  0.150 -> 0.150
    slab       0.150 -> 0.121
    box        0.187 -> 0.105

Against the old paths, 1,166, 1,274 and 486 places: a path changes at 1,154, 1,182 and 433 of them,
by a mean length of -3.9, -4.4 and -1.8 mm, and the closed room is identical. A path is longer by
more than 0.05 m at 4 places of the walls (worst 0.091 m) and 8 of the slab (worst 0.071 m), and
shorter by more than that at 9 of the slab. The longer ones are not traced one by one. The extra
directions change where each polish ends at nearly every place, and the largest rise is 0.091 m.
The places with no path are the same, 2 of the walls and 7 of the slab. The
walls cast 3,854 rays a place against 3,876, so the cost is the same. The machine held a load of
33 while this ran, so no times are given, and the third commit's are measured again.

No bound is relaxed. The lattice's measure follows this commit.

Item 10, the paths the lattice lengthened, traced before the lattice commit since the rule counts
a longer path as a fault. The world lattice gave a longer path than d68493c at 111 places of the
walls, 50 of the slab and 2 of the box, up to 0.212 m. The place (4, 1.5, -2.5) of the walls shows
the cause. The two vertices at the first wall's edge lie 0.1 m apart, and the lattice's coarse path
left them at a height of 1.35 m where the straight line puts them near 0.4 m. Moving either alone
down the edge shortens the path by about half the step and lengthens the short leg between them by
nearly as much, so the pattern search finds no step that pays and stops, and a second Refine of
the same path moves them only 0.13 m. The old lattice has the same fault whenever its coarse path
is high at an edge, which is why the figures below also show paths shorter by more than 0.05 m at
the old lattice. A new move shifts two neighboring vertices together by the same step, which keeps
the short leg as it is, and the test starts from the two vertices and the third of that place.

The farthest any vertex lies from a surface, with the bound of 0.2, and the paths against
d68493c, 1,166, 1,274 and 486 places:

    two walls  0.150 -> 0.150   shorter by over 0.05 m at 90, worst 0.211, longer at none
    slab       0.121 -> 0.134   shorter by over 0.05 m at 15, worst 0.100, longer at none
    box        0.105 -> 0.105   shorter by over 0.05 m at 0, worst 0.001, longer at none

The mean change of a path is -13.1, -7.9 and -0.1 mm, the closed room is identical, and the places
with no path are the same, 2 of the walls and 7 of the slab. The walls cast 4,213 rays a place
against 3,854, the slab 1,701 against 1,651 and the box 981 against 968. The walk's keys flip
nowhere. No bound is relaxed, and the lattice is measured on top of this commit.

Item 10, the benchmark line. The time a path by scene for the three states, in processor
milliseconds a place over 1,166, 1,274 and 486 places, each search alone and then with the store
shared across the places:

    two walls   2a8d658 82.7   af8884e 79.9   54a5203 60.4 alone, 40.4 shared
    slab        2a8d658 16.6   af8884e 15.5   54a5203 13.4 alone,  9.1 shared
    box         2a8d658  7.6   af8884e  6.7   54a5203  6.3 alone,  5.8 shared
    closed room 2a8d658 14.7   af8884e 14.1   54a5203 15.8 alone,  6.5 shared

The machine was not quiet. Another session's test run held the load at 8 to 9 through every state,
so the figures stand in order and not as absolute times. The wall time a place is within a
millisecond of the processor time in each row. The closed room gives no path, so no change to the
paths touches it, and it is the control: its three alone readings lie within 12 percent of each
other, against 12.2 ms at d68493c, and its shared reading is 6.5 against 6.0 on a quiet machine, so
the load moved it by little. The walls, slab and box fall at each state, the walls from 82.7 to
60.4 ms alone and to 40.4 shared, the slab from 16.6 to 13.4 and to 9.1, the box from 7.6 to 6.3
and to 5.8. The rays a place agree with the earlier Replies, the walls 4,213, 3,497 and 4,006 and
the slab 1,701, 1,300 and 1,224, so the walls' fall in time comes from the cells the store shares
and not from fewer rays. The worst place reads 229, 216 and 158 ms on the walls, 116 shared.

The store's cold and warm cost, the first place searched into an empty store and then the same
place again, in processor milliseconds: the walls 70.9 and 36.9, the slab 63.9 and 49.5, the box
12.4 and 3.6 and the closed room 20.3 and 6.6, against 57.2 and 59.0, 61.9 and 58.4, 12.1 and 5.0
and 21.6 and 13.5 with no store. A second search of a place costs half or less of the first where
the store is shared, in the walls, box and closed room, and four fifths in the slab. The first
reading of each scene carries the one-time compile of the code it runs. A rerun on a quiet machine
gives the absolute times, if the owner asks for them. The item is done.

Item 8's second Reply, the ears, which `HrtfSet` and the stereo `Renderer` hold, 179 tests.

The set is the choice of Decision 5 as corrected. SADIE II is under Apache 2.0, with its license
text, its copyright notice and a note of the conversion beside the files, MIT KEMAR is free with
attribution and HUTUBS is CC BY 4.0. A game names a head by its set, as `sadie2/d1`, and the
default is D1, the Neumann KU100. `scripts/hrtf.py` fetches each SOFA file from where its authors
publish it, and the repository never holds one as it was published. The README says which sets the
repository holds and which the script fetches:

    held     sadie2 d1 and d2, mit normal and large, hutubs pp96
    fetched  sadie2 h3 to h20, hutubs pp1 to pp95

HUTUBS is held as its one head, the FABIAN simulator, and never in full. The flat file of each head
and the time the script took to write it from the cached source, then the whole run:

    sadie2/d1    9,154,108 bytes   3.0 s
    sadie2/d2    9,154,108 bytes   2.2 s
    mit/normal   1,465,468 bytes   0.3 s
    mit/large    1,465,468 bytes   0.3 s
    hutubs/pp96    457,628 bytes   0.6 s

The five files with their figures and notices are 21 MB. The run of `build --shipped` over the
cached sources is 7.0 s, which includes fetching the two license texts. A run that fetches the
sources too took 38 s, taken before the alignment below was changed, which did not change what
is fetched. The files are the same bytes on every run.

The interaural time and level are read against each set's own figures. The script writes, for 17
directions, the time and level it reads from the raw SOFA responses, the time by the correlation
of the two ears each low-passed at 1.5 kHz and the level by the energy ratio. The test reads the
same two figures from what the library mixes for the same direction and holds them to 1.5 us and
0.05 dB. The worst of the 17 directions, by head:

    sadie2/d1     0.85 us   0.034 dB
    sadie2/d2     1.11 us   0.034 dB
    mit/normal    0.03 us   0.003 dB
    mit/large     0.06 us   0.003 dB
    hutubs/pp96   0.07 us   0.005 dB

The sign is the left ear hearing later where the time is positive, so a source on the left reads
negative, d1 at 90 degrees giving -798 us and 15.7 dB. The time first read with the opposite sign
in the test, and the figures were corrected, not the rendering.

Each response is aligned by the group delay and not by the peak or an envelope. Aligned by the raw
peak or by the crossing of a 3 kHz envelope, neighbouring directions of a set jump by tens of
samples, 45 to 270 jumps over 2 samples and residuals of 4 to 9 samples, since the peak moves
between ripples. The script takes the arrival of each ear as the group delay over 500 to 4,000 Hz,
plus the set's median distance of the peak from it, and advances each response so the pulse lies at
sample 64. Neighbouring directions then agree to 0.5 sample at most, 0.29 at the 99th percentile,
and a step of 0.1 degree through the hull moves the response by 0.045 of its norm at most, which
the test holds under 0.1. The 64 samples before the pulse keep the swell of low frequencies that
the interaural figures need, and a lead of 16 gave 25 us and 0.31 dB.

The lead has a cost the item's text did not name. A voice reads its source `Lead + Base + 2`
samples before the path's delay, about 68, so a source nearer than 1.4 ms of path, 0.49 m, is
clamped and is heard late by the difference. The README says it.

The three directions about a path are kept as the item has them. The mixed response has its delay
removed and the interaural delay put back as a fractional delay in the ear's pipe, so a path at the
front of the head lands at the sample of its length, within 6 samples of 1,480 in the test. The
strongest 16 paths, ranked by level with a margin of 1.5 times to keep a path from changing places
at a tie, each have a filter of their own for each ear, and the rest go with the eight lines of
the tail onto a fixed bed of twelve virtual speakers at the vertices of an icosahedron, whose
responses are baked from the head. A source with 40 paths renders. The mixing glides each sample
and runs on the voice's own count of 64, so the output is the same for blocks of 100 and 480
samples, to 1.2e-7. A head turned from facing the source to the side swaps the louder ear, 15.9 dB
and then -14.6 dB. The front is within 0.33 dB of the mono render, the tail is the same in both
ears, a source that moves has a steepest step of 0.0607, as a steady sine does, a head set at
another rate than the renderer's is refused, and a renderer without a head refuses the stereo
overloads.

No item is disputed. `HrtfSet.Load` reads the file by a path and `HrtfSet.Open` by name, the
folder defaulting to `data/hrtf` beside the library, which the project copies to the output. The
files read under `-I` of Python and numpy in a venv, with pyfive in place of h5py where the
interpreter is too new for h5py.
