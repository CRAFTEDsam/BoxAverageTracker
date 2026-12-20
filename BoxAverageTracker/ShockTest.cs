using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;

namespace BoxAverageTracker
{
    // "Shock test (Call of the Dead)" menu toggle.
    //
    // A test run that checks how the tracker spots zombies George shocked.
    // Read-only, like everything else: it only reads the entity list.
    //
    // Every 25 ms (like drop tracking) it follows every zombie and writes a log file with:
    //  - each zombie: when it spawned, every change of its shock signals
    //    (client flag 2 = electrified, flag 0 = flung, looping sound), its
    //    distance to George and the nearest player when they change, and how
    //    it died (health left, or gone);
    //  - each drop: the zombies that died near it just before, and their
    //    shock signals, so we can see which zombie dropped it;
    //  - "MARK" lines when you press the button: everything alive and
    //    shocked at that moment, to check against what you saw;
    //  - a summary per round and at the end.
    // The window shows the running totals.
    public partial class MainWindow
    {
        public static DependencyProperty ShockTestStatusProperty = DependencyProperty.Register("ShockTestStatus", typeof(string), typeof(MainWindow), new PropertyMetadata(""));

        private volatile bool m_ShockTesting = false;
        private volatile ShockTest m_ShockTest;

        private void ToggleShockTest(object sender, RoutedEventArgs e)
        {
            bool enable = sender is MenuItem item && item.IsChecked;
            if (enable == m_ShockTesting) return;
            m_ShockTesting = enable;
            if (enable) new Thread(ShockTestLoop) { IsBackground = true }.Start();
        }

        private void ShockTestMarkClick(object sender, RoutedEventArgs e) => m_ShockTest?.Mark("I see a shocked zombie");
        private void ShockTestMarkNoneClick(object sender, RoutedEventArgs e) => m_ShockTest?.Mark("I see NO shocked zombies");

        private void SetShockTestStatus(string text) => Dispatcher.Invoke(() => SetValue(ShockTestStatusProperty, text));

        private void ShockTestLoop()
        {
            ShockTest test = null;
            try
            {
                test = new ShockTest(Directory.GetCurrentDirectory());
                m_ShockTest = test;
                SetShockTestStatus("Shock test: waiting for Call of the Dead");
                while (m_ShockTesting)
                {
                    Thread.Sleep(25);
                    var process = BoxTracker.m_BlackOpsProcess;
                    var game = BoxTracker.currentGame;
                    if (process == null || process.HasExited || !(game is T5) || game.MapId != "zombie_coast")
                    {
                        SetShockTestStatus("Shock test: waiting for Call of the Dead · log: " + Path.GetFileName(test.FilePath));
                        continue;
                    }
                    test.Scan(game.TimeCount);
                    SetShockTestStatus(test.StatusLine());
                }
            }
            catch (Exception ex)
            {
                SetShockTestStatus("Shock test stopped: " + ex.Message);
                m_ShockTesting = false;
            }
            finally
            {
                m_ShockTest = null;
                test?.Dispose();
                if (test != null) SetShockTestStatus("Shock test finished · log: " + Path.GetFileName(test.FilePath));
            }
        }
    }

    public class ShockTest : IDisposable
    {
        private const int ElectrifiedBit = 1 << 2, FlungBit = 1 << 0;
        private const float DropNearDistance = 200f;     // a zombie this close to a drop may have dropped it
        private const double DropNearSeconds = 3.0;      // ... and died this long before it at most
        private const double ShockedBeforeDeathSeconds = 1.0;

        private static readonly Dictionary<string, string> Powerups = new Dictionary<string, string>
        {
            { "zombie_skull", "Insta-Kill" }, { "zombie_x2_icon", "Double Points" }, { "zombie_ammocan", "Max Ammo" },
            { "zombie_bomb", "Nuke" }, { "zombie_carpenter", "Carpenter" }, { "zombie_firesale", "Fire Sale" },
            { "zombie_pickup_minigun", "Death Machine / Wunderwaffe" }, { "zombie_pickup_perk_bottle", "Perk bottle" },
            { "zombie_z_money_icon", "Bonus Points" }, { "zombie_pickup_bonfire", "Bonfire Sale" },
        };

        private class Zombie
        {
            public int Id;                 // our own id (entity numbers are reused)
            public int Number;
            public DateTime Spawned;
            public int SpawnRound;
            public string Model;
            public int Flags, Loop, Health;
            public float X, Y, Z;
            public bool EverShockedFlag, EverShockedSound, Flung;
            public bool ShockedFlagNow => (Flags & 0xFFFF) == ElectrifiedBit && Health != -666;
            // The game clears the flag as the zombie dies, so "shocked at
            // death" means shocked within this long before it died.
            public DateTime LastFlagAt = DateTime.MinValue, LastSoundAt = DateTime.MinValue;
            public int ShockSound = 0;     // loop sound seen while flagged
            public DateTime LastSeen;
            public bool Dead;
            public DateTime DiedAt;
            public string DeathHow;
            public bool ShockedAtDeathFlag, ShockedAtDeathSound;
        }

        private readonly StreamWriter m_Out;
        public string FilePath { get; }
        private readonly T5NameCache m_Names = new T5NameCache();
        private readonly Dictionary<int, Zombie> m_Alive = new Dictionary<int, Zombie>();
        private readonly List<Zombie> m_RecentDead = new List<Zombie>();
        private readonly HashSet<int> m_PowerupsSeen = new HashSet<int>();
        private readonly HashSet<int> m_ShockLoopSounds = new HashSet<int>();
        private int m_NextId = 1, m_Round = 0, m_GameTime = 0, m_LastGameTime = -1;
        private T5Entity? m_George;
        private List<T5Entity> m_Players = new List<T5Entity>();

        private class Totals
        {
            public int Zombies, ShockedAny, ShockedFlag, ShockedSound, ShockedBoth, FlagOnly, SoundOnly, ShockedKilled, ShockedNotKilled, Flung, Marks;
            public Dictionary<string, int> DropsFromShocked = new Dictionary<string, int>();
            public Dictionary<string, int> DropsOther = new Dictionary<string, int>();
        }
        private Totals m_All = new Totals(), m_RoundTotals = new Totals();
        private readonly object m_Lock = new object();
        private readonly List<string> m_PendingMarks = new List<string>();

        public ShockTest(string folder)
        {
            FilePath = Path.Combine(folder, "T5CT shock test " + DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss") + ".log");
            m_Out = new StreamWriter(FilePath, false, Encoding.UTF8) { AutoFlush = true };
            m_Out.WriteLine("T5CT shock test, started " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            m_Out.WriteLine("Times are game time in seconds. ent = entity number, z = zombie id (one per zombie).");
            m_Out.WriteLine("flags: client flags (bit 4 = electrified, bit 1 = flung). loop: looping sound id. dGeorge / dPlayer: distance in units.");
            m_Out.WriteLine();
        }

        public void Dispose()
        {
            lock (m_Lock)
            {
                WriteSummary("ROUND " + m_Round + " (so far)", m_RoundTotals);
                WriteSummary("WHOLE TEST", m_All);
                m_Out.Dispose();
            }
        }

        private void Line(string text) => m_Out.WriteLine((m_GameTime / 20.0).ToString("0.00").PadLeft(9) + "  " + text);

        public void Mark(string what) { lock (m_Lock) m_PendingMarks.Add(what); }

        public void Scan(int gameTime)
        {
            lock (m_Lock) ScanLocked(gameTime);
        }

        private void ScanLocked(int gameTime)
        {
            var entities = T5Entities.ReadEntities();
            if (entities == null) return;
            var now = DateTime.UtcNow;

            if (gameTime < m_LastGameTime)
            {
                Line("=== NEW GAME (game time went back) ===");
                WriteSummary("ROUND " + m_Round + " (so far)", m_RoundTotals);
                m_Alive.Clear(); m_RecentDead.Clear(); m_PowerupsSeen.Clear(); m_Names.Clear();
                m_RoundTotals = new Totals(); m_Round = 0;
            }
            m_LastGameTime = gameTime;
            m_GameTime = gameTime;

            int round = T5Round.Read(m_Names);
            if (round > 0 && round != m_Round)
            {
                if (m_Round > 0) WriteSummary("ROUND " + m_Round, m_RoundTotals);
                m_RoundTotals = new Totals();
                m_Round = round;
                Line("=== ROUND " + round + " ===");
            }

            m_Players = entities.Where(e => e.Number < 4).ToList();
            m_George = null;
            var live = new Dictionary<int, T5Entity>();
            foreach (var e in entities)
            {
                if (e.Number < 4) continue;
                string model = m_Names.Model(e.ModelIndex);
                if (model.Contains("george")) { if (e.Health > 0) m_George = e; continue; }
                if (model.StartsWith("c_zom_")) live[e.Number] = e;
            }

            // Zombies: spawn, changes, death.
            foreach (var e in live.Values)
            {
                bool alive = e.Health > 0;
                if (!m_Alive.TryGetValue(e.Number, out Zombie z))
                {
                    if (!alive) continue; // a body we never saw alive
                    z = new Zombie
                    {
                        Id = m_NextId++, Number = e.Number, Spawned = now, SpawnRound = m_Round, Model = m_Names.Model(e.ModelIndex),
                        Flags = e.ClientFlags, Loop = e.LoopSound, Health = e.Health, X = e.X, Y = e.Y, Z = e.Z, LastSeen = now,
                    };
                    m_Alive[e.Number] = z;
                    m_All.Zombies++; m_RoundTotals.Zombies++;
                    if ((e.ClientFlags & ElectrifiedBit) != 0) z.LastFlagAt = now;
                    Line("SPAWN z" + z.Id + " ent=" + e.Number + " model=" + z.Model + " health=" + e.Health + " flags=" + e.ClientFlags + " loop=" + e.LoopSound + Where(e.X, e.Y, e.Z));
                    if ((e.ClientFlags & ElectrifiedBit) != 0) Line("  !! z" + z.Id + " already flagged electrified at spawn");
                    NoteShock(z, e, first: true);
                    continue;
                }

                if (e.ClientFlags != z.Flags || e.LoopSound != z.Loop)
                {
                    Line("CHANGE z" + z.Id + " flags " + z.Flags + "->" + e.ClientFlags + " loop " + z.Loop + "->" + e.LoopSound
                        + " health=" + e.Health + Where(e.X, e.Y, e.Z));
                    z.Flags = e.ClientFlags; z.Loop = e.LoopSound;
                    NoteShock(z, e, first: false);
                }
                z.X = e.X; z.Y = e.Y; z.Z = e.Z; z.LastSeen = now;
                if (z.ShockedFlagNow) z.LastFlagAt = now;
                if (IsShockSound(z.Loop)) z.LastSoundAt = now;

                if (!alive && z.Health > 0) Died(z, "health " + e.Health, now);
                z.Health = e.Health;
            }
            foreach (var z in m_Alive.Values.Where(z => !live.ContainsKey(z.Number)).ToList())
            {
                if (!z.Dead) Died(z, "gone (deleted)", now);
                m_Alive.Remove(z.Number);
            }
            foreach (var z in m_Alive.Values.Where(z => z.Dead).ToList())
            {
                // Bodies stay a while; a reused entity number shows as a jump back to full health.
                if (live.TryGetValue(z.Number, out T5Entity e) && e.Health > 0) m_Alive.Remove(z.Number);
            }
            m_RecentDead.RemoveAll(z => (now - z.DiedAt).TotalSeconds > 10);

            // Drops.
            var powerupsNow = new HashSet<int>();
            foreach (var e in entities)
            {
                if (!Powerups.TryGetValue(m_Names.Model(e.ModelIndex), out string name)) continue;
                powerupsNow.Add(e.Number);
                if (m_PowerupsSeen.Contains(e.Number)) continue;
                m_PowerupsSeen.Add(e.Number);
                var near = m_RecentDead
                    .Where(z => (now - z.DiedAt).TotalSeconds <= DropNearSeconds && Dist2D(z.X, z.Y, e.X, e.Y) <= DropNearDistance)
                    .OrderBy(z => Dist2D(z.X, z.Y, e.X, e.Y)).ToList();
                bool fromShocked = near.Count > 0 && (near[0].ShockedAtDeathFlag || near[0].ShockedAtDeathSound);
                var bucket = fromShocked ? m_All.DropsFromShocked : m_All.DropsOther;
                var rbucket = fromShocked ? m_RoundTotals.DropsFromShocked : m_RoundTotals.DropsOther;
                bucket.TryGetValue(name, out int n); bucket[name] = n + 1;
                rbucket.TryGetValue(name, out int rn); rbucket[name] = rn + 1;
                Line("DROP " + name + " ent=" + e.Number + Where(e.X, e.Y, e.Z) + (fromShocked ? "  <-- FROM A SHOCKED ZOMBIE" : ""));
                if (near.Count == 0) Line("  no zombie died within " + DropNearDistance + " units in the last " + DropNearSeconds + " s");
                foreach (var z in near.Take(4))
                    Line("  near: z" + z.Id + " died " + (now - z.DiedAt).TotalSeconds.ToString("0.00") + " s before, "
                        + Dist2D(z.X, z.Y, e.X, e.Y).ToString("0") + " units away, " + z.DeathHow
                        + ", at death: flag=" + (z.ShockedAtDeathFlag ? "SHOCKED" : "no") + " sound=" + (z.ShockedAtDeathSound ? "SHOCKED" : "no")
                        + (z.Flung ? " flung" : "") + (z.EverShockedFlag && !z.ShockedAtDeathFlag ? " (was shocked earlier)" : ""));
            }
            m_PowerupsSeen.IntersectWith(powerupsNow);

            // Your marks.
            foreach (var mark in m_PendingMarks)
            {
                m_All.Marks++; m_RoundTotals.Marks++;
                var shocked = m_Alive.Values.Where(z => !z.Dead && (z.ShockedFlagNow || IsShockSound(z.Loop))).ToList();
                Line("MARK: " + mark + " -> tracker sees " + shocked.Count + " shocked alive"
                    + (m_George.HasValue ? "" : " (George not found)"));
                foreach (var z in shocked)
                    Line("  z" + z.Id + " flags=" + z.Flags + " loop=" + z.Loop + " health=" + z.Health + Where(z.X, z.Y, z.Z));
            }
            m_PendingMarks.Clear();
        }

        // The electric hum George's shock starts ("zmb_electric_zombie_loop").
        private static bool IsShockSound(int loop) => loop == DropWatcher.ShockLoopSound;

        private void NoteShock(Zombie z, T5Entity e, bool first)
        {
            bool flag = (e.ClientFlags & 0xFFFF) == ElectrifiedBit && e.Health != -666;
            if ((flag || IsShockSound(e.LoopSound)) && !z.EverShockedFlag && !z.EverShockedSound) { m_All.ShockedAny++; m_RoundTotals.ShockedAny++; }
            if (IsShockSound(e.LoopSound)) m_ShockLoopSounds.Add(e.LoopSound);
            if (flag && !z.EverShockedFlag)
            {
                z.EverShockedFlag = true;
                m_All.ShockedFlag++; m_RoundTotals.ShockedFlag++;
                Line("SHOCK-FLAG z" + z.Id + " loop=" + e.LoopSound + " health=" + e.Health + GeorgeDist(e));
            }
            if (IsShockSound(e.LoopSound) && !z.EverShockedSound)
            {
                z.EverShockedSound = true;
                m_All.ShockedSound++; m_RoundTotals.ShockedSound++;
                Line("SHOCK-SOUND z" + z.Id + " loop=" + e.LoopSound + " flag=" + (flag ? "yes" : "NO") + GeorgeDist(e));
            }
            if ((e.ClientFlags & FlungBit) != 0 && !z.Flung)
            {
                z.Flung = true;
                m_All.Flung++; m_RoundTotals.Flung++;
                Line("FLUNG z" + z.Id);
            }
        }

        private void Died(Zombie z, string how, DateTime now)
        {
            z.Dead = true; z.DiedAt = now; z.DeathHow = how;
            z.ShockedAtDeathFlag = z.ShockedFlagNow || (now - z.LastFlagAt).TotalSeconds <= ShockedBeforeDeathSeconds;
            z.ShockedAtDeathSound = IsShockSound(z.Loop) || (now - z.LastSoundAt).TotalSeconds <= ShockedBeforeDeathSeconds;
            bool shocked = z.EverShockedFlag || z.EverShockedSound;
            if (shocked)
            {
                if (z.EverShockedFlag && z.EverShockedSound) { m_All.ShockedBoth++; m_RoundTotals.ShockedBoth++; }
                else if (z.EverShockedFlag) { m_All.FlagOnly++; m_RoundTotals.FlagOnly++; }
                else { m_All.SoundOnly++; m_RoundTotals.SoundOnly++; }
                if (z.ShockedAtDeathFlag || z.ShockedAtDeathSound) { m_All.ShockedKilled++; m_RoundTotals.ShockedKilled++; }
                else { m_All.ShockedNotKilled++; m_RoundTotals.ShockedNotKilled++; }
            }
            m_RecentDead.Add(z);
            Line((shocked ? "DEATH-SHOCKED z" : "DEATH z") + z.Id + " " + how + " flags=" + z.Flags + " loop=" + z.Loop
                + " lived " + (now - z.Spawned).TotalSeconds.ToString("0.0") + " s" + Where(z.X, z.Y, z.Z)
                + (shocked ? " at death: flag=" + (z.ShockedAtDeathFlag ? "SHOCKED" : "no") + " sound=" + (z.ShockedAtDeathSound ? "SHOCKED" : "no") : ""));
        }

        private string Where(float x, float y, float z)
        {
            string s = " at (" + x.ToString("0") + "," + y.ToString("0") + "," + z.ToString("0") + ")";
            if (m_Players.Count > 0) s += " dPlayer=" + m_Players.Min(p => Dist(p.X, p.Y, p.Z, x, y, z)).ToString("0");
            return s;
        }

        private string GeorgeDist(T5Entity e) =>
            m_George.HasValue ? " dGeorge=" + Dist(m_George.Value.X, m_George.Value.Y, m_George.Value.Z, e.X, e.Y, e.Z).ToString("0") : " (George not found)";

        private static double Dist(float ax, float ay, float az, float bx, float by, float bz)
            => Math.Sqrt((ax - bx) * (ax - bx) + (ay - by) * (ay - by) + (az - bz) * (az - bz));
        private static double Dist2D(float ax, float ay, float bx, float by) => Math.Sqrt((ax - bx) * (ax - bx) + (ay - by) * (ay - by));

        private static string Drops(Dictionary<string, int> d) =>
            d.Count == 0 ? "none" : string.Join(", ", d.OrderByDescending(kv => kv.Value).Select(kv => kv.Key + " x" + kv.Value));

        private void WriteSummary(string title, Totals t)
        {
            Line("---- " + title + " ----");
            Line("  zombies spawned:            " + t.Zombies);
            Line("  shocked (any signal):       " + (t.ShockedBoth + t.FlagOnly + t.SoundOnly) + "   (flag and sound " + t.ShockedBoth + ", flag only " + t.FlagOnly + ", sound only " + t.SoundOnly + "; still alive not counted)");
            Line("  not shocked:                " + (t.Zombies - t.ShockedAny));
            Line("  shocked and killed shocked: " + t.ShockedKilled + "   (shocked but lost it before dying: " + t.ShockedNotKilled + ", flung: " + t.Flung + ")");
            Line("  drops from shocked zombies: " + Drops(t.DropsFromShocked));
            Line("  other drops:                " + Drops(t.DropsOther));
            Line("  your marks:                 " + t.Marks);
            Line("  shock sound ids seen:       " + (m_ShockLoopSounds.Count == 0 ? "none" : string.Join(", ", m_ShockLoopSounds)));
        }

        public string StatusLine()
        {
            lock (m_Lock)
            {
                var t = m_All;
                return "Shock test · " + t.Zombies + " zombies · " + t.ShockedAny + " shocked · " + t.ShockedKilled + " shocked killed"
                    + " · from shocked: " + Drops(t.DropsFromShocked) + " · log: " + Path.GetFileName(FilePath);
            }
        }
    }
}
