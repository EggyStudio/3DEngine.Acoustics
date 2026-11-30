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

## Replies
