# Save format (schema 1) — Implemented & tested

Location: `<Application.persistentDataPath>/Worlds/<worldId>/`
- `world.fnsave` — envelope `{Format, SchemaVersion, Sha256, Payload}`; payload is `WorldSave` JSON.
- `world.fnsave.bak` — previous save (created by atomic `File.Replace`).
- `meta.json` — preview for the world list (never trusted for gameplay).

`WorldSave` contains: world id/name, seed (string), generator version, settings (difficulty, abundance, size), world time,
play time, unlocked technologies, obtained-item counters, factory stats, world-node modifications (`NodeSave`: id, health,
depleted, depletedAt, kind, species, chunk), every placed entity (`EntitySave`: definition id, origin, rotation, visual
position, input/output stacks by stable item id, selected/active recipe ids, progress, enabled, fuel, belt items, timers,
battery charge, fluid amounts/types, deposit id, controller rule), next entity id, goal flag and players (stable id, name,
position, yaw, inventory, vitals).

Rules: stable string ids only; ulongs as strings; snapshot taken on the main thread between simulation ticks; graphs are
rebuilt after load before the first tick. Corrupted primary → backup; newer schema → refused safely; older → `SaveMigrations`.
Autosave every 5 minutes, on F5 (host), on leaving the world and on application quit.
