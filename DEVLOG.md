# Acoustics devlog

What landed in Acoustics, by day and newest first, with the pictures taken on the way, the captures
the repository keeps under `.github/assets`. A line under Done names the item of .github/REVIEW.md
or .github/REVIEW-ARCHIVE.md and the commit that closed it.

## 2026-11-30

Commits that day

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
