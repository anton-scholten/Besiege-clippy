# Tip files

Plain text, one tip per line. Edit any of these and hit the **reload arrow** in
the options window's top bar — no rebuild, no restart.

```
# a comment

@mood = idea                     default mood for the lines below
@topics = fire                   default topics for the lines below

[key:General/Simulation] starts and stops the simulation.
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

## Names of blocks and features

**Write them in capitals and they come out in Besiege's tooltip green** — the
same colour the game puts a block's name in at the top of its tooltip.

```
FLAME THROWERS burn for ten seconds and then they are done.
With ADVANCED BUILDING on: 1 TRANSLATE, 2 ROTATE, 3 SCALE.
```

No syntax for this: a run of capitalised words *is* the mark, which is how the
tips were already written and how the game writes them itself. A word has to be
two letters or more to count, so "A DECOUPLER splits your machine" paints the
decoupler and leaves the article alone, and an "I" in prose stays prose.

## Keys

Never write a key by hand. `[key:Category/Entry]` is replaced with whatever is
**actually bound** at the moment the tip is shown, and drawn in a box like the
one Besiege puts around a key in a block's tooltip.

```
Hold [key:Building/Rotate] to rotate a block, [key:Building/Flip] to flip it.
[keys:Building/DeleteBlock] removes the block under the cursor.
Press [key:mod/toggle-assistant] to send me away.
```

- `[key:…]` — the first binding. `Ctrl+Z` renders as two boxes joined by a `+`.
- `[keys:…]` — every alternative, e.g. `Del / X`.
- `mod/<name>` — a key belonging to a mod, including this one's own
  `toggle-assistant` and `assistant-next-tip`.
- The category may be left off (`[key:Flip]`); categories are searched in the
  order General, Building, AdvancedBuilding, Blocks, LevelEditor. Spell it out
  when a name appears in more than one — `Rotate` is in three.

Categories and entry names are exactly the ones in Besiege's own
`Besiege_Data/Controls.xml`, which is the file the controls screen writes. Open
it to find the name of anything not listed here. `tools/run-tests.sh` checks
every reference in these files against it, so a name that does not exist is
caught before you see it in game.

A binding the player has cleared prints *unbound*, and one that cannot be
resolved at all prints its own name — both are visible rather than silent.

## Idle pools

`mainmenu.txt`, `levelselect.txt`, `builder.txt`, `simulation.txt` — one per
place you can be, drawn from on a timer. Each pool is a shuffle bag, so you see
all of it before anything repeats.

## Island pools

`islands.txt` holds one `[section]` per island, and about one idle tip in four
comes from the island you are standing on instead of the pool for what you are
doing — the weather on Ipsilon, the cold on Valfross. Delete a section and that
island simply stops being remarked on.

| Section | Levels |
| --- | --- |
| `ipsilon` | 1–15 |
| `tolbrynd` | 16–34 |
| `valfross` | 35–44 |
| `krolmar` | 45–55 |
| `splinteredsea` | 56–70 |
| `space` | 71–82 |

Each island's level select counts as being on it too. Sandboxes, multiplayer,
the title screen and custom levels are nowhere in particular, and get no island
tips at all.

The level ranges are not guesswork: each island's level select scene holds a
button per level named `ZONE 12`, and the four of them were read out of the game
to build the table. `GameContext.IslandFor` is where it lives.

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
| `godtool.*` | a god tool is switched on — see below |
| `time.slow` | the time slider is pulled into slow motion |
| `level.long` | another ten minutes on the same campaign level |

One section per god tool, named after the tool rather than the button:

| Section | Tool |
| --- | --- |
| `godtool.pyro` | fire on click |
| `godtool.grab` | drag mode, the god hand |
| `godtool.invincible` | invincibility |
| `godtool.ammo` / `godtool.fuel` | infinite ammo / fuel |
| `godtool.zerog` | zero gravity |
| `godtool.cannonballs` | explosive cannonballs |
| `godtool.nofire` | fire disabled |
| `godtool.explode` | explode on click |
| `godtool.nobounds` | bounds removed |

These last three groups are things you do **on purpose**, so unlike the rest they
only speak up about 60% of the time — an assistant that remarks on every touch of
the time slider is the thing everyone hated about the original. Slow motion is
also ignored while the slider is in auto mode, because that is the game slowing
itself down, not you. Only the numbered campaign scenes count as a level you can
be stuck on; a sandbox is not somewhere you get stuck.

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
| `godtools` | any god tool switched on |
| `pyro`, `godhand`, `invincible`, `ammo`, `fuel`, `gravity`, `cannonballs`, `fireproof`, `explode`, `bounds` | that particular tool |
| `slowmotion` | time pulled below normal speed |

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
