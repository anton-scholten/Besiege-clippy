# Tip files

Plain text, one tip per line. Edit any of these and hit **Reload pack + tips** in
the assistant's options panel — no rebuild, no restart.

```
# a comment

@mood = idea                     default mood for the lines below
@topics = fire                   default topics for the lines below

Space starts and stops the simulation.
alert | Brace it before you add more blocks.
+fire | Burning blocks keep burning until they are destroyed.
alert+fire | Your machine is on fire.
```

- `mood | text` — one of `idle talk greet idea alert celebrate sad think leave`.
- `+topic | text` — tag without changing the mood.
- `mood+topic+topic | text` — both.
- `\n` in the text becomes a line break.
- A `|` in ordinary prose is left alone: the part before it is only treated as a
  prefix when it really parses as moods and topics.

## Idle pools

`mainmenu.txt`, `levelselect.txt`, `builder.txt`, `simulation.txt` — one per
place you can be, drawn from on a timer. Each pool is a shuffle bag, so you see
all of it before anything repeats.

## Event pools

`events.txt` is split into `[sections]` named after the event that triggers them.
Delete a section to silence that event. Each event is rate-limited to once every
30 seconds.

| Section | Fires when |
| --- | --- |
| `level.enter` | a level loads |
| `simulation.start` / `simulation.stop` | simulation toggled |
| `machine.destroyed` | your machine is destroyed |
| `machine.loaded` / `machine.saved` | machine loaded or saved |
| `block.first` / `block.milestone` | first block placed / every 75th |
| `machine.fire` | a block on your machine catches fire |
| `level.fire` | something in the level catches fire |
| `npc.died` | a villager, animal or soldier is killed |
| `player.join` / `player.leave` | multiplayer |

## Topics: tips that follow what you're doing

Things that happen raise a **topic**, and a tip tagged with (or simply mentioning)
that topic becomes much likelier to be the next one shown. Interest decays with a
50-second half-life, so it fades instead of sticking.

| Topic | Raised by |
| --- | --- |
| `block:<name>` | placing a block, e.g. `block:Flamethrower` |
| `fire` | a block on your machine, or a level object, catching fire |
| `damage` | your machine shedding blocks mid-run |
| `destruction` | your machine destroyed, or a level object destroyed |
| `npc` | a villager, animal or soldier killed |
| `machine`, `level` | which of the two the above happened to |
| `entity:<name>` | a specific level object destroyed |

**Block topics match tips that merely name the block.** A tip reading *"The PIN
BLOCK freezes blocks in place"* is automatically relevant when a pin block is
placed — no tag needed. That is why the tips that shipped before this feature
became context-aware without being rewritten.

The bias is deliberately not absolute: about three times in four a relevant tip
jumps the queue, otherwise the normal shuffle order wins. An assistant that
comments on every single thing you do is worse than one that sometimes does.

Fire, casualties and mid-run damage are **polled**, twice a second while
simulating, because the mod loader has no events for them. In levels that do not
expose their objects the machine-side checks still work and the level-side ones
quietly switch off.
