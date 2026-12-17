# Changelog

## Unreleased

- Licensed under GPL-3.0. The PB terminal shows a credit line with a link to this repo.
- EMCON now goes fully quiet by default: `Radio=DARK` switches radio broadcasting off, and `Beacons=OFF` switches beacons off, so only laser links carry the mesh. Grids set up with an older copy keep their own `Radio=` value.
- Setup warnings when `Radio=DARK` and the grid has no laser antenna, or no laser link up.
- README: lasers recommended for every permanent link, radio for a small bubble around a station. New section on relays on other factions' stations.

## 2.1.0

- Current build: mesh, ISR, dashboards, EMCON, COMSEC.
