# T5 Complete Tracker (T5CT) v0.9 beta

T5CT is an automatic tracker for Black Ops 1 Zombies (T5): mystery box stats plus live **box cycle**, **drop cycle** and **George max** tracking for Black Ops 1.

This is a fork of [EvelynYuki/BoxAverageTracker](https://github.com/EvelynYuki/BoxAverageTracker). All of Evelyn's box stats are still here (including her Black Ops 2 support); the cycle tracking for BO1 is new.

## [DOWNLOAD (v0.9 beta)](https://github.com/CRAFTEDsam/BoxAverageTracker/releases/download/v0.9-beta/T5CT.zip)

Unzip it anywhere and run `T5CT.exe`. Windows with .NET Framework 4.7.2 or later (already on Windows 10 and 11).

**Bugs or errors:** this is a beta. To report a bug or an error, contact **[CRAFTEDsam](https://github.com/CRAFTEDsam)**. Say which map, what the tracker showed and what actually happened; the Game history file from that game helps a lot.

---

## How to use

1. Start the tracker **before** loading into a map if you can. A few things (the first box spot, the power-on round, strat tester detection) can only be known if the tracker saw them happen. Opened mid-game, those show as unknown until they happen again.
2. Start Black Ops 1 (Steam or the competitive launcher). The tracker finds the game on its own.
3. Once you have your weapons, click **Finish setup** (top right) or right-click → *Setup finished?*.
4. Right-click the window for everything else.

### Colours

| Colour | Means |
|---|---|
| Green | Can be next |
| Red, struck through | Already used this cycle |
| Orange | Here now (box or Pack-a-Punch), or active right now: a Death Machine being held, or a Fire Sale that's on |
| Blue | A George max |
| Orange "(here)" | Where the box is (only once it has been hit there), and where Pack-a-Punch was last seen (only once a player has been near it, or you clicked it) |
| Purple (Moon) | Box spot locked by a Hacker summon |

### Fixing a mistake by hand

- **Click** a drop icon: you saw that drop but the tracker didn't (too far away). It's counted.
- **Double-click** a drop icon: remove the last drop of that type (it wasn't from the cycle).
- **Click** a Pack-a-Punch spot (Call of the Dead): you saw it there (for example the lighthouse beam pointing at it). The tracker always shows when it's moving and when it has landed (you hear both), but only shows *where* it landed once a player could have seen it, since the lighthouse beam can't be seen from everywhere.
- **Drop history** (right-click → *Cycle panel options (BO1)* → *Drop history*): every counted drop by round. Double-click one to remove it, right-click to add a missed drop before it, or mark a Max Ammo as George's.
- **Moon drops left**: the − / + buttons fix the count if a drop was missed or counted twice.

The cycle rebuilds itself after every fix.

---

## Features

### Box stats (Evelyn's original, BO1 and BO2)
- Box hit averages, current box hits, current trade hits, total trades, best and worst trades.
- Per-map weapon lists for *Counting...* and *Trading...* (saved in `MapWeapons.txt`).
- Individual fonts for every stat, and a *Classic layout* option for Evelyn's original look.

### Box cycle (BO1)
- Every box spot for the map, with the spots the box can still go to this cycle.
- The box's spot is only shown **after it has been hit there**. After a teddy bear it just says "Box moved" until someone hits the box at its new spot.
- Follows the game's reshuffle rule: when a new cycle starts with the spot the box is leaving, that spot is skipped.
- Fire Sales don't count as box moves.
- Moon: Hacker box-lock summons shown in purple.

### Drop cycle (BO1)
- The powerups still to come in the current cycle, as icons, with the per-round drop limit (4 a round, 3 on Der Riese).
- A drop counts when a player was near it (128 units), picked it up, or you clicked it. A drop that times out with nobody near is ignored, as if it never dropped.
- Drops that never come from the cycle are left out automatically:
  - perk bottles, Bonfire Sales, bonus points
  - special round drops: dog rounds (Shi No Numa, Der Riese, Kino), monkey rounds (Ascension), thief rounds (Five)
  - Der Riese teleporter drops from round 11 on
  - Kino secret-room drops (by their 4 fixed spots)
  - the Ascension rocket Double Points
  - Moon: QED drops, Hacker swaps and the Biodome jump pad powerup
  - Shangri-La monkeys changing a drop (it counts as what it first dropped as)
  - Call of the Dead: George's death drop (Wunderwaffe / Death Machine with its perk bottle) and the Easter egg Wunderwaffe
- Game rules built in: a double drop starts a new cycle, Fire Sale needs the box to have moved, and Death Machine needs power (or Quick Revive bought in solo).
- **Drops in the order they spawned:** a drop that is noticed late (for example one far away that you pick up after a later drop) is put back at its place in the order. So Nuke, a Double Points far away, then another Nuke reads as one cycle ending and the next starting, not as a double Nuke.
- **Carpenters, automatically** (every map): the game skips Carpenter when fewer than 5 windows are fully torn down. The tracker doesn't read the windows (you can't see them all in game), so it works it out from the drops you see:
  - Until a Carpenter drops this cycle, its icon is faded green: it may or may not come.
  - Once every other drop is used, the title says **"Next drop: Carpenter or new cycle"**. A Carpenter then means it was in this cycle; anything else starts a new cycle and shows it was skipped.
- **Strat tester** detection: power on at the start plus a Fire Sale before the box moved means Fire Sale is allowed for that game.
- Corrects itself when drops stop lining up (for example after a missed drop).

### George maxes (Call of the Dead)
No guessing: **you decide.** The tracker only asks about a Max Ammo when the game's rules allow George to have given it, which you can tell in game:
- the power is on (his first can come 1–3 rounds after it),
- George is on the map that round (or was, earlier in the same round),
- and it's at least 4 rounds since his last max.

Such a Max Ammo is **not** added to the cycle on its own. A box pops up under the drops: *Max Ammo with George on the map (round N). Was it George's?* While the box is open, the drop icons stay as they were; drops that come in the meantime are listed under them in grey (*Since then: Nuke, Insta-Kill*), and the icons catch up once you answer. Every other Max Ammo counts in the cycle straight away (before power, in rounds without George, or within 3 rounds of his last max). If a Max Ammo was already used this cycle, a second one isn't taken as proof of a new cycle: the tracker keeps both possibilities and the next drops settle it.
- **George max:** it's counted as George's and stays out of the cycle. Any other open question within 3 rounds of it is counted as a cycle max.
- **Cycle max:** it's added to the drop cycle, in its place in the order (even if other drops came before you answered).
- **Fixing a mistake:** the **− / +** next to *Last George max* moves your last George max a round earlier or later (always kept 4+ rounds from the one before). If you answered *Cycle max* for what was really George's, double-click the Max Ammo icon to take that Max back out of the cycle. If you answered *George max* for a cycle Max, the cycle sorts itself out within a drop or two.

If several come before you answer, they queue up oldest first. The George section shows the last George max round, the count, and the rounds the next one can come on (from the game's 1–3 / 4–5 round rules). **Mark George max** is still there for a Max you know was George's.

### Other map features (BO1)
- **Special rounds**: last dog / monkey / thief round and the rounds the next one can come on, from the game's rules (never the real value).
- **Call of the Dead Pack-a-Punch**: its spot (orange while there, grey while moving).
- **Moon**: "teleported this round" and drops left this round.

### Game history files
Each game writes a text file to the **Game history** folder next to the exe: drops by round (George maxes marked), the special rounds (dog / monkey / thief; their drops are left out of the drop list) and the box order. Same rule as the window: only drops someone saw, and box spots once hit. Only the 2 newest games are kept: starting a third deletes the oldest.

### Layout
- The window fits any shape. Drag it tall and narrow, square, or short and wide like a stream banner, and the sections rearrange into columns.
- Auto-fit height, *Reset window size*, and a toggle for every section (*Cycle panel options (BO1)*).

### Update check
When it starts, the tracker asks GitHub for the newest T5CT release. If there's a newer one, a green **Update available: vX.Y** shows at the top; click it to open the release page. It never downloads or installs anything on its own. Turn it off with *Check for updates at launch* in the menu.

### Co-op link (experimental)
One player hosts, and their partners' trackers show the host's numbers live, like LiveSplit's linked timers.
1. Both players join the same VPN (Radmin VPN, ZeroTier, Hamachi...).
2. Recommended: both set the same code (right-click → *Link with co-op partner* → *Set link code...*).
3. Host: *Link with co-op partner* → *Host (share my tracker)*. Allow it through the firewall on private networks.
4. Partner: *Link with co-op partner* → *Connect to host...* and enter the host's VPN IP.

A partner can click anything the host's tracker shows, as if it were their own: drop icons (click / double-click), Pack-a-Punch spots, the *George max / Cycle max* question, the George − / +, Moon's drops left − / +, the drop history and *Finish setup*. Each click goes to the host's tracker, which does it and sends the result to everyone. What each player sees still follows their own menu choices. Only those clicks are accepted, and nothing sent over the link can touch the game. The host's tracker shows *Linked to N Partners*. The host's tracker takes it only while that same question is still open, and nothing sent over the link can touch the game. The default port is 47115 (`LinkPort=` in `ApplicationConfig.txt`).

---

## Does it break competitive rules?

**T5CT is built so that it shouldn't.** Two things matter: *how* it gets its information, and *what* it shows you.

### How it works
- **It only reads the game's memory, from outside the game,** the same way Evelyn's original tracker and most speedrun tools (LiveSplit autosplitters) do. It opens the game with read-only access.
- **It never writes to the game,** never injects code, never hooks into the game's scripts, and never changes any game or mod files.
- **No mod or in-game script is needed.** Your game stays exactly as it is.

### What it shows
The rule everything follows: **the tracker only shows what a player could work out by hand from what they see and hear in game, plus the game's own rules.** It never shows hidden information. For example:
- **Box:** the box's spot only appears after someone hits it there. After a teddy bear, the new spot stays hidden until it's hit.
- **Drops:** a drop only counts if a player was near it on the same floor (one on the floor below or above, or under the map, doesn't count even if you stand right over it), picked it up, or you marked it. A drop that spawned and timed out where nobody could see it is ignored, exactly as if you'd never known about it.
- **George maxes:** the tracker never reads which Max was George's from the game. (Tools that hook into the game's scripts can, which shows information players don't have.) It only asks about a Max Ammo when George is on the map and his rules allow one, which you can see in game, and **you** decide whether it was George's.
- **Special rounds and George's next max:** shown as the range the game's rules allow, never the real round the game picked.
- **No hidden counters:** no number you couldn't keep yourself.
- **Game history file:** follows the same rule.

If you ever see the tracker show something you could **not** have worked out yourself, please report it as a bug. That is the most important kind of bug for this project.

**Please note:** each leaderboard and its moderators decide what is allowed in a run. This tracker is designed to stay within the usual rules for external, read-only tools, but check with the leaderboard you submit to before using it in a run.

---

## Debug: entity log (BO1)
Right-click → *Debug: log entities (BO1)* writes `EntityLog_<date>.txt` next to the tracker: the drops it counted (`DROP-COUNTED`), drops nobody saw (`DROP-UNNOTICED`), other map entities. It only reads memory. Send it with any bug report. In co-op it needs to run on the host's PC.

## Building from source
Open `BoxAverageTracker.sln` in Visual Studio (or run `msbuild BoxAverageTracker.sln /p:Configuration=Release`); it builds `T5CT.exe`. Targets .NET Framework 4.7.2.

Coming from Box Average Tracker? Put `T5CT.exe` in the same folder and your settings, saved games and weapon lists carry over.

## Credits
- Furret for making the original.
- [Evelyn](https://github.com/EvelynYuki/BoxAverageTracker) for the box stats tracker this builds on.
- CRAFTEDsam for T5CT (the BO1 cycle tracking).
