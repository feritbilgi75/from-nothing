# Save format

**Status: Not started (Phase 2).** Design commitments already reflected in code:
- Base world = `(seed, generatorVersion)`; save stores only modifications (`WorldStateStore` entries keyed by stable
  feature id, with kind and chunk), constructed entities and players.
- Items persisted by stable string id (`ItemDefinition.Id`), never by runtime index.
- Players keyed by persistent `PlayerId`.
- Planned file layout: `<persistentDataPath>/Worlds/<worldId>/world.json` (+ `world.json.bak`), schema version field,
  atomic write (temp file + replace), checksum, migration table per schema version.
