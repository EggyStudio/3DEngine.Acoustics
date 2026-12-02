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

11. **The ring of a struck body.** Chosen on 2026-12-02 from the session's read of the tree against
    the README. A bar's or a plate's modal frequencies, amplitudes and decays from its density, its
    Young's modulus and its size, the decays by a loss factor per material that Materials' item 10
    adds from a published table and that this module carries as a table of its own with its sources
    until then; read against the closed-form mode formulas and the speeds of sound in steel, glass
    and wood, with a sheet of the three rings' spectra. One commit.

12. **A contact's sound from two materials and the speeds.** Chosen on 2026-12-02 from the session's
    read of the tree against the README. The Hertz contact time from the two moduli, the densities
    and the normal speed sets the spectrum and excites both bodies' rings, the level following the
    speed and the bounce; read against the Hertz formula and a sheet of a steel ball on glass, wood
    and stone at three speeds. One commit after item 11.

13. **A source made with no recording.** Chosen on 2026-12-02 from the session's read of the tree
    against the README. A source fills its block itself from the rings and contacts of items 11 and
    12 or from filtered noise, into the mono input the renderer takes, read by the blocks'
    independence and by the sound arriving through the existing paths and ears. One commit after
    item 12.

14. **Rubbing, sliding and rolling.** Chosen on 2026-12-02 from the session's read of the tree
    against the README. Noise exciting the rings by the sliding speed and the friction, with a
    stated roughness per material class until Materials gives one, read against published sliding-
    noise spectra by speed and a sheet of three pairs. One commit after item 13.

15. **The surface reads the body.** Chosen on 2026-12-02 from the session's read of the tree against
    the README. The acoustic surface takes the modulus and the bounce so a struck wall rings through
    its own reduction index, read against item 11's rings heard through a wall. One commit after
    item 14, or folded into 12 where it reads too small alone.

16. **The loss factor comes from Materials.** Written on 2026-12-02. Materials' item 10 gives each
    sound row a loss factor from a published table with its source in the row's comment; the module
    moves its Materials submodule to that commit once its run is green, reads the loss factor from
    the material's sound numbers where a row gives one and keeps its stated default where none does,
    and drops its own table with the sources moved into the reply; the rings of item 11 and the
    sheet are read again and hold to the bit where the figures agree and to the published range
    where they differ. One commit.

## Verdicts

No verdict is open; the first red run is settled at 10:45 on 2026-12-02 with `5244280` green on the three systems.

1. **Run 46851905410 of `6937700` was red on the three systems (2026-12-02).** The build with
    warnings as errors failed on every runner before any test ran, where the desktop reported the
    file's tests and the source checks passing; the amend of a comment line left the commit unbuilt
    as committed. The mend is one commit on top that builds clean from the tree it commits, with the
    warning named in the reply, and the run is read again on it. A commit is built with warnings as
    errors from the tree it commits before it is reported clean, an amend among them.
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

The replies of items 3 to 6, the design, the surface and the direct path, the bending round an edge and the early echoes with the tail, stand in REVIEW-ARCHIVE.md under Replies archived.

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

Item 8 is done at 077ca43, pushed at 09:06, green on the three systems.

Item 11, the ring of a struck body, which `ModalBody`, `Mode` and `LossFactors` hold, 204 tests.

`ModalBody.Bar` gives the bending modes of a free bar, from the roots of cos x cosh x = 1 solved
by Newton's method from (n + 1/2) pi, held by the tests to the printed first five, or its
lengthwise modes at n c / 2L. A bending mode of a wavelength under six thicknesses is left out,
where the thin-bar formula no longer holds. `ModalBody.Plate` gives a hinged rectangular thin
plate at (pi / 2) sqrt(D / rho h) ((m / a)^2 + (n / b)^2). The plate is hinged and not free,
since a free plate has no closed form of the kind the item reads against, and the remarks say so.
A mode's strength is its shape at the strike times its shape at the pickup over the modal mass, the
velocity at the pickup per newton second, so a strike on a node silences that mode, the strike and
the pickup swap without a change, and the strength falls as the mass grows. Radiation efficiency is
not in it, and item 12 supplies the impulse. A decay is pi eta f in nepers a second, so a mode
falls 60 dB in about 2.2 / (eta f) seconds.

The tests read the bending frequencies, the lengthwise frequencies and the plate against the closed
forms, the speeds of sound against the published ranges, the shapes for a mean square of 1 and for
orthogonality, the rendered ring for its frequency and for the same samples whatever the blocks,
and the table row by row. `Add` computes each mode from the absolute sample by a phasor in double,
skips the modes over the Nyquist frequency and the modes that have fallen 120 dB by the block's
first sample.

The table is held on sources that were read. Each row names its source in the row's comment and in
its `Source` text, and holds the figure as the source prints it. Aluminum, brick, copper, dense
concrete, glass and steel are from Tom Irvine's tutorial "Damping Properties of Materials",
Revision D, 2 July 2010, whose Tables 2 and 7 are those of Cremer and Heckl's Structure-Borne
Sound, 1988. I read the book only through that copy. Table 2 prints no flexural loss factor for
steel, so the steel row is the longitudinal range, 2e-5 to 3e-4, and its comment says so. The wood
row, 4e-3 to 19e-3, is the damping coefficient tan delta of 1,792 air-dry specimens along the grain
in the abstract of Bremaud et al., Annals of Forest Science 69, 2012, as a listing prints it. The
paper's own tables were closed to the fetch, so the row rests on the abstract. Stone has no row,
since no source that was read prints one, and the five rows of the COMSOL Blog's table are out
because that table states no source of its own.

A material without a row takes `LossFactors.Default`, 0.005, which `LossFactors.Of` returns. The
figure is the module's choice and no source prints it, and the remarks and the README say so.
`Typical` is the geometric mean of a range and stands in until Materials' item 10 lands. At the
means a steel bar rings 28 s to fall 60 dB at 1 kHz, a glass bar 2.0 s and a wood bar 0.25 s, so
wood rings about a hundredth as long as steel, which is the table's reading and not a measurement.

The densities, moduli and Poisson's ratios the tests use are Irvine's Tables 1 and 7, steel at
7800 kg/m^3, 210 GPa and 0.31, glass at 2500 kg/m^3, 60 GPa and 0.22, and wood at 450 kg/m^3 and
10 GPa, the wood checked against the Bremaud abstract's ratio of storage modulus to density and the
Engineering ToolBox speeds of sound. The tests also hold that each speed falls in its published
range. Materials holds no Poisson's ratio, so `Plate` takes it as an argument.

The sheet, `.github/assets/readings/2026-12-02-item-11-rings.webp`, is three bars of 30 by 2 by
0.5 cm, struck at 0.3 and read at 0.7. Each of the first three charts is the strength of each of
the 12 bending modes of one material in dB, with loss factors of 7.7e-5 for steel, 1.1e-3 for glass
and 8.7e-3 for wood, and the fourth is the seconds each mode takes to fall 60 dB. Mode 7 of each bar
has a node at both places and sits at the floor. No item is disputed.

Item 12, the Hertz contact, which `Contact`, `ContactBody`, `ContactPulse` and `Impact` hold with
`ModalBody.Struck`, 224 tests.

`Contact.Hertz` takes two bodies and the normal speed and gives the compression at its deepest, the
duration, the peak force and the impulse. The reduced modulus is the reciprocal of the sum of
(1 minus the square of Poisson's ratio) over the modulus for each body, the reduced radius and mass
drop an infinite term, the deepest compression is
(15 m* v^2 / (16 sqrt(R*) E*))^(2/5), and the duration is 2.9432 of it over the speed. The shape of
the pulse is the solution of u'' = -1.25 u^(3/2) from u = 0 at unit speed, worked once by a fourth
order Runge Kutta step, and its length of 2.9432 is held against 0.8 B(0.4, 0.5). The tests read the
duration, the peak and the impulse against the closed forms at three speeds, the duration also
against the form 2.87 (m*^2 / (R* E*^2 v))^(1/5) within 1 percent, and all of them against a
second working of the equation of motion by velocity Verlet at a step of a nanosecond, which gives
the same duration, peak, impulse and rebound speed. The speed scales the duration as its fifth
root, so 32 times the speed halves it, and the impulse linearly.

A body that loses energy to the contact, a restitution e under 1, is given the elastic shape scaled
by (1 + e) / 2, so its impulse is (1 + e) m* v. This is the module's choice and no source prints
it. `ContactPulse.Spectrum` is the real transform of the shape counted from the pulse's middle, so
the delay of half the contact before the ring begins is not applied, which is under 0.1 ms for the
sheet's cases. `ModalBody.Struck` scales each mode by the impulse and by the spectrum at the mode's
frequency, and a host adds the rings of both bodies, since the force on each is the same. A hard
strike rings the 8 kHz mode louder than a long one, and a dull one rings quieter, each read by a
test.

The reduced mass is taken for a plate far heavier than the ball, so a flat has an infinite radius
and mass. A contact of two light bodies needs two balls, which `Contact.Hertz` takes, and two
flats or two bodies that do not move throw. `Contact.Bounces` gives the impacts of a ball that
falls again and again, each at the speed of e times the one before, at the times the flights add,
and stops under 1 mm/s.

The materials are read from sources, as in item 11. Steel is Irvine's Table 1, 7800 kg/m^3, 210 GPa
and Poisson's ratio 0.31. Glass is Irvine's Table 7, 2.5 g/cm^3 and 60 GPa, with Poisson's ratio
0.22 from The Engineering ToolBox page "Poisson's Ratio", which prints it for soda glass. This
corrects the item 11 reply above, which gave the 0.22 as Irvine's. Oak is 11 GPa along the grain
and 720 kg/m^3 from the ToolBox page "Young's Modulus of Elasticity". Stone is granite, 52 GPa from
the same page, with the middle of the 0.2 to 0.3 the ToolBox prints for it, 0.25, and the middle of
its 2600 to 2800 kg/m^3, 2700. No source that was read prints a Poisson's ratio for wood, so the
tests and the sheet take 0.3 as a stated figure, and a ratio of 0.25 or 0.35 moves the reduced
modulus of oak by under 4 percent.

The sheet, `.github/assets/readings/2026-12-02-item-12-contact.webp`, is a steel ball of 1 cm
radius, 32.7 g, on glass, oak and granite. At 1 m/s the contact lasts 96.6 microseconds on glass,
173.4 on oak and 100.7 on granite, with peaks of 1244, 693 and 1194 N and the one impulse of
65.3 mN s, and the compression is 32.8, 58.9 and 34.2 micrometers. The hand estimate for glass, 97
microseconds and 1250 N, agrees. The spectra fall 3 dB near 7.1 kHz on glass, 6.7 on granite and
3.9 on oak, and the third chart has the duration over speeds from 0.1 to 10 m/s with the closed
form on the library's dots. No item is disputed.

Item 13, a source made with no recording, which `MadeSource` holds, with `ModalBody.AudibleSeconds`
kept internal, 17 tests.

A source keeps a clock of samples that `Fill` moves by the length of each block. `Strike` begins
the ring of a body at a delay from the clock, and each block adds the ring from its absolute start
through `ModalBody.Add`, which already begins each block from its absolute time, so the blocks of
one ring join with no seam. A ring is dropped when the time since its start passes the seconds
every audible mode of its body takes to fall to the 1e-6 floor, 120 dB, which is 0.8 s for the oak
board of the sheet. A body with no loss is never dropped.

The noise is white noise of unit variance, a splitmix64 hash of the source's seed and the sample's
number, scaled by the square root of three from the range of one to minus one, through a second
order Butterworth high-pass and low-pass of the RBJ form, Q the square root of one half, with the
state in double. A side is open at a low edge of zero and at a high edge at or above half the
rate. The level is that of the white noise before the filters and moves linearly over 10 ms when
it changes. Because a sample's noise depends on its number alone and the filters run in order, any
split of the blocks gives the same samples. `Skip` moves the clock and drops dead rings without
running the filters, so a source out of range costs nothing, and a noise that sounds again begins
from the last state of the filters, which the ramp from zero hides. The unit is the surface speed
at the pickup in meters a second, and the host scales the block.

The tests read the independence of the blocks by filling a second of a ball bouncing on an oak
board, rings and noise with a level change at the half second, in blocks of 7, 480, 4800 and 48000
samples against one block, and the worst difference over the peak is 3.8e-7, 3.0e-7, 2.2e-7 and 0.
That is the rounding of a float at the phases of an absolute time, and the test allows 1e-5. A
strike is the ring's own samples from its moment, rings add, a dead ring is dropped, and skipping
a time is the same as filling it for the rings. White noise has the root mean square it is set to,
a band of 1 to 2 kHz passes its own frequencies and falls about 12 dB an octave beyond them, a
level moves over the ramp and not in a step, two seeds make two noises and one seed one, and a
silent source writes zeros over what the block held.

Through the renderer, a strike at a path of 20 ms and a gain of 0.5 arrives at the best
cross-correlation shift of 960 samples against 960, with the gain 0.471 against 0.5, which the
test holds to 0.05. Through the KU100 head with a path of gain 0.5 arriving from the left, the
rings are louder in the left ear by 6.6 dB and noise of 2 to 8 kHz by 15.5 dB.

The oak and the steel are the figures of item 12, read from the sources it names, and the board's
size, 0.30 by 0.20 by 0.01 m, is a figure the tests and the sheet choose, as are the noise's
levels and corners. The sheet,
`.github/assets/readings/2026-12-02-item-13-made.webp`, has the six bounces, the same through the
path, the spectrum of white noise and of two bands, the two ears, and the tables of the blocks and
of the impacts at 0, 0.1631, 0.2936, 0.3980, 0.4815 and 0.5483 s. No item is disputed.

Item 14, rubbing, sliding and rolling, which `Rubbing` holds, with `MadeSource.SetRub` to put its
force into a body. `Rubbing.ForceDensity` takes the friction coefficient, the load, a roughness Ra
and the speed and gives the spectral density of a white force, the friction force times 1e-3 times
(Ra over a micrometer) to the power 1 times (speed over 1 m/s) to the power 0.85, and zero at rest.
`SetRub` excites every mode of a `ModalBody` below the Nyquist frequency with that force as a
two-pole resonator, the level ramping over the 10 ms that the noise does, and a density of zero lets
the rings fall until they are inaudible and drops them. The classes are ground steel 0.4 micrometers
and lapped steel 0.1, which are KEYENCE's chart of surface finish read for the N5 and N3 grades,
and sanded wood 1.97, which is Table 1 of Cao and others (2022, ACS Omega 7, 17921) for birch
sanded with 180 mesh and not for oak. The kinetic frictions are the Engineering ToolBox's,
0.42 for steel on steel and 0.48 for oak on oak with the grain.

What was read: the law of the level as Dang, Perret-Liaudet, Scheibert and Le Bot print it
(arXiv 1310.5252), 20 log10 of (Ra over a reference) to the m times (V over a reference) to the n,
with m of 0.8 to 1.2 and n of 0.6 to 1.1 for Yokoi and Nakai (1982) and m of 0.8 to 1.16 and n of
0.7 to 0.96 for Ben Abdelounis and others (2010), and the Chalmers papers of Winroth, Hoever, Kropp
and Beckenbauer, which have vibration noise as the square of the speed and airflow noise as its
fourth power and take the excitation as speed independent for a flat roughness spectrum. The
exponents are 1 and 0.85, inside both ranges. What was not read: a published sliding-noise
spectrum by speed, which I did not find, so the sheet is not a reading against one, and Yokoi and
Nakai or Ben Abdelounis in full, so their ranges are as the 2013 paper prints them. Neither paper I
read prints a relation of the frequency to the speed over the wavelength, so the module does not
move the spectrum with the speed, and its docs say so.

The tests read the model against what is printed and what can be worked by hand. A single mode under
the white force has the variance d squared times A squared over 8 sigma, and the measured variance
is within 12 percent of it at 48000 and 24000 Hz, so it does not depend on the sample rate. The
mode's pitch stands over 100 times above the power of the white force at four times and a quarter
of it. The level rises by 17.00 dB for a tenfold of the speed, inside the 12 to 22 dB of Yokoi and
Nakai and the 14 to 19 of Ben Abdelounis, and lapped to ground steel by 12.04 dB, 20 log10 of the
ratio of the roughness. A double of the load or of the friction doubles the amplitude. Filled in
blocks of 7, 480 and 48000 samples the rubbing is the same as in one, since the noise is a hash of
the sample number under a key of its own, and a change of speed is a ramp and not a step.

The levels are the module's own where it chose them: the 1e-3 newton over the root of hertz for each
newton of friction force, the friction force as the measure of how hard the rubbing is, and the white
spectrum, none of which a source read prints, so only ratios between sounds are read against the
law. The wood is measured on birch, the bar and the board are sizes the sheet chooses, and Materials
gives no roughness yet, so every method takes it as a number. The sheet,
`.github/assets/readings/2026-12-02-item-14-rub.webp`, has the spectra of the three pairs at 0.1 and
1 m/s under a load of 10 N, and a table of each pair's level at the two speeds, 68.0 and 51.0 dB
below the unit for ground steel, 80.0 and 63.0 for lapped steel and 62.4 and 45.4 for oak, with 17.0
dB for a tenfold in each against the printed ranges. No item is disputed.

Item 15, the surface reads the body, folded into a small commit without a sheet of its own.
`AcousticSurface` takes a `Modulus` and a `Bounce` as two trailing parameters that default to zero,
so every existing construction stands, and `AcousticSurface.From` fills them from Materials'
`Hardness` and `Bounce`. `AcousticSurface.Flat(poisson)` gives the flat of a contact from the
modulus, since Materials holds no Poisson's ratio, and throws for a surface with none, and
`AcousticSurface.Falls` gives `Contact.Bounces` at the surface's bounce, taken as the restitution of
the pair, the mixing with the ball's own being the host's. `ModalBody.Through(surface, thickness)`
gives the ring as it is heard from the far side of a wall, each mode's amplitude multiplied by the
wall's `ReductionAt`, interpolated as decibels over the logarithm of the frequency between the band
centers and held at the end bands beyond them. The decays are not changed.

The tests read it against item 11's rings, the steel bar and the oak board. A wall of one index of
30 dB holds every mode of both back by 30.00 dB to 0.01, a wall whose index rises 5 dB a band holds
each mode back by the interpolated figure and the highest mode more than the lowest, a wall twice as
thick holds back 6.02 dB more and one of no thickness holds back nothing, and the samples heard
through a wall of 20 dB are 0.1 times the direct ones to 1e-5 of the peak. The wall's figures are
chosen by the tests, and the interpolation between the band centers is the module's own choice,
since no source read prints how a reduction index runs between its bands. I made no
sheet, since the reading is these identities and not a spectrum. No item is disputed.

Reply to the first verdict. The strict build of 6937700 as committed fails with two errors, both
xUnit2000 in `Acoustics.Tests/WallRingTests.cs`, at lines 70 and 108, where the literal 30.0 and
the constant 6.0206 stood as the `actual` of `Assert.Equal(expected, actual, tolerance)` and the
analyzer asks for them as the `expected`. The two arguments are swapped in one commit on top. The
fault was mine: the strict build I reported for 917c4cf was an incremental one that ran after
`dotnet test` had compiled the same inputs, so the analyzers did not run again, and the amend ran
only the file's tests. The tree is built with `--no-incremental -warnaserror` before it is
committed, and it gives 0 warnings and 0 errors. No item is disputed.

Reply to item 16. The Materials submodule is at ec403fe. `ModalBody.LossFactorOf(sound)` gives the
sound's `LossFactor` where it has one and `ModalBody.DefaultLossFactor`, 0.005, where it has none,
and the two `lossFactor` parameters of `ModalBody.Bar` and `ModalBody.Plate` point to it. The
default is the module's own choice and no source prints it. It lies over glass, 1.1e-3, near dense
concrete, 5.7e-3, and under brick, 1.4e-2, among the figures Materials publishes, so a body of an
unlisted material rings as such a hard, dense one would, a few tenths of a second at 1 kHz by
2.2 over the loss factor times the frequency. `Acoustics/LossFactors.cs` is deleted and its
sources are moved here as the item asked. The table's rows were aluminum 1e-4 flexural, brick 1e-2
to 2e-2, copper 2e-3 flexural, dense concrete 4e-3 to 8e-3, glass 6e-4 to 2e-3, steel 2e-5 to
3e-4 longitudinal, since the flexural column is blank, and wood 4e-3 to 19e-3. The first six came
from T. Irvine, "Damping Properties of Materials", Revision D, 2 July 2010, which prints Tables 2
and 7 of L. Cremer and M. Heckl, Structure-Borne Sound, 1988. The wood row came from I. Bremaud
and others, "Characterisation and Categorisation of the Diversity in Viscoelastic Vibrational
Properties between 98 Wood Types", Annals of Forest Science 69, 2012, pages 373 to 386, whose
abstract gives the loss tangent of 1,792 air-dry specimens along the grain as 4e-3 to 19e-3. The
paper's own tables were closed to the reading, and stone had no row.

The rings and the sheet are read again. Steel and glass hold to the bit, since Materials' rows are
the same ranges and its value for a range is the geometric mean, 7.7e-5 and 1.1e-3. Wood
differs. The theory tests and the sheet take fir, 8e-3 at 450 kilograms a cubic meter, and the oak
board takes oak, 1e-2, where the table had one wood row of 8.7e-3. Each lies inside Bremaud's range
of 4e-3 to 19e-3. No asserted number changed, every test but the cheatsheet check passed as it
stood, and a new test holds steel and glass to the bit and the two woods inside the range. The
sheet is regenerated with fir at 0.008 and its wood durations scaled by 8.72 over 8. Fir rings
about a hundredth as long as steel, as the wood did. No item is disputed.
