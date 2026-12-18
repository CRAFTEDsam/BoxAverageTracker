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

## Linking with a co-op partner (experimental)
Like LiveSplit's linked timers: one player hosts, and their partners' trackers show the host's numbers live, so nobody has to call them out.

1. Both players join the same VPN (Radmin VPN, ZeroTier, Hamachi...).
2. Optional but recommended: both players set the same code with right click > Link with co-op partner > Set link code...
3. Host: right click > Link with co-op partner > Host (share my tracker). Windows may ask to allow the tracker through the firewall; allow it on private networks.
4. Partner: right click > Link with co-op partner > Connect to host... and enter the host's VPN IP (add `:port` if the host changed it).

The blue line under "Box hits" shows the link status. The default port is 47115 (`LinkPort=` in `ApplicationConfig.txt`).

While linked, the partner's tracker shows the host's numbers and does not count on its own. When the link ends, the partner's own numbers come back. The link is display-only: the partner only sends a hello with the link code, and nothing received over the link can control either tracker or the game. Without a link code, anyone who can reach the host's IP and port can view the host's tracker, so use a code and keep the port closed on your router.

## Entity log (BO1, testing only)
Groundwork for drop cycle and box location tracking, read from outside the game like the rest of the tracker. Right click > "Debug: log entities (BO1)" writes `EntityLog_<date>.txt` next to the tracker with the map's model list and every script model that spawns, disappears, or is hidden or shown (powerups, box pieces, rubble), with positions. It only reads memory. In co-op it needs to run on the host's PC.

## Cycle panels (BO1)
Right-click → **Cycle panel options (BO1)** turns each part on or off: Moon box hack locks, Call of the Dead Pack-a-Punch, the last drop line, special rounds (dogs, monkeys, thief, George), the shocked kills counter, and Moon's teleported / drops left and teleporter timer. The window opens at a default size and fits its height to what is showing; drag its edges to resize (dragging the height turns auto-fit off, **Reset window size** brings it back).

## Weapons per map
Changes made in **Counting...** and **Trading...** are saved for that map (`MapWeapons.txt` next to the app) and used again next time instead of the defaults. **Reset this map's weapons to default** goes back to the built-in list.

## Credits
- Furret for making the original.
