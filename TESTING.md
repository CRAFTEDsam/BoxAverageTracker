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
| Orange | Here now (box or Pack-a-Punch), or active right now: a Death Machine being held, or a Fire Sale that's on |
| Red, struck through | Already used this cycle |
| Orange "(here)" | Where the box is (only once it has been hit there), and where Pack-a-Punch is |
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
- [ ] **Call of the Dead, two Max Ammos in a cycle (no shocked zombie):** the second counts with no question box, and the title doesn't jump to a confirmed new cycle; the next few drops settle whether a new cycle started.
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

- [ ] **Shocked-zombie Max Ammo:** is not added to the cycle; a box appears under the drops: *Max Ammo from a shocked zombie (round N). Was it George's?* **George max** adds it to the George count only; **Cycle max** adds it to the cycle in its place in the order, even after other drops. No automatic George guessing any more (the rules below about deciding shocked-zombie Maxes no longer apply).
- [ ] **Box names:** Power, Lighthouse, Mule Kick, PHD, Stamin-Up, Spawn.
- [ ] **Pack-a-Punch** always lists Stamin-Up, Juggernog and Spawn. Tracking starts when power is on and PaP first comes up. It only says where PaP is **after** it has fully risen and stopped (not while underground or rising): that spot shows grey "(here)". While it moves, the spot it left is red; the other two are green.
- [ ] **George section:**
  - Last George max, next George max (shown as rounds like "12, 13+"), George max count.
  - A shocked-zombie Max Ammo is marked "George's or the cycle's" until later drops (or 19 shocked kills) prove which it was. **Write down every shocked-zombie Max Ammo and its round.**
  - No shocked-kill counter or 19-kill box on screen (removed). The tracker still counts shocked-zombie kills inside, to decide shocked-zombie Max Ammos. The 19-kill rule only applies while every blue-zombie kill since George's max could unlock happened within 1000 units of a player (a kill with nobody near is logged `SHOCK-KILL ... unseen` and turns the rule off until the next George max). It also settles a shocked-zombie Max Ammo the drops alone can never decide: with exactly one undecided shocked-zombie Max Ammo since George's max could unlock and 19 shocked kills since (none giving another shocked-zombie Max Ammo), it was George's, and the George round and count update. With the entity log on, each shocked zombie is logged (`SHOCK-ON`, then `SHOCK-KILL`).
  - **George max rules the tracker uses on its own:** (1) a shocked-zombie Max Ammo when Max Ammo is already used this cycle (and the cycle isn't finished) is George's; (2) only 4 cycle drops per round, so a shocked-zombie Max Ammo past that is George's (George's Max Ammo, his Wunderwaffe/perk bottle and the Easter egg Wunderwaffe don't count toward the 4); (3) George gives at most one max per round, and none in the 3 rounds after one. Examples to test: *Nuke, Max (blue), Fire Sale, Insta, Max (blue)* in one round → George maxes goes up by 1 (it can't tell which Max was his, but the cycle stays right); *three shocked-zombie Maxes in one round across a reshuffle* → 1 George max.
  - George's own Wunderwaffe / Death Machine drop (with a perk bottle) is left out. Picking up a Wunderwaffe (George's or the Easter egg's) must **not** make Death Machine show as not allowed: the game uses the Death Machine model for the Wunderwaffe powerup, so watch for this.
  - **Wunderwaffe:** a Max Ammo from a shocked zombie killed by the Wunderwaffe is recorded as George's straight away (Wunderwaffe kills never give cycle drops). Not within ~20 s after a Nuke is grabbed (Nuke kills look the same to the tracker). The entity log shows `health=-666` on the `SHOCK-KILL` line.
  - **Flinger:** a shocked zombie launched by the flinger still counts as a shocked kill, and a Max Ammo it drops is recorded straight away as George's (flung zombies never drop cycle powerups). The log shows `SHOCK-FLUNG`.
- [ ] **Easter egg Wunderwaffe**: if you finish the egg, its reward (at its fixed spot by the metal door) should be left out.

### Shi No Numa, Der Riese, Kino — dog rounds
- [ ] Dog round Max Ammo is left out and counted as a special max.
- [ ] Last dog round and next dog round ("round 5, 6 or 7", then "every 4 or 5") are right.
- [ ] **Der Riese:** teleporter dogs in a normal round do **not** make it a dog round. The mainframe drop after a teleport counts as a cycle drop on rounds 1–10 only, and is left out from round 11.
- [ ] **Kino:** the powerup that can appear in the secret rooms after a teleport is left out (by its 4 fixed spots), and a normal drop near teleport time still counts.

### Ascension — monkey rounds
- [ ] Monkey round Max Ammo and perk bottles are left out.
- [ ] Next monkey round shows "1-3 rounds after power is on and a perk is bought" until both happen, then real rounds.
- [ ] The Double Points from the rocket is left out.

### Five — thief rounds
- [ ] Thief round Max Ammo and the thief's Fire Sale / Bonfire Sale are left out.
- [ ] Next thief round: "1-3 rounds after power" until power, then real rounds; afterwards every 4 or 5.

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
- [ ] **This round:** *TELEPORTED* lights up green after a teleport (either direction); *Drops left* resets to 4 after each teleport and each new round. It only counts drops someone got near (192 units) or marked, like the drop list. Use **−** for a drop you saw or heard but can't mark, **+** to give one back. Double-click-removing a drop from this round, or marking it George's, gives its slot back too.

---

## How to report

For each issue, please send:
1. Map, solo or co-op, Steam or competitive launcher.
2. What the tracker showed (a screenshot is best) and what actually happened in game.
3. The round, and roughly when (or what you had just done).
4. The `EntityLog_<date>.txt` from that game.

Especially useful notes to write down during a game:
- The order the box went to each spot.
- Every drop in order, and which ones came from a shocked zombie, George, a special round, a teleporter, a QED or the Hacker.
- Where Pack-a-Punch landed each time (CotD).

## Known limits

- The tracker doesn't read broken windows, so it works out Carpenter from the drops you see.
- If the app is opened mid-game, some things are shown as unknown until they happen again (power round, first special round, Quick Revive bought).

- [ ] **Pack-a-Punch colours (Call of the Dead):** the spot it's at shows orange "(here)", the same as the box; while it's moving or gone, that spot shows grey.
- [ ] **Double drop:** the same powerup twice in a row means a new cycle started with it. A second Max Ammo from a shocked zombie is George's instead.
- [ ] **Strat tester:** with the power on from the start, a Fire Sale before the box has moved switches the tracker to strat tester rules for that game: Fire Sale counts as allowed from then on (except during a Fire Sale). "Last:" says so and the log shows `STRAT-TESTER`. A restart goes back to normal rules. The tracker must be open before the map loads for this.
  - Call of the Dead on the strat tester (power on, start round set high): George's first max can unlock any round from 2 up to 3 after the start round, so no shocked-zombie Max Ammo is called George's or "not possible" from the 19-kill or round rules until that has passed.
- [ ] **Game history file:** each game (and each restart) writes a text file in the **Game history** folder next to the exe, named after the map and start time. It lists the drops by round (oldest first, with George's / maybe marks) and the box order (each move and its spot), and updates as the game goes. Same rule as the panel: only drops someone was near, picked up or marked, and box spots once hit. Check it matches what happened, and that fixes (removing or adding a drop) show up in it.
- [ ] **Drop history (in the app, off by default):** turn it on in *Cycle panel options (BO1) → Drop history*. every drop the tracker counted (near, picked up or marked), grouped by round, newest first. Grey = from the cycle, light purple = George's or the cycle's, blue = George's. Drops nobody saw must **not** appear.
  - **Double-click** an entry to remove that exact drop (even an old one): the cycle is rebuilt without it.
  - **Right-click** an entry: remove it, *Add a missed drop before this one* (pick the powerup), or on Call of the Dead *This Max Ammo was George's*.
  - Turn it off in *Cycle panel options (BO1) → Drop history*.
- [ ] **Box order (in the app, off by default):** every spot the box has been at since the start, numbered. A spot shows its name once the box was hit there, otherwise "?". Turn it off in *Cycle panel options (BO1) → Box order*.
- [ ] Clicking drop icons, history entries and the buttons never freezes the window.

### Shocked zombies (Call of the Dead)
The tracker now reads the shocked flag from the place the probe found. With the entity log on, each shocked zombie should give a `SHOCK-ON` line, then `SHOCK-KILL` (with its health) when it dies. Please check:
- [ ] `SHOCK-ON` appears when George shocks zombies (roughly one per shocked zombie).
- [ ] Killing a shocked zombie gives `SHOCK-KILL` in the log.
- [ ] A Max Ammo from a shocked zombie shows "George's or the cycle's" (or George's, by the rules).
- [ ] Note the `health=` on `SHOCK-KILL` lines for Wunderwaffe kills (should be -666).


## Shock test (Call of the Dead)

1. Menu: tick **Shock test (Call of the Dead)**, then load Call of the Dead.
2. Play normally until George is around and shocking zombies. The window shows running totals: zombies, shocked, shocked killed, and what shocked zombies dropped.
3. While playing, press **I see a shocked zombie** when you see a blue one, and **None shocked now** when there clearly are none (George nearby, nothing blue). Each press writes what the tracker sees at that moment, to check against your eyes.
4. Untick the menu item to finish. Send the file *T5CT shock test <date>.log* from the T5CT folder (and the TIM log for the same game if you have one).

- [ ] **Co-op, George max question:** with a partner linked, a shocked-zombie Max Ammo shows the question box on both trackers. The partner clicks *George max* or *Cycle max*: both trackers update. If the host answers first, the partner's click does nothing.
- [ ] **Co-op, Finish setup:** the partner's button shows the host's state. The partner clicks *Finish setup*: both trackers show *Setup finished ✓*. Clicking again undoes it on both.
