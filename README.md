# T5 Complete Tracker (T5CT) — prerelease

T5CT is an automatic tracker for Black Ops 1 Zombies (T5). It keeps Evelyn's mystery box stats and adds live **box cycle**, **drop cycle**, **special round** and **George max** tracking.

It is a fork of [EvelynYuki/BoxAverageTracker](https://github.com/EvelynYuki/BoxAverageTracker). All of Evelyn's box stats are still here, and Black Ops 2 still works for box stats (see [Black Ops 2](#black-ops-2)).

> **Prerelease.** This build was rewritten so that it only reads memory a player could get from their own screen and stats. It is waiting for review before it's offered as a release for competitive runs. See [Competitive rules](#competitive-rules-b2wtf) and [Exactly what memory it reads](#exactly-what-memory-it-reads).

**Download:** [Releases page](https://github.com/CRAFTEDsam/BoxAverageTracker/releases). Unzip it anywhere and run `T5CT.exe`. It needs Windows with .NET Framework 4.7.2 or later, which Windows 10 and 11 already have.

**Bugs:** contact **[CRAFTEDsam](https://github.com/CRAFTEDsam)**. Say which map, what the tracker showed and what really happened. The Game history file from that game helps a lot.

---

## Contents

- [How to use](#how-to-use)
- [Features](#features)
- [Black Ops 2](#black-ops-2)
- [Competitive rules (b2.wtf)](#competitive-rules-b2wtf)
- [Exactly what memory it reads](#exactly-what-memory-it-reads)
- [What it never reads](#what-it-never-reads)
- [Building from source](#building-from-source)
- [Credits](#credits)

---

## How to use

1. **Start the tracker before you load into a map** if you can. Some things can only be known if the tracker saw them happen: the first box spot, the power-on round and strat tester detection. If you open it mid-game, those show as unknown until they happen again.
2. Start Black Ops 1 (Plutonium). The tracker finds the game on its own.
3. Once you have your weapons, click **Finish setup** (top right), or right-click and choose *Setup finished?*.
4. Right-click the window for everything else.

### Colours

| Colour | Means |
|---|---|
| Green | Can be next |
| Red, struck through | Already used this cycle |
| Orange | Active right now: a Fire Sale that's on, or a Death Machine being used. The box spot it's at now. |
| Blue | A George max |
| Purple (Moon) | Box spot locked by a Hacker summon |

### Fixing a mistake by hand

The tracker only counts what it can see from your own screen and stats. If it misses something, you can fix it:

- **Click** a drop icon to add a drop you saw that the tracker didn't (for example, your co-op partner picked it up far away).
- **Double-click** a drop icon to remove the last drop of that type (it wasn't from the cycle).
- **Drop history** (right-click → *Cycle panel options (BO1)* → *Drop history*) lists every counted drop by round. Double-click one to remove it, right-click to add a missed drop before it, or mark a Max Ammo as George's.
- **Special rounds:** use **− / +** to move the last special round.
- **George max:** use **− / +** to move the last George max. Your fix overrides the 4-round gap, in case an earlier one was marked wrong.
- **Moon drops left:** use **− / +** to fix the count.

The cycle rebuilds itself after every fix.

---

## Features

### Box stats (Evelyn's original, BO1 and BO2)

- Box hit averages, current box hits, current trade hits, total trades, and best and worst trades.
- Per-map weapon lists for *Counting...* and *Trading...*, saved in `MapWeapons.txt`. The M72 LAW is off the trade list by default on every map.
- A font setting for every stat, and a *Classic layout* option for Evelyn's original look.
- **How a box hit is counted:**
  1. From the points popup the game shows: −950 for a hit, −10 for a Fire Sale hit, and on Moon −600 / −1200 for Hacker re-spins and summons.
  2. As a backup, Evelyn's original rule on the points total, so a hit isn't missed if a popup is.
- **How a teddy bear is counted:** from its +950 refund. The two checks never count the same hit twice.

### Box cycle (BO1)

- Shows every box spot on the map, and the spots the box can still go to this cycle.
- **Box spots are known for every BO1 map,** including Five, Verrückt and Shi No Numa. The spot is found from **where you are standing when you hit the box**. The box's spot only appears after someone hits it there. After a teddy bear, it just says "Box moved" until the box is hit at its new spot.
- Follows the game's reshuffle rule: when a new cycle starts with the spot the box is leaving, that spot is skipped.
- Fire Sales don't count as box moves.
- The Fire Sale icon turns green (allowed) once the box has moved for the first time.
- **Moon:** Hacker box-lock summons are shown in purple, with the rounds the lock can end on.

### Drop cycle (BO1)

- Shows the powerups still to come in the current cycle as icons.
- **How a pickup is seen.** Each check uses only what appears on your screen or in your points:
  - **Insta-Kill, Double Points, Fire Sale, Death Machine:** the powerup's icon appears on your HUD. If you pick up the same powerup again while it's still running, its timer restarting is noticed too.
  - **Max Ammo:** its "Max Ammo!" text on screen.
  - **Nuke:** its **white screen flash** the moment it's picked up. As a backup, its points popup: +400, or +800 with Double Points. If no Nuke points come within 15 seconds of a flash, the flash was something else (a glitch, a dive) and that Nuke is taken back out.
  - **Carpenter:** its points popup when the boards are finished: +200, or +400 with Double Points.
  - **Backup for every points-based check:** the points total, for when no popup is seen and no zombie was killed in that moment.
- **Drops in the order they were picked up.** The tracker only learns about a drop when someone picks it up, so it never knows when a drop spawned. A drop that someone saw but nobody picked up isn't counted unless you click it. Two cases are put back at the moment of pickup: a Max Ammo you answer the George question about later, and a drop picked up again while its timer was still running (noticed when its icon starts flashing).
- **Game rules built in:**
  - A double drop starts a new cycle.
  - Fire Sale needs the box to have moved.
  - Death Machine needs the power on, or Quick Revive bought in solo.
- **Carpenter:** the game skips Carpenter when fewer than 5 windows are fully torn down. The tracker doesn't read the windows, so it works it out from the drops you see.
  - Carpenter is left off the icon row until it drops, so the other icons are larger. The icons always stay on one line.
  - Once a Carpenter drops, a smaller square Carpenter icon appears at the right end of the same line, centred with the others.
  - Once every other drop is used, the title says **"Next drop: Carpenter or new cycle"**.
  - **A Carpenter's place in the order isn't certain.** It's only seen when its points come, up to about 25 seconds after it was picked up, and other drops can be picked up in between. So the tracker keeps every order it could have come in among those drops. A Carpenter never starts a new cycle by itself to make the drops fit (for example a late Carpenter followed by another one looking like "two Carpenters in a row"). The next drop that doesn't fit sorts it out.
- **Orange while active:** the Fire Sale and Death Machine icons turn orange while they're running. They stay orange even if the cycle ends, and the orange restarts if the same drop is picked up again. A George Death Machine never turns orange.
- **Strat tester mod:** if you spawn with perks, the tracker knows it's the strat tester. The power counts as on from the first round, and Fire Sale is allowed before the box moves.
- **Drops that are not from the cycle are left out automatically:**
  - **Special round Max Ammos:** dogs (Shi No Numa, Der Riese, Kino), monkeys (Ascension).
  - **Five thief drops:** the Max Ammo, Fire Sale and Bonfire Sale he drops.
    - The first Max Ammo after a thief round is his.
    - A Fire Sale is only his if it's picked up within 24 seconds of his Max Ammo, in either order. A Fire Sale after that window is from the cycle.
  - **Der Riese teleporter drops from round 11 on:** picked up at the teleporter drop spot. A late Carpenter there is also treated as the teleporter's.
  - **Kino:** secret room drops.
  - **Ascension:** the rocket's Double Points.
  - **Moon:** the Biodome jump pad drop.
  - **Call of the Dead, George's death drop:**
    - A Wunderwaffe or Death Machine picked up within 27 seconds of a free perk is George's.
    - One free perk claims one Death Machine.
    - Optional question: right-click → *Ask George's or cycle Death Machine*. It's off by default. If you answer "George's" for one Death Machine, any others count as cycle drops.
  - **Call of the Dead:** the Easter egg Wunderwaffe.
  - **Always out:** perk bottles and bonus points never count.
- **The whole game's drops are looked at again at every drop.** Players can pick up any of the drops, or none, so the drops picked up are the game's drops with some left out. The tracker tries every way of splitting all the drops picked up this game into cycles, where no powerup comes twice in a cycle. For each finished cycle it counts the drops that must have dropped but nobody picked up: Insta-Kill, Double Points, Max Ammo and Nuke always drop. Fire Sale and Death Machine are only skipped if their turn came before they were ever allowed (box not moved yet, power off). Once allowed, a skip would need that exact drop to be chosen while one is running, which is far less likely than a drop nobody picked up, so a cycle without them counts them as missed. A Carpenter may have been skipped. When Fire Sale or Death Machine is first allowed partway through a cycle, its turn may already have been skipped, so once everything else is used the title says the next drop "may start a new cycle". The split needing the fewest missed drops is the likeliest, and its last cycle is the one shown in red and green. A new drop can move where earlier cycles started, so the likeliest split can change at every drop until it's right. Splits that tie all count: an icon is green if it can be next in any of them. The status line says when a drop means more drops nobody picked up. Every drop the tracker counted is trusted as a real cycle drop.
- **The 4-drops-a-round limit isn't used to work out the cycle.** Every player knows it, and a drop left on the ground into the next round would make it unreliable.

### George maxes (Call of the Dead)

**No guessing: you decide.** The tracker only asks about a Max Ammo when the game's rules allow George to have given it:

- the power is on (his first max can come 1–3 rounds after it), and
- it's at least 4 rounds since his last max.

Such a Max Ammo is **not** added to the cycle by itself. A box pops up under the drops: *Was it George's?*

- While the box is open, the drop icons stay as they were. Drops that come in the meantime are listed in grey and catch up once you answer.
- Several questions queue up, oldest first.
- **George max:** it counts as George's and stays out of the cycle.
- **Cycle max:** it's added to the cycle in its place in the order.

The George section shows the last George max round, the count, and the rounds the next one can come on, from the game's 1–3 and 4–5 round rules. **Mark George max** is there for a Max you know was George's.

### Special rounds (dogs, monkeys, thief)

- Shows the last special round and the rounds the next one can come on, worked out from the game's rules. It never shows the round the game actually picked.
- **Next special round line:**
  - **4th round after the last one:** once a normal round has started, it says "guaranteed next round". There's no "possible this round" flash first.
  - **Ascension monkeys:** they only come if someone has a perk when the round starts, so "guaranteed" only shows while someone has a perk. Without one it says "possible next round (someone needs a perk)". If you skip a monkey round on purpose with no perks, the tracker marks it at the first round where someone has a perk.
  - **Ascension wording at game start:** "1–3 rounds after power is on and perk is purchased".
- **How a special round is seen:**
  - **Dogs and monkeys:** the special round's fog on your screen. Dogs have a backup, the game's `ai_meleeRange` setting.
  - **Five's thief, several checks:**
    - your gun being taken,
    - a Bonfire Sale picked up,
    - his Fire Sale and Max Ammo picked up together,
    - a round that ends with one kill or none.
- **Auto-add:** if no special round is seen by the 5th round after the last one, the tracker adds one that round. Remove it with **−** if it's wrong.
- **Never within 3 rounds of the last one:** special rounds come 4 or 5 rounds apart, so the tracker never records one by itself in the 3 rounds after the last. Your − / + still can.
- **Five, the kill check:** a thief round has no zombies, so it ends with one kill (the thief) or none, in solo and co-op. If the tracker marked a thief round but the round ends with more than one kill, the thief round is taken back off. Any drops it left out as the thief's go back into the cycle in their place. (It can only check a round it watched from start to end.)

### Moon

- "Teleported this round" and drops left this round (the game's 4 a round, reset by each teleport). Fix it with − / + if it's off (for example a drop from the last round picked up in the next one).
- The first trip from No Man's Land to the Moon doesn't reset drops or count as a teleport.
- Perks bought in No Man's Land don't count as the power being on.

### Game history files

Each game writes a text file to the **Game history** folder next to the exe. It holds:

- drops by round, with George maxes marked,
- the special rounds,
- the box order.

It follows the same rule as the window: only drops someone picked up, and box spots once hit. Only the 2 newest games are kept.

### Save game / Load game

Right-click → *Save game* saves Evelyn's box stats as before, and on Black Ops 1 also everything else the tracker knows about the game: every drop and the cycles worked out from them, the box order, special rounds, George maxes, power and perks, Five's thief rounds and Moon's teleports. The tracker also offers to save when you close it after box hits.

Right-click → *Load game* loads the box stats straight away. If you're already in that game's map, everything else is loaded too; if not, it's loaded as soon as you load into that map. So you can close the tracker mid-game (to update it, say), open it again and carry on where you left off.

**Switching from an older version mid-game:** an older T5CT's *Save game* only has the box stats. But every version writes a **Game history** file during the game (the "Game history" folder next to the exe). Put the new exe in the old tracker's folder (your settings and weapon lists carry over), close the old one, open the new one, then right-click → *Load game history (from an older tracker)...* and pick this game's file. It loads every drop by round (George maxes included), the special rounds and the box order, and works the cycle out from all of it. It asks whether the old tracker was running from the start of the game. Versions before December 23, 2026 never wrote the box order (it says "none yet"): type the spots in under BOX ORDER, one per line, oldest first, before loading the file, or let the box be tracked from the next hit. Do it straight after opening: it replaces what the new tracker has seen since then. The file doesn't hold the power round, strat tester or Five's thief details, so those are picked up again as the game goes on (the power counts as on if a Death Machine has dropped).

### Window

- **Always on top** toggle (on by default).
- The window fits any shape. Drag it tall and narrow, square, or short and wide like a stream banner, and the sections rearrange into columns.
- **The window always hugs what it shows,** with the same border all round, at the size you chose. When you let go after resizing, the spare width or height is trimmed off. When new box spots or drops change what's shown, the window grows or shrinks around them and keeps your size. With *Auto-fit window height* on, the width sets the height. The window never grows taller or wider than your screen; if the content would, it zooms out to fit for as long as that lasts.
- Auto-fit height, *Reset window size*, and a toggle for every section (*Cycle panel options (BO1)*). Hiding a section only hides it: the tracker keeps tracking everything (drops, box order, special rounds, George), so turning a section back on shows the whole game so far.
- **Never put the tracker over any part of the game's HUD on your recording.** The rules forbid covering HUD elements.

### Update check

At startup the tracker asks GitHub for the newest T5CT release. If there's a newer one, **Update available** shows at the top. It never downloads or installs anything by itself. Turn it off with *Check for updates at launch*.

### Co-op link (experimental)

One player hosts, and their partners' trackers show the host's tracker live.

1. Both players join the same VPN (Radmin VPN, ZeroTier, Hamachi...).
2. Optional: both set the same link code (right-click → *Link with co-op partner* → *Set link code...*).
3. The host chooses *Host (share my tracker)*. The partner chooses *Connect to host...* and enters the host's VPN IP.

Partners can click the same fixes as the host. Only tracker data is sent over the link, never anything from or to the game. The default port is 47115 (`LinkPort=` in `ApplicationConfig.txt`).

### Debug: HUD log (BO1, optional, off by default)

Right-click → *Debug: log HUD, points and ammo (BO1)* writes a text log of the same allowed memory listed below, so bugs can be replayed and fixed. It reads nothing extra.

---

## Black Ops 2

When the tracker finds Black Ops 2, it shows **only Evelyn's box stats**, in the T5CT layout:

- the map, the **Finish setup** button, the co-op link status and the update notice,
- box hits, current box and current trade hits, total trades, best and worst trades, and the weapon averages.

The box cycle, drop cycle, special rounds, George, Moon, drop and box history and the colour legend are Black Ops 1 only and are hidden. Box hits and trades are counted the same way as Evelyn's tracker always has for Black Ops 2.

**The co-op link works for Black Ops 2:** a partner's tracker shows the host's box stats live, and switches to the Black Ops 2 layout because the host is on Black Ops 2.

The [memory list below](#exactly-what-memory-it-reads) is for Black Ops 1. For Black Ops 2 the tracker reads only what Evelyn's original BoxAverageTracker reads: the map, game type and start location, whether you're in a game, game time, and each player's points, kills, downs, revives, weapons and ammo.

---

## Competitive rules (b2.wtf)

T5CT is built to follow the competitive rulebook on **[b2.wtf](https://b2.wtf/rules)**, including the [Black Ops 1 high round rules](https://b2.wtf/rules/competitive/high-round/t5). In short, the rules that matter for a tool like this are:

- **No reading information you couldn't otherwise get, and no changing the game.** Memory reading, patching and plugins that do this are not allowed. The only exceptions are features widely accepted as quality of life with no real advantage, and things the rules explicitly allow.
- **No tools that write to game memory** (for example Cheat Engine).
- **No reading player health** (no health bar tools).
- **No event trackers** that count hidden events, such as the events behind a Thundergun fail.
- **No covering any part of the HUD** on your recording.
- **External trackers and timers that don't write to memory are allowed.** BoxAverageTracker (Evelyn's original) is allowed by name.

How T5CT follows those rules:

- **Read-only.** It opens the game with read access only. It never writes to memory, never injects code, never hooks the game's scripts, and never changes game or mod files. No mod or in-game script is needed.
- **Nothing hidden.** Everything it shows is something a player can see on their own screen or work out by hand from it, using the game's public rules:
  - box spots only once hit,
  - drops only once picked up, or once you mark them,
  - special rounds and George maxes only as the range of rounds the rules allow, never the round the game picked,
  - no hidden counters.
- **Only approved memory, enforced in code.** The tracker reads only the memory listed below. Every read goes through one check (`MemoryRules.cs`) that refuses the memory regions that would give hidden information, so no part of the program can read them, even by mistake.

### Reading anything else is against the rules

The list below is the complete set of memory this tracker reads. **Reading any memory other than what is listed here gives information players don't otherwise have, and that is against the b2.wtf competitive rules.** A modified build, fork or any other program that reads more than this list is not T5CT, and runs recorded with such a program **will not be accepted.** If you change the source, keep every read inside this list.

If you ever see T5CT show something you could **not** have worked out yourself from your own screen, report it as a bug right away. That is the most important kind of bug for this project.

**Please note:** each leaderboard's moderators make the final call on what is allowed. Check the current rules on b2.wtf before submitting a run.

---

## Exactly what memory it reads

All addresses are for Black Ops 1 (Plutonium T5). Player 1 is shown. Players 2–4 are the same data at +0x1D28 each.

| What | Address | Why it's not hidden information |
|---|---|---|
| **Map name** | `0x02562950` | The map you loaded. |
| **Game time** (frame count × 50 ms) | `0x01C0488C` | Elapsed time, the same as a game timer. |
| **Points, kills, downs, revives** | `0x01C0A6C8`, `+4`, `+0x1C`, `+0x20` | Shown on the scoreboard. Points also show on screen. |
| **Weapons and ammo** | `0x01C08E80` – `0x01C08F44` | Your guns and ammo, as shown on your HUD. Used for box trades and to see Five's thief take a gun. |
| **On-screen HUD elements** (1024 × 0x84 bytes) | `0x01A565A8` | What is drawn on screen: points popups, powerup icons, the "Max Ammo!" text, the round chalk, the Nuke's white flash. Only their position, size, colour, number and draw type are used. No names are read. |
| **Your position** (x, y, z) | `0x01C089A0 + 0x1C4` | Where you are standing. Used to match a box hit to a box spot, and a pickup to a non-cycle drop spot. |
| **Your perks** | `0x01C08B40 + 0x4FC` | The perk icons on your HUD. Used for power-on, strat tester, free perks and the monkey perk rule. |
| **Your buttons** (held / just pressed) | `0x01C08B40 + 0x1C2C`, `+ 0x1C14` | What you pressed yourself (use button). |
| **Your screen's fog** | `0x0396E664 + 0x50` | The fog you can see on your screen. Each dog and monkey round sets its own fog. On Moon it tells No Man's Land from the Moon. |
| **`ai_meleeRange` setting** | pointer `0x01BF13CC`, value `+0x18` | A game setting that dog rounds change. It's the backup check for dogs. |
| **Your screen's vision set** (colour grading values) | pointer `0x02FF5354`, `+0xC7668`, `+0xC90A8` | The colour tint on your screen. Five's thief round changes it. |

That is the whole list.

## What it never reads

These regions would give information players don't have. Every read is checked against them, and any read that touches one is refused (`MemoryRules.cs`):

| Region | Address | Why it's banned |
|---|---|---|
| Entity list (all 1024 entities) | `0x01A796F8` – `+1024 × 0x34C` | Every zombie, drop, box and enemy on the map: where they are, their health, drops you can't see, the box's real spot. |
| Entity count | `0x01C0314C` | How many entities exist. |
| Config strings (names) | `0x027F7EB6` – `+0x8000` | The names of models and effects, which would identify hidden things. |
| Script strings | pointer `0x03067C00` | The game script's names and values. |
| Objectives | `0x01C0418C` – `+32 × 0x30` | Hidden map markers. |

It also **never reads**:

- player or zombie **health**,
- the game script's variables (for example the real next special round, the real George max, the drop cycle order or how many windows are torn down),
- anything on another player's screen.

---

## Building from source

Open `BoxAverageTracker.sln` in Visual Studio, or run `msbuild BoxAverageTracker.sln /p:Configuration=Release`. It builds `T5CT.exe` and targets .NET Framework 4.7.2.

If you build it yourself, keep every memory read inside [the list above](#exactly-what-memory-it-reads) and leave `MemoryRules.cs` in place. See [Reading anything else is against the rules](#reading-anything-else-is-against-the-rules).

Coming from Box Average Tracker? Put `T5CT.exe` in the same folder and your settings, saved games and weapon lists carry over.

## Credits

- Furret, for making the original.
- [Evelyn](https://github.com/EvelynYuki/BoxAverageTracker), for the box stats tracker this builds on.
- CRAFTEDsam, for T5CT (the BO1 cycle tracking).
