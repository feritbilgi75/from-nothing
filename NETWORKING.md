# Networking

Stack: Netcode for GameObjects **2.13.3**, Unity Transport **2.7.5** (pinned). Protocol version: `ConnectionPayload.CurrentProtocol = 1`.

## Modes
- **Singleplayer** – a host bound to `127.0.0.1:7777` (offline; same authoritative code path as multiplayer).
- **Host** – listens on `0.0.0.0:7777` (LAN / port-forwarded direct connect).
- **Client** – connects to an IPv4 address on port 7777.
- *Planned:* Unity Relay + join codes via Multiplayer Services SDK (needs a Unity Cloud project link – see KNOWN_ISSUES).

## Connection
Payload `{PlayerId, DisplayName, Protocol}` (JSON). Host rejects protocol mismatches with a reason. `PlayerId` is a
persisted GUID (`PlayerIdentity`; `-fnPlayerId` command-line override for local multi-instance tests). Duplicate live ids
receive a suffix. Player records (inventory, last position) are keyed by `PlayerId`, so a reconnecting player gets their
own inventory and position back within the host's session.

## Authority
| Mutation | Client sends | Host validates |
|---|---|---|
| Gather | node id, chunk, hotbar slot | node exists in generated data, not depleted, reach from host-side position, tool in that slot, rate limit, yields fit |
| Move/split item | slot indices, amount | bounds, all-or-nothing container ops |
| Craft | recipe index | recipe exists, inputs present, outputs fit (atomic) |
| Movement | owner-authoritative NetworkTransform | reach checks use the host's copy of the transform (KNOWN_ISSUES: no speed validation yet) |

## Replication
- `WorldSync` NetworkVariables: seed, generator version, world/chunk size, abundance, spawn point, world time.
  Clients regenerate terrain locally – terrain is never sent.
- Node modifications: snapshot RPC batches (1500 nodes) to late joiners + per-change delta RPC to clients.
- Inventory: full 32-slot snapshot RPC to the owner after each authoritative change.
- Cosmetic: swing animation relayed to non-owners.

Industrial state replication (Phase 4+) will send authoritative machine/network state at simulation-tick granularity and
reconstruct item motion on clients; individual conveyor items will never be replicated per frame.

## Verification (2026-12-11)
Editor host (loaded world, port 7777) + macOS development build client (`-fnJoin 127.0.0.1 -fnPlayerId test-client-2`):
- client approved with its own stable identity; host sees 2 connected clients and both player records;
- late-join snapshot delivered all 7 existing structures; a structure placed live by the host replicated immediately (#8);
- client screenshot shows host-built structures and the host's animated avatar with name tag.
Not yet tested: client-initiated building/gathering over the network, reconnection, >2 players, bandwidth profiling.
