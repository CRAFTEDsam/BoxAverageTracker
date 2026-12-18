# BoxAverageTracker
An automatic mystery box stats tracker for T5 & T6.

## [DOWNLOAD](https://github.com/EvelynYuki/BoxAverageTracker/releases/download/2.3/BoxAverageTracker.exe)

## Using the Tracker
1. Simply open it along side the game.
2. Once you have all your weapons, right click it and click "Finish Setup".
3. If using Plutonium, make sure you are on the [Competitive version](https://b2.wtf/tools/competitive-launcher) for it to work.

Note: Black Ops II support is currently experimental.

## What's New?
- As of version 2.1, the tracker will automatically detect what game you are playing, so that it supports multiple games in one.
- Ability to display the amount of hits that your current trade is.
	- You can customize what weapons are being tracked as "traded".
- Ability to display the amount of hits that you have on the current box.
- "Setup Finished" is now a toggle.
- Each section's font can be adjusted individually.
- Ability to show your total trades.
- Toggle for both best and worst trades, this is configurable by setting the "Max" slider to any amount that you want to show.

## Drop Cycle (Black Ops 1, optional, experimental)
Shows the powerup drop cycle next to your box stats. It needs a small GSC script, `scripts/t5/cycle_tracker.gsc`, which writes what it sees to a file the tracker reads.

1. Copy `scripts/t5/cycle_tracker.gsc` to `%localappdata%\Plutonium\storage\t5\scripts\sp\zom\`.
2. Right click the tracker and enable "Show drop cycle (BO1)...".

Each powerup is shown in one of three colors:
- **Green**: can be the next drop.
- **Orange**: still to come this cycle, but not allowed right now (e.g. Fire Sale before the box has moved, Death Machine before power in co-op).
- **Grey**: already used this cycle.

It also says whether the next drop starts a new cycle (yes / maybe / no) and counts drops this round.

**It only shows what a player could track by hand.** The script builds the cycle from drops you see and conditions you can see (power, Quick Revive bought in solo, box moved, fire sale active, Death Machine active, someone down), plus the game's documented drop rules. It never reads the game's shuffled list or its position in it. When a drop might have been skipped, it keeps every possibility and shows "maybe" instead of guessing. Carpenter is always treated as possible, since nobody tracks fully torn-down windows by hand.

**It is still a mod.** The script runs inside the game. It does not change any stock game file, replace game functions, write game variables or call random functions, so the RNG and drop cycle behave the same with or without it. But it is a custom script, so check with your leaderboard before using it in runs you submit; it may not load with the competitive launcher.

The script also writes a log of observed drops and box hits to `scriptdata` when the game ends. A test switch, `level.ct_log_truth`, adds the real cycle lists to that log; leave it off for real runs, because in solo the Game Over screen pre-saves the next game's first cycles.

If Plutonium stores script data somewhere else on your PC, set `DropCycleFile=` in `ApplicationConfig.txt` to the full path of `cycle_tracker_live.txt`.

## Credits
- Furret for making the original.
