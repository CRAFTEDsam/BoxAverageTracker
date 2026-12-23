# Box Average Tracker — BO1 cycle tracking: tester guide

Thanks for testing. This build adds live **box cycle**, **drop cycle** and map-specific tracking for **Black Ops 1 Zombies** on top of Evelyn's Box Average Tracker.

**The one rule everything follows:** the tracker only ever shows what a player could work out by hand from what they see in game plus the game's own rules. It never shows hidden information. If you ever see it tell you something you could **not** have worked out yourself, that is the most important bug to report.

The app only reads game memory (like Evelyn's tracker). It does not change any game files or scripts.

---

## Setup

1. Download the latest build: GitHub → CRAFTEDsam/BoxAverageTracker → **Actions** → newest **build-exe** run → **Artifacts** → *BoxAverageTracker*. Unzip it anywhere.
2. Start Black Ops 1 (Steam or the competitive launcher), then start `BoxAverageTracker.exe`.
3. Right-click the window for every option. Useful ones:
   - **Show box cycle (BO1)** / **Show drop cycle (BO1)**: both on by default.
   - **Cycle panel options (BO1)**: toggles for each part, auto-fit window height, reset window size, colour legend, classic layout.
   - **Debug: log entities (BO1)**: writes an `EntityLog_<date>.txt` next to the exe. **Please turn this on for every test** and send the log with your report. Each drop the tracker counts shows as `DROP-COUNTED`, and one nobody was near as `DROP-UNNOTICED` with the nearest player's distance.
4. Open the tracker **before** loading into the map if you can. Some things (the first box cycle, power round, Quick Revive bought) can only be known if the app saw them happen.

### Colours

| Colour | Means |
|---|---|
| Green | Can be next |
| Orange | Here now (box), or active right now: a Death Machine being held, or a Fire Sale that's on |
| Red, struck through | Already used this cycle |
| Orange "(here)" | Where the box is (only once it has been hit there) |
| Purple (Moon only) | Box spot locked by a Hacker summon |

---

## What to test

### All maps

**Window / UI**
- [ ] Opens at a readable default size; height fits the sections shown.
- [ ] Dragging the width zooms everything; dragging the height turns auto-fit off; *Reset window size* brings it back.
- [ ] **Any shape:** once auto-fit is off (drag the height), the sections rearrange into columns to fill the window. Try a tall narrow window (one column), a square one (2–3 columns) and a short wide one like a stream banner (one row, sections side by side). The text should be as big as the shape allows, nothing cut off. Turning auto-fit back on returns to one column.
- [ ] Each toggle in *Cycle panel options* hides/shows its part and is remembered after restarting the app.
- [ ] *Classic layout* brings back Evelyn's original stats with her per-stat fonts.

**Weapons per map**
- [ ] Change weapons in *Counting...* / *Trading...*, restart the app, load the same map: your choices are kept (`MapWeapons.txt`).
- [ ] *Reset this map's weapons to default* restores the built-in list.

**Box cycle**
- [ ] Every spot is always listed. Spot names are correct for the map (write down where the box actually is).
- [ ] The box's location is **only shown after it has been hit there**: at the start it says "Box location unknown / Hit the box to start tracking".
- [ ] Once hit, the title says "Box at …" and that spot shows as an orange **(here)** chip, not red.
- [ ] After a teddy bear: the section just says "Box moved", the spot it left turns red, and nothing shows where it went until someone hits the box at its new spot. **If the new location shows before anyone has hit the box there, report it.**
- [ ] The first cycle can start anywhere, so early on many spots stay green. That is expected. It should narrow down as the box moves.
- [ ] "Next move may start a new cycle" appears when it should.
- [ ] Fire Sale does not count as a box move.

**Drop cycle**
- [ ] Every cycle drop appears, including one you pick up the instant it spawns (e.g. a drop spawning inside you).
- [ ] Drops that are **not** from the cycle are left out: special round Max Ammos, perk bottles, etc.
- [ ] **Late pickup:** get a drop near you, leave a different one far away, get another near you, then go pick up the far one. The far one should go in between (check the drop history), not after.
- [ ] **Call of the Dead, question open:** the drop icons and title don't change; each drop since shows under them in grey, in order ("Since then: …"). Answer, and the grey line goes and the icons show the updated cycle.
- [ ] **Call of the Dead, two Max Ammos in a cycle:** the second counts with no question box, and the title doesn't jump to a confirmed new cycle; the next few drops settle whether a new cycle started.
- [ ] **Carpenter (automatic):** no toggle. Carpenter is faded green until one drops this cycle (then red). With every other drop used, the title says "Next drop: Carpenter or new cycle". A Carpenter drop is counted on its own. In a game where Carpenter is skipped (keep windows boarded), the next cycle should still start correctly.
- [ ] **Fire Sale and Death Machine are orange only while active** (a Fire Sale on, a Death Machine being held), whatever the cycle says, red or green otherwise. A skip they cause is not modelled: the cycle corrects itself a few drops later.
- [ ] Death Machine before power: **co-op** → never allowed; **solo** → only allowed once Quick Revive has been bought. After power → allowed.
- [ ] **Unseen drops stay hidden.** A drop only appears on the tracker once a player has been near it (roughly the same area) or picked it up. Test: get a Nuke far from other zombies, or let a drop spawn on the other side of the map and despawn without anyone going near it. The tracker must **not** show it (no chip change, no "Last:" line). "Near" means within 192 game units (1 unit ≈ 1 inch, so about 4.9 m), measured from your feet to the drop's centre.
- [ ] **Finish setup button** on the same line as the map name, on the right: orange "Finish setup" until pressed, then green "Setup finished ✓". Pressing again undoes it. It stays in step with *Setup finished?* in the right-click menu.
- [ ] All 7 drop icons fit on one line, with Carpenter last.
- [ ] **Drops are coloured icons** (skull = Insta-Kill, metal x2 = Double Points, ammo can = Max Ammo, aerial bomb = Nuke, claw hammer = Carpenter, red SALE tag = Fire Sale, rotary gun = Death Machine). The chip's tint and outline show the state (green / orange / red). Hover one to see its name. Used ones are dimmed and crossed out.
- [ ] **Marking a drop you saw from far away:** **single-click that powerup's icon** (the cursor turns into a hand). It is counted a moment after the click (the app waits to see if it's a double-click). Works for Carpenter too. Only mark drops from the cycle. Check the drop isn't counted twice if someone then walks up to it.
- [ ] **Removing a drop:** **double-click a powerup's icon** to take its most recent counted drop out of the cycle. Works even if other drops came after it: the cycle is rebuilt as if it was never seen. Use it for a drop the tracker wrongly counted or a mark you got wrong.
- [ ] After a drop nobody saw, the tracker may become less certain (more green chips) when a later drop doesn't fit. That is expected: it allows for one missed drop, like a player would. It should settle again within a few drops, not stay all green.
- [ ] **Mods that change drops** (for example removing Carpenter / Death Machine / Fire Sale) change the game's rules, and the tracker can't see them. It will keep assuming the removed ones are still in the cycle and treat their absence as missed drops. Fine as a stress test, but note it in the report.
- [ ] The "Next drop: new cycle / this cycle" title is right.

**Co-op link** (if you have a partner)
- [ ] *Link with co-op partner → Host* on one PC, *Connect to host...* (host's VPN IP) on the other. The partner sees the host's panels.
- [ ] *Disconnect* returns the partner to their own tracking.

### Call of the Dead

- [ ] **George max question:** only for a Max Ammo when power is on, George is on the map that round (or was earlier that round), and it's 4+ rounds since his last max. Any other Max Ammo goes straight into the cycle. Answering *George max* also turns any other open question within 3 rounds into a cycle max.
- [ ] **Box names:** Power, Lighthouse, Mule Kick, PHD, Stamin-Up, Spawn.
- [ ] **George section:**
  - "George" title with the whole game's George max count ("2 GM's") on the right of the same line; rows: last George max, next George max (rounds like "28, 29+"; "possible this round" from the first round it can unlock; "guaranteed from shocked kills" from the last, since it must have unlocked by then).
  - George's own Wunderwaffe / Death Machine drop (with a perk bottle) is left out. Picking up a Wunderwaffe (George's or the Easter egg's) must **not** make Death Machine show as not allowed: the game uses the Death Machine model for the Wunderwaffe powerup, so watch for this.
- [ ] **Easter egg Wunderwaffe**: if you finish the egg, its reward (at its fixed spot by the metal door) should be left out.

### Shi No Numa, Der Riese, Kino — dog rounds
- [ ] Dog round Max Ammo is left out and counted as a special max.
- [ ] Last dog round and next dog round ("round 5, 6 or 7", then "every 4 or 5") are right.
- [ ] **Der Riese:** teleporter dogs in a normal round do **not** make it a dog round. The teleporter drop (by the Kar98k) after a teleport counts as a cycle drop on rounds 1–10 only, and is left out from round 11.
- [ ] **Kino:** the powerup that can appear in the secret rooms after a teleport is left out (by its 4 fixed spots), and a normal drop near teleport time still counts.

### Ascension — monkey rounds
- [ ] Monkey round Max Ammo and perk bottles are left out.
- [ ] Next monkey round shows "1-3 rounds after power is on and a perk purchased" until both happen, then real rounds.
- [ ] The Double Points from the rocket is left out.

### Five — thief rounds
- [ ] Thief round Max Ammo and the thief's Fire Sale / Bonfire Sale are left out.
- [ ] Next thief round: "1-3 rounds after power" until power, then real rounds; afterwards every 4 or 5.
- [ ] Next monkey / thief round: "round 20, 21" (no "+"); in round 19 "possible next round"; in a normal round 20 "guaranteed next round". Special maxes count sits on the title line, on the right.

### Shangri-La
- [ ] A drop the monkeys flip still counts as what it **first** dropped as.

### Moon
- [ ] **Hacker on drops:** a hacked powerup counts as what it first dropped as; a hacked red powerup's replacement is not a new drop.
- [ ] **QED** powerups (good or bad) are left out.
- [ ] The **floating Biodome jump pad powerup** (it switches between Fire Sale, Insta-Kill, Nuke, Double Points and Carpenter while floating around a pad) is left out: "Last: Biodome jump pad powerup (not from the cycle)", and it does not use up one of the 4 drops.
- [ ] **Box summons (Hacker):**
  - The summoned box is not mistaken for a Fire Sale.
  - The summoned spot shows **purple (locked)** with the round it was hacked and "again round X, Y or Z" (the lock is a hidden 2, 3 or 4 rounds; the tracker keeps all three until moves or a Fire Sale prove which).
  - While a spot is locked, box moves still match the panel.
- [ ] **This round:** *TELEPORTED* lights up green after a teleport (either direction); *Drops left* resets to 4 after each teleport and each new round. It only counts drops someone got near (128 units) or marked, like the drop list. Use **−** for a drop you saw or heard but can't mark, **+** to give one back. Double-click-removing a drop from this round, or marking it George's, gives its slot back too.

---

## How to report

For each issue, please send:
1. Map, solo or co-op, Steam or competitive launcher.
2. What the tracker showed (a screenshot is best) and what actually happened in game.
3. The round, and roughly when (or what you had just done).
4. The `EntityLog_<date>.txt` from that game.

Especially useful notes to write down during a game:
- The order the box went to each spot.
- Every drop in order, and which ones came from George, a special round, a teleporter, a QED or the Hacker.

## Known limits

- The tracker doesn't read broken windows, so it works out Carpenter from the drops you see.
- If the app is opened mid-game, some things are shown as unknown until they happen again (power round, first special round, Quick Revive bought).

- [ ] **Double drop:** the same powerup twice in a row means a new cycle started with it. On Call of the Dead a second Max Ammo isn't proof of a new cycle.
- [ ] **Strat tester:** with the power on from the start, a Fire Sale before the box has moved switches the tracker to strat tester rules for that game: Fire Sale counts as allowed from then on (except during a Fire Sale). "Last:" says so and the log shows `STRAT-TESTER`. A restart goes back to normal rules. The tracker must be open before the map loads for this.
  - Call of the Dead on the strat tester (power on at the start): any Max Ammo with George on the map asks the question until the first George max is answered.
- [ ] **Game history file:** each game (and each restart) writes a text file in the **Game history** folder next to the exe, named after the map and start time. It lists the drops by round (oldest first, with George's / maybe marks) and the box order (each move and its spot), and updates as the game goes. Same rule as the panel: only drops someone was near, picked up or marked, and box spots once hit. Check it matches what happened, and that fixes (removing or adding a drop) show up in it. On dog / monkey / thief maps it also lists the special rounds, and special round drops are not in the drop list. Only 2 game files stay in the folder: a third game deletes the oldest.
- [ ] **Drop history (in the app, off by default):** turn it on in *Cycle panel options (BO1) → Drop history*. every drop the tracker counted (near, picked up or marked), grouped by round, newest first. Grey = from the cycle, light purple = George's or the cycle's, blue = George's. Drops nobody saw must **not** appear.
  - **Double-click** an entry to remove that exact drop (even an old one): the cycle is rebuilt without it.
  - **Right-click** an entry: remove it, *Add a missed drop before this one* (pick the powerup), or on Call of the Dead *This Max Ammo was George's*.
  - Turn it off in *Cycle panel options (BO1) → Drop history*.
- [ ] **Box order (in the app, off by default):** every spot the box has been at since the start, numbered. A spot shows its name once the box was hit there, otherwise "?". Turn it off in *Cycle panel options (BO1) → Box order*.
- [ ] Clicking drop icons, history entries and the buttons never freezes the window.

- [ ] **Co-op, George max question:** with a partner linked, a George max question shows on both trackers. The partner clicks *George max* or *Cycle max*: both trackers update. If the host answers first, the partner's click does nothing.
- [ ] **Co-op, Finish setup:** the partner's button shows the host's state. The partner clicks *Finish setup*: both trackers show *Setup finished ✓*. Clicking again undoes it on both.
- [ ] **Fix the last George max round:** − / + next to *Last George max* moves it a round (not past the current round, not within 3 rounds of the one before). The next George max rounds follow.
- [ ] **Co-op, partner clicks:** from the partner's tracker, click / double-click a drop icon, George − / +, Moon drops left − / +, and a drop history entry (double-click, right-click menu). Each change shows on both trackers. The host's header reads *Linked to 1 Partner*, the partner's *Linked to host*.
- [ ] **Update check:** with a newer release on GitHub than the running version, *Update available: vX.Y* shows at the top and opens the release page. Same version or offline: nothing shows. Off in the menu: no check.
- [ ] **Drops on another floor:** a drop on the floor below (or under the map) isn't counted when you stand above it; it is once you're on its floor, or it's picked up.
- [ ] **Special rounds without the entity list:** a dog round (Kino / Der Riese / Shi No Numa) or monkey round (Ascension) is marked on its own (fog, with the melee range as a backup). *Special round now* marks the current round (click again to undo); the − / + next to *Last … round* moves the last special round a round earlier / later (with none marked, − marks the round before). Partners can use all of these.
- [ ] **George max without the entity list (CotD):** turn the power on: it should show as on straight away (a player pressing Use at the power switch: Kino, CotD, Moon and Der Riese for now; elsewhere from the first perk other than Quick Revive you buy). Both need two box hits first on a new install so the tracker knows your position. Picking up a Max Ammo when weapons are not full asks *George max / Cycle max* with the same rules as before: not before 1 round after power, not within 3 rounds after a George max, again from the 4th. A Max Ammo picked up in or just after a special round counts as the special round's.
- [ ] **Solo Death Machine without the entity list:** greyed until power is on or you have Quick Revive, whichever comes first: bought at its machine, or from a perk bottle (e.g. George on CotD). A Death Machine picked up or marked also makes it possible for the rest of the game. In co-op only power counts, but buying Quick Revive in co-op (1500) means power is on, so it lights them up too; a co-op Quick Revive from a perk bottle does not.
- [ ] **Teleports without the entity list:** on Moon, teleporting (No Man's Land ↔ Moon) lights up *Teleported this round* and resets drops left to 4; on Der Riese a teleport still marks the teleporter drop (by the Kar98k). On Moon it is also seen from the fog switching between No Man's Land and the Moon, which works before the position is known; one teleport only counts once.
- [ ] **Drops that aren't from the cycle, by place (no entity list):** picked up while a player stands at a fixed spot: Der Riese teleporter drop by the Kar98k in the spawn room, after a teleport (round 11+), Kino secret room, Ascension rocket Double Points, Moon Biodome jump pads, CotD Easter egg Wunderwaffe. These show as "(not from the cycle)" and don't move the cycle.
- [ ] **George's Death Machine (CotD, no entity list):** a Death Machine with a free perk bottle within 27 s (a perk you didn't pay for) is George's, not the cycle's, in either order (a Death Machine already counted is taken back out). One free perk only accounts for one Death Machine: with a cycle Death Machine on the ground when George dies, picking up both and the perk leaves exactly one in the cycle. When it asks, answering George's on one Death Machine counts any other within 27 s as a cycle drop without asking. If every living player already has every perk, a Death Machine asks *George's / Cycle drop* instead, only with the option *Ask George's or cycle Death Machine* ticked (off by default: it counts as the cycle's). A Death Machine you click goes through the same rules.
- [ ] **Moon Hacker without the entity list:** summoning the box (1200 at an empty spot) shows the spot as hacked with its lock rounds as before, also before the box has been found; re-spinning a weapon (600) and its second re-spin (+950) never count as a teddy bear; a fire sale box paid for (10) at a hacked spot rules out lock lengths that would have kept it locked.
- [ ] **Max Ammo from its on-screen text:** each Max Ammo (dog rounds' too) is counted once, the moment "Max Ammo!" shows; spawning in or buying ammo never counts.
- [ ] **Game time / Setup finished:** *Setup finished?* stays ticked, box averages count, and the HUD log has real times (not all 0).
- [ ] **Kino box spots:** hits at Stage, Speed and Theater each show at the right spot.
- [ ] **Special round in the right round:** the dog round is marked on the round it happens (not the round after); during the last possible round with none it says *guaranteed next round* about 25 s into that round.
- [ ] **Always on top:** right-click → *Always on top* unticked lets other windows cover the tracker; the choice is kept after restarting it.
- [ ] **Fire Sale after the first teddy bear:** Fire Sale turns green in the drop cycle as soon as the first teddy bear shows (before the box is found again).
- [ ] **Paused game:** pausing (e.g. to type a note) right after buying a perk doesn't make it count as a free perk; a teddy bear after a pause is still seen.
- [ ] **Box hits from the points popup:** every box hit (-950), Fire Sale buy (-10) and teddy bear (+950) counts from the game's own points popup, even while shooting through a crowd (points read 930 or 940); perks too (-3000 Speed Cola).
- [ ] **Perks back after going down:** getting perks back after a revive isn't counted as a free perk.
- [ ] **Box averages from the popups:** box hits, teddy bears and the weapon you got count in the box averages while shooting through a crowd at the same moment; each hit counts once (popup and Evelyn's rule never double up).
- [ ] **Drops counted by themselves (no clicking):** Double Points, Insta-Kill, Fire Sale and Death Machine the moment their icon shows; Carpenter and Nuke when their points come in (Carpenter only after the boards are rebuilt); Max Ammo from its text. Picking the same drop up again while its icon flashes still counts.
- [ ] **George's Wunderwaffe (CotD):** not counted as a cycle drop; a Death Machine soon after it isn't taken as George's.
- [ ] **Strat tester:** spawning with perks marks the power on (George max questions then ask) and Fire Sale green from the start.
- [ ] **Carpenter / Nuke (points backup when no popup shows):** +800 is always a Nuke; +400 is a Carpenter with Double Points on (icon on screen) or a Nuke without; +200 a Carpenter without Double Points.
- [ ] **CotD George section:** - / + next to *Last George max* always there: with no George max yet either marks one on this round (its Max Ammo leaves the cycle), then they move it, even closer than 4 rounds to the George max before.
- [ ] **Special rounds without a button:** the "Special round now" button is gone; - / + next to *Last dog/monkey/thief round* fix it. With none seen by the 5th round after the last one, that round is marked special on its own.
- [ ] **Next George max with the strat tester:** the game's first round counts as the power round: *round N+1, N+2, N+3+*, then *possible this round*, then *guaranteed from shocked kills* from the 3rd round after; after a George max on round L: possible on L+4, guaranteed from L+5.
- [ ] **Orange while active:** Fire Sale (and the box title) and Death Machine chips are orange while their icon is on (through the last-seconds flashing); George's Death Machine never turns the chip orange, and it goes back off if a Death Machine is taken back out as George's. Orange stays through a cycle ending, and picking the same drop up again while it runs keeps it orange (and still counts that drop: if it was picked up before its icon started flashing, it's counted when the flashing starts, 20 s after the second pickup).
- [ ] **Five's thief drops:** the Fire Sale he drops when killed in his round (or just after) and every Bonfire Sale aren't counted in the drop cycle, like his Max Ammo.
- [ ] **Moon:** buying Juggernog / Speed Cola on No Man's Land doesn't turn the power on or light the Death Machine; the first trip from No Man's Land to the Moon doesn't show *teleported* or reset the drops left (later trips do). Drops left -/+ don't cover the label.
- [ ] **Drop chips:** no Carpenter chip until a Carpenter drops this cycle (then a small red one at the end, square and centred on the row); the other drop icons are bigger and all fit on one line (co-op partners too).
- [ ] **Round from the chalk on every map:** right from round 1 (also after a strat tester countdown, on Moon after No Man's Land, and on Five/Ascension); no "round 10" at the start of a round-1 game.
- [ ] **Five:** box spots (Pig Room, Morgue, Bowie Knife, QR, MPL, War Room) and the power switch; thief rounds from the screen's vision (Five's electrician vision).
- [ ] **Ascension:** power switch; monkey round from its fog.
- [ ] **Der Riese:** a drop picked up at the teleporter drop spot from round 11 isn't counted in the cycle, linked with or without teleporting; a Carpenter picked up there (seen once the boards are rebuilt) counts as the teleporter's; two Carpenters close together both count.
- [ ] **M72 LAW:** not shown or traded by default on Five and Verrückt (like CotD).
- [ ] **Verrückt / Shi No Numa box spots:** Verrückt (Power, STG, Thompson, Jug Side, Double Tap) and Shi No Numa (Thompson, Drop Down, Comm Room, Fishing Hut, Doctor's Quarters, Storage); Verrückt's power switch.
- [ ] **Five's thief (killed):** his Fire Sale and Max Ammo picked up within a few seconds of each other mark a thief round and neither counts in the cycle.
- [ ] **Shi No Numa dog rounds:** every dog round from its fog (the melee range only shows the first).
- [ ] **Five's thief (more checks):** a gun taken from a player (its slot empties, nothing paid, no down) marks the thief round; a Bonfire Sale marks it too, and a Max Ammo picked up with it isn't counted in the cycle. A round (after power, watched from its start) that ends with one kill or none is marked as a thief round, and its Max Ammo comes out of the cycle.
- [ ] **Five's thief drops (no time window):** once a thief round is known, the first Max Ammo picked up after it is his, whenever; a Fire Sale is his only when picked up within 24 s of his Max Ammo, before or after (he was killed; both lie there 26.5 s), otherwise (e.g. the next round's first drop) it counts in the cycle; a Bonfire Sale is always his. Other maps keep the special round's Max Ammo rule (during it or up to 90 s after).
- [ ] **Next special round wording:** on the 4th round after the last one, the line goes straight from *possible next round* to *guaranteed next round* a few seconds in (no *possible this round* flash). Ascension: *guaranteed* only while someone has a perk, *possible next round (someone needs a perk)* otherwise; a monkey round put off by having no perks (e.g. downing to skip it) moves on a round and is marked on its own once someone has a perk as a round starts.
- [ ] **Nuke from its white flash:** counted the moment it's picked up (its points a few seconds later don't count it again).
- [ ] **White flash that isn't a Nuke:** if no Nuke points (+400, or +800 with Double Points) come within 15 s of the flash, that Nuke is taken back out of the cycle.
- [ ] **Debug HUD log:** now logs only your position (POS line), not the rest of your client data.
- [ ] **Special rounds, 3-round gap:** no special round is recorded by the tracker in the 3 rounds after the last one (TRACKER line "special round signal ... ignored").
- [ ] **Five, false thief round:** a round the tracker marked as a thief round that ends with more than one kill is taken back off at the round's end, and any Max Ammo / Fire Sale it took as the thief's goes back into the cycle.
- [ ] **Drop icons on one line (Five, CotD, Ascension...):** after a Carpenter, the small Carpenter icon is at the right end of the same line, centred, never on a new line.
- [ ] **Window size:** drag an edge and let go: the window trims to the content with an even border. It never stretches to the bottom of the screen (try dragging the bottom edge to the screen edge too).
- [ ] **Black Ops 2:** only the header (map, Finish setup, link) and the box stats show. Co-op link: the partner sees the host's box stats and the BO2 layout.
- [ ] **Late Carpenter:** pick up a Carpenter, then another drop before its points come. Then a Carpenter in the next cycle: the cycle is right (no false "new cycle" from two Carpenters in a row).
- [ ] **Window keeps its size:** play a while with new box spots and drops: the window doesn't creep smaller and doesn't flicker on updates.
- [ ] **Drop that doesn't fit:** the cycle isn't wiped; the status line says "likeliest order has N more drop(s) nobody picked up", and the next drops move it to the right start.
- [ ] **Hidden sections still track:** turn off the box and drop cycle, play a few drops and box moves, turn them back on: everything is there.
- [ ] **Save / Load game:** mid-game, Save game, close the tracker, open it again, Load game: box stats, drops and cycle, box order, special rounds and George all come back and keep tracking.
- [ ] **Box order:** after a few box moves, the Game history file lists them under BOX ORDER, and the panel's Box order section shows them.
