---
layer: release
status: living
---
# Unity.Rea.Chain — Release charter

> The one finish line this repo is working toward. Every open ticket in this repo sits under one of the epics
> below, and every epic is part of the milestone. Work that does not fit is out of scope until this milestone is
> reached (owner, 2026-11-27, MAT-T319).

## 1. What this is
A Unity 6 rebuild of the 2005 VB.NET / DirectX 9 *Chain Game* (itself a port of Philip Winston's 2000 *Elastic Trail*): a mouse-steered angel swings a spiked mace on a spring chain against a homing flock (BIBLE).

## 2. The milestone: Unity.Rea.Chain faithful port {#milestone}
- **Milestone:** MS-58, "Unity.Rea.Chain faithful playable port"
- **Published means:** one Release Windows player at `<Release folder>\Unity.Rea.Chain\`
  (internal; not on a store).
- **The natural stopping point:** the port is already built; this milestone confirms it as a deployed, playable,
  bug-fixed Release player that plays as the original did, then stops. Owner rule: resurrect the original
  faithfully, fix bugs only, never change the gameplay.

## 3. Done when (acceptance checks)
1. build — `run.ps1 -Redeploy` (or /release) builds the Release Windows player clean on main.
2. exists — `<Release folder>\Unity.Rea.Chain` holds a player that launches.
3. signoff — the owner plays the Release player end to end: fly, swing, grapple and throw enemies, take hits, game over and auto-reset.

## 4. Epics, in priority order
| Priority | Epic (ticket) | What it delivers | Features |
|---|---|---|---|
| 900 | U.CHN-T120 Faithful port | Confirmed bugs fixed, a recorded Release play-through | U.CHN-T121 Port bug fixes (990), U.CHN-T122 Release play-through (980) |
| 800 | U.CHN-T123 Windows release | Release player deployed, owner sign-off | U.CHN-T124 Release player deployed (890), U.CHN-T125 Owner sign-off (880) |

## 5. Out of scope (not before this milestone)
Nothing is merely deferred: MS-58 is the finished product (`docs/SPEC.md` §7). The permanent exclusions (any gameplay
change, the data-option spikes, mobile, console and store builds) are on the spec's **Never in the product** list, §2.2.

## 6. Current verified state
- Every row of RECONSTRUCTION is **ported**; nothing missing or partial, and a capture-enabled scripted play-through covers the whole path (docs/demo).
- Exhaustive bughunt U.CHN-T111 landed (a63fae1, 4c9498f).
- The shared run menu deploys one flat Release player to `<Release folder>\Unity.Rea.Chain` (da7336d, MAT-T311; Release-only since MAT-T550); it has not been redeployed there yet. The old C:\Apps\Unity.Chain and C:\Apps\Unity.Rea.Chain players are gone.

## 7. Decision record
- 2026-11-27 — charter drafted from README/BIBLE/RECONSTRUCTION/tickets; Legion vote: Approve, plurality quorum reached, 7/9 voters answered, all Approve; no dissent (the rest had no provider key).
- Triage: 3 open -> done 0, duplicate 0, wont-do 0, kept 3 (U.CHN-T115 bughunt reworded to a bounded task); new tasks 2 (Release play-through, owner sign-off).
- 2026-11-30 — MAT-T360 consolidation: 11 open → done 0, superseded 0, wont-do 0, kept 11; spec: built 40, active 6,
  next milestones 0 stories (MS-58 is the finished product). The complete product is in `docs/SPEC.md` (MAT-T379).