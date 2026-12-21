using System.Collections.Generic;

namespace BoxAverageTracker
{
    public class T5 : IGame
    {
        static class Constants
        {
            // Game time: the level's frame count (level.framenum, next to
            // level.time 0x01C04890 that the game's gettime() returns), 50 ms a
            // frame. It starts again at 0 when a map loads or restarts. (The
            // old address was inside the entity list, which this version can't read.)
            public const int C_FRAMENUM_ADDRESS = 0x01C0488C;
            public const int C_LEVELTIME_ADDRESS = 0x01C04890;
            public const int C_GMAPNAME_ADDRESS = 0x02562950;

            #region White Addresses
            public const int C_WHITEPOINTSADDRESS = 0x01C0A6C8;
            public const int C_WHITEKILLSADDRESS = 0x01C0A6CC;
            public const int C_WHITEDOWNSADDRESS = 0x01C0A6E4;
            public const int C_WHITEREVIVESADDRESS = 0x01C0A6E8;

            public const int C_WHITEWEAPONSLOT1 = 0x01C08EFC;
            public const int C_WHITEWEAPONSLOT2 = 0x01C08F04;
            public const int C_WHITEWEAPONSLOT3 = 0x01C08F0C;
            public const int C_WHITEWEAPONSLOT4 = 0x01C08F14;
            public const int C_WHITEWEAPONSLOT5 = 0x01C08F1C;
            public const int C_WHITEWEAPONSLOT6 = 0x01C08F24;
            public const int C_WHITEWEAPONSLOT7 = 0x01C08F2C;
            public const int C_WHITEWEAPONSLOT8 = 0x01C08F34;
            public const int C_WHITEWEAPONSLOT9 = 0x01C08F3C;

            public const int C_WHITEAMMOSSLOT1 = 0x01C08E88;
            public const int C_WHITEAMMOSSLOT1_2 = 0x01C08F00;
            public const int C_WHITEAMMOSSLOT2 = 0x01C08E98;
            public const int C_WHITEAMMOSSLOT2_2 = 0x01C08F10;
            public const int C_WHITEAMMOSSLOT3 = 0x01C08EA0;
            public const int C_WHITEAMMOSSLOT3_2 = 0x01C08F18;
            #endregion

            #region Blue Addresses
            public const int C_BLUEPOINTSADDRESS = 0x01C0C3F0;
            public const int C_BLUEKILLSADDRESS = 0x01C0C3F4;
            public const int C_BLUEDOWNSADDRESS = 0x01C0C40C;
            public const int C_BLUEREVIVESADDRESS = 0x01C0C410;

            public const int C_BLUEWEAPONSLOT1 = 0x01C0AC24;
            public const int C_BLUEWEAPONSLOT2 = 0x01C0AC2C;
            public const int C_BLUEWEAPONSLOT3 = 0x01C0AC34;
            public const int C_BLUEWEAPONSLOT4 = 0x01C0AC3C;
            public const int C_BLUEWEAPONSLOT5 = 0x01C0AC44;
            public const int C_BLUEWEAPONSLOT6 = 0x01C0AC4C;
            public const int C_BLUEWEAPONSLOT7 = 0x01C0AC54;
            public const int C_BLUEWEAPONSLOT8 = 0x01C0AC5C;
            public const int C_BLUEWEAPONSLOT9 = 0x01C0AC64;

            public const int C_BLUEAMMOSSLOT1 = 0x01C0ABB0;
            public const int C_BLUEAMMOSSLOT1_2 = 0x01C0AC28;
            public const int C_BLUEAMMOSSLOT2 = 0x01C0ABC0;
            public const int C_BLUEAMMOSSLOT2_2 = 0x01C0AC38;
            public const int C_BLUEAMMOSSLOT3 = 0x01C0ABC8;
            public const int C_BLUEAMMOSSLOT3_2 = 0x01C0AC46;
            #endregion

            #region Yellow Addresses
            public const int C_YELLOWPOINTSADDRESS = 0x01C0E118;
            public const int C_YELLOWKILLSADDRESS = 0x01C0E11C;
            public const int C_YELLOWDOWNSADDRESS = 0x01C0E134;
            public const int C_YELLOWREVIVESADDRESS = 0x01C0E138;

            public const int C_YELLOWWEAPONSLOT1 = 0x01C0C94C;
            public const int C_YELLOWWEAPONSLOT2 = 0x01C0C954;
            public const int C_YELLOWWEAPONSLOT3 = 0x01C0C95C;
            public const int C_YELLOWWEAPONSLOT4 = 0x01C0C964;
            public const int C_YELLOWWEAPONSLOT5 = 0x01C0C96C;
            public const int C_YELLOWWEAPONSLOT6 = 0x01C0C974;
            public const int C_YELLOWWEAPONSLOT7 = 0x01C0C97C;
            public const int C_YELLOWWEAPONSLOT8 = 0x01C0C984;
            public const int C_YELLOWWEAPONSLOT9 = 0x01C0C98C;

            public const int C_YELLOWAMMOSSLOT1 = 0x01C0C8D8;
            public const int C_YELLOWAMMOSSLOT1_2 = 0x01C0C950;
            public const int C_YELLOWAMMOSSLOT2 = 0x01C0C8E8;
            public const int C_YELLOWAMMOSSLOT2_2 = 0x01C0C8E8;
            public const int C_YELLOWAMMOSSLOT3 = 0x01C0C8F0;
            public const int C_YELLOWAMMOSSLOT3_2 = 0x01C0C96E;
            #endregion

            #region Green Addresses
            public const int C_GREENPOINTSADDRESS = 0x01C0FE40;
            public const int C_GREENKILLSADDRESS = 0x01C0FE44;
            public const int C_GREENDOWNSADDRESS = 0x01C0FE5C;
            public const int C_GREENREVIVESADDRESS = 0x01C0FE60;

            public const int C_GREENWEAPONSLOT1 = 0x01C0E674;
            public const int C_GREENWEAPONSLOT2 = 0x01C0E67C;
            public const int C_GREENWEAPONSLOT3 = 0x01C0E684;
            public const int C_GREENWEAPONSLOT4 = 0x01C0E68C;
            public const int C_GREENWEAPONSLOT5 = 0x01C0E694;
            public const int C_GREENWEAPONSLOT6 = 0x01C0E69C;
            public const int C_GREENWEAPONSLOT7 = 0x01C0E6A4;
            public const int C_GREENWEAPONSLOT8 = 0x01C0E6AC;
            public const int C_GREENWEAPONSLOT9 = 0x01C0E6B4;

            public const int C_GREENAMMOSSLOT1 = 0x01C0E600;
            public const int C_GREENAMMOSSLOT1_2 = 0x01C0E678;
            public const int C_GREENAMMOSSLOT2 = 0x01C0E610;
            public const int C_GREENAMMOSSLOT2_2 = 0x01C0E688;
            public const int C_GREENAMMOSSLOT3 = 0x01C0E618;
            public const int C_GREENAMMOSSLOT3_2 = 0x01C0E696;
            #endregion
        }

        public string Name => "Black Ops";

        public bool IsGame => BoxTracker.ReadInt(0x401337) == 1952329748;

        public string[] ProcessNames { get; } =
        {
            "BlackOps",
            "BGamerT5",
            "plutonium-bootstrapper-win32"
        };

        public bool HasHitBox(int prevPoints, int currPoints, int prevKills, int currKills, int prevDowns, int currDowns)
        {
            bool isMoon = MapId == "zombie_moon";
            return prevDowns == currDowns
                && ((prevPoints - currPoints >= 920 && prevPoints - currPoints <= 950)
                || (prevPoints - currPoints >= 880 && prevPoints - currPoints <= 900 && currKills - prevKills == 1)
                || (prevPoints - currPoints == 10)
                || (isMoon && (prevPoints - currPoints == 600 || prevPoints - currPoints == 1200)));
        }

        #region Memory Reads
        public int TimeCount => BoxTracker.ReadInt(Constants.C_FRAMENUM_ADDRESS) * 50;

        public string MapId => BoxTracker.ReadString(Constants.C_GMAPNAME_ADDRESS);

        public int WhitePoints => BoxTracker.ReadInt(Constants.C_WHITEPOINTSADDRESS);
        public int WhiteKills => BoxTracker.ReadInt(Constants.C_WHITEKILLSADDRESS);
        public int WhiteDowns => BoxTracker.ReadInt(Constants.C_WHITEDOWNSADDRESS);
        public int WhiteRevives => BoxTracker.ReadInt(Constants.C_WHITEREVIVESADDRESS);

        public int BluePoints => BoxTracker.ReadInt(Constants.C_BLUEPOINTSADDRESS);
        public int BlueKills => BoxTracker.ReadInt(Constants.C_BLUEKILLSADDRESS);
        public int BlueDowns => BoxTracker.ReadInt(Constants.C_BLUEDOWNSADDRESS);
        public int BlueRevives => BoxTracker.ReadInt(Constants.C_BLUEREVIVESADDRESS);

        public int YellowPoints => BoxTracker.ReadInt(Constants.C_YELLOWPOINTSADDRESS);
        public int YellowKills => BoxTracker.ReadInt(Constants.C_YELLOWKILLSADDRESS);
        public int YellowDowns => BoxTracker.ReadInt(Constants.C_YELLOWDOWNSADDRESS);
        public int YellowRevives => BoxTracker.ReadInt(Constants.C_YELLOWREVIVESADDRESS);

        public int GreenPoints => BoxTracker.ReadInt(Constants.C_GREENPOINTSADDRESS);
        public int GreenKills => BoxTracker.ReadInt(Constants.C_GREENKILLSADDRESS);
        public int GreenDowns => BoxTracker.ReadInt(Constants.C_GREENDOWNSADDRESS);
        public int GreenRevives => BoxTracker.ReadInt(Constants.C_GREENREVIVESADDRESS);

        public List<int> WhiteInventory => BoxTracker.ReadInts(
            Constants.C_WHITEWEAPONSLOT1, Constants.C_WHITEWEAPONSLOT2, Constants.C_WHITEWEAPONSLOT3,
            Constants.C_WHITEWEAPONSLOT4, Constants.C_WHITEWEAPONSLOT5, Constants.C_WHITEWEAPONSLOT6,
            Constants.C_WHITEWEAPONSLOT7, Constants.C_WHITEWEAPONSLOT8, Constants.C_WHITEWEAPONSLOT9
        );
        public List<int> BlueInventory => BoxTracker.ReadInts(
            Constants.C_BLUEWEAPONSLOT1, Constants.C_BLUEWEAPONSLOT2, Constants.C_BLUEWEAPONSLOT3,
            Constants.C_BLUEWEAPONSLOT4, Constants.C_BLUEWEAPONSLOT5, Constants.C_BLUEWEAPONSLOT6,
            Constants.C_BLUEWEAPONSLOT7, Constants.C_BLUEWEAPONSLOT8, Constants.C_BLUEWEAPONSLOT9
        );
        public List<int> YellowInventory => BoxTracker.ReadInts(
            Constants.C_YELLOWWEAPONSLOT1, Constants.C_YELLOWWEAPONSLOT2, Constants.C_YELLOWWEAPONSLOT3,
            Constants.C_YELLOWWEAPONSLOT4, Constants.C_YELLOWWEAPONSLOT5, Constants.C_YELLOWWEAPONSLOT6,
            Constants.C_YELLOWWEAPONSLOT7, Constants.C_YELLOWWEAPONSLOT8, Constants.C_YELLOWWEAPONSLOT9
        );
        public List<int> GreenInventory => BoxTracker.ReadInts(
            Constants.C_GREENWEAPONSLOT1, Constants.C_GREENWEAPONSLOT2, Constants.C_GREENWEAPONSLOT3,
            Constants.C_GREENWEAPONSLOT4, Constants.C_GREENWEAPONSLOT5, Constants.C_GREENWEAPONSLOT6,
            Constants.C_GREENWEAPONSLOT7, Constants.C_GREENWEAPONSLOT8, Constants.C_GREENWEAPONSLOT9
        );

        public List<int> WhiteAmmos => BoxTracker.ReadInts(
            Constants.C_WHITEAMMOSSLOT1, Constants.C_WHITEAMMOSSLOT2, Constants.C_WHITEAMMOSSLOT3,
            Constants.C_WHITEAMMOSSLOT1_2, Constants.C_WHITEAMMOSSLOT2_2, Constants.C_WHITEAMMOSSLOT3_2
        );
        public List<int> BlueAmmos => BoxTracker.ReadInts(
            Constants.C_BLUEAMMOSSLOT1, Constants.C_BLUEAMMOSSLOT2, Constants.C_BLUEAMMOSSLOT3,
            Constants.C_BLUEAMMOSSLOT1_2, Constants.C_BLUEAMMOSSLOT2_2, Constants.C_BLUEAMMOSSLOT3_2
        );
        public List<int> YellowAmmos => BoxTracker.ReadInts(
            Constants.C_YELLOWAMMOSSLOT1, Constants.C_YELLOWAMMOSSLOT2, Constants.C_YELLOWAMMOSSLOT3,
            Constants.C_YELLOWAMMOSSLOT1_2, Constants.C_YELLOWAMMOSSLOT2_2, Constants.C_YELLOWAMMOSSLOT3_2
        );
        public List<int> GreenAmmos => BoxTracker.ReadInts(
            Constants.C_GREENAMMOSSLOT1, Constants.C_GREENAMMOSSLOT2, Constants.C_GREENAMMOSSLOT3,
            Constants.C_GREENAMMOSSLOT1_2, Constants.C_GREENAMMOSSLOT2_2, Constants.C_GREENAMMOSSLOT3_2
        );
        #endregion

        public IReadOnlyList<string> SpecialWeaponNames { get; } = new[]
        {
            "Thundergun", "Matrioshka", "Crossbow", "Ballistic Knife", "Scavenger", "VR-11",
            "Wunderwaffe DG-2", "Winter's howl", "Wavegun", "31-79 Jgb 215"
        };

        public IReadOnlyList<string> MapsWithoutTeddyBears { get; } = new[]
        {
            "Nacht Der Untoten", "Moon", "Main Menu"
        };

        public List<HashSet<string>> ExclusiveGroups { get; set; } = new List<HashSet<string>>();
        public HashSet<string> MapsAllowingMultipleMKII { get; set; } = new HashSet<string>();

        public List<MapData> MapData { get; } = new List<MapData>
        {
            new MapData()
            {
                MapId = "frontend",
                MapName = "Main Menu",
                Allowed = false
            },
            new MapData()
            {
                MapId = "zombie_theater",
                MapName = "Kino Der Toten",
                AutoDisplayWeapons = { "Thundergun" },
                WeaponsBeingTraded = { "Thundergun" },
                UpgradedWeaponIds = { 10, 12, 19, 21, 34, 38, 44, 47, 49, 52, 54, 56, 58, 60, 62, 64, 66, 68, 71, 73, 75, 77, 79 },
                WeaponTable = {
                    { 9, "Python" },
                    { 10, "Python" },
                    { 11, "CZ75" },
                    { 12, "CZ75" },
                    { 18, "G11" },
                    { 19, "G11" },
                    { 20, "FAMAS" },
                    { 21, "FAMAS" },
                    { 33, "Spectre" },
                    { 34, "Spectre" },
                    { 36, "CZ75x2" },
                    { 38, "CZ75x2" },
                    { 43, "SPAS-12" },
                    { 44, "SPAS-12" },
                    { 45, "HS-10" },
                    { 47, "HS-10" },
                    { 48, "AUG" },
                    { 49, "AUG" },
                    { 51, "Galil" },
                    { 52, "Galil" },
                    { 53, "Commando" },
                    { 54, "Commando" },
                    { 55, "FN FAL" },
                    { 56, "FN FAL" },
                    { 57, "Dragunov" },
                    { 58, "Dragunov" },
                    { 59, "L96A1" },
                    { 60, "L96A1" },
                    { 61, "RPK" },
                    { 62, "RPK" },
                    { 63, "HK21" },
                    { 64, "HK21" },
                    { 65, "M72 LAW" },
                    { 66, "M72 LAW" },
                    { 67, "China Lake" },
                    { 68, "China Lake" },
                    { 70, "Ray Gun" },
                    { 71, "Ray Gun" },
                    { 72, "Thundergun" },
                    { 73, "Thundergun" },
                    { 74, "Crossbow" },
                    { 75, "Crossbow" },
                    { 76, "Ballistic Knife" },
                    { 77, "Ballistic Knife" },
                    { 78, "Ballistic Knife" },
                    { 79, "Ballistic Knife" },
                }
            },
            new MapData()
            {
                MapId = "zombie_pentagon",
                MapName = "\"FIVE\"",
                AutoDisplayWeapons = { "Ray Gun", "Winter's howl" }, // M72 LAW: off by default, tick it under Counting...
                WeaponsBeingTraded = { "Ray Gun", "Winter's howl" },
                UpgradedWeaponIds = { 9, 11, 18, 20, 31, 35, 41, 44, 46, 49, 51, 53, 55, 57, 59, 61, 63, 65, 68, 70, 73, 75, 77 },
                WeaponTable = {
                    { 8, "Python" },
                    { 9, "Python" },
                    { 10, "CZ75" },
                    { 11, "CZ75" },
                    { 17, "G11" },
                    { 18, "G11" },
                    { 19, "FAMAS" },
                    { 20, "FAMAS" },
                    { 30, "Spectre" },
                    { 31, "Spectre" },
                    { 33, "CZ75x2" },
                    { 35, "CZ75x2" },
                    { 40, "SPAS-12" },
                    { 41, "SPAS-12" },
                    { 42, "HS-10" },
                    { 44, "HS-10" },
                    { 45, "AUG" },
                    { 46, "AUG" },
                    { 48, "Galil" },
                    { 49, "Galil" },
                    { 50, "Commando" },
                    { 51, "Commando" },
                    { 52, "FN FAL" },
                    { 53, "FN FAL" },
                    { 54, "Dragunov" },
                    { 55, "Dragunov" },
                    { 56, "L96A1" },
                    { 57, "L96A1" },
                    { 58, "RPK" },
                    { 59, "RPK" },
                    { 60, "HK21" },
                    { 61, "HK21" },
                    { 62, "M72 LAW" },
                    { 63, "M72 LAW" },
                    { 64, "China Lake" },
                    { 65, "China Lake" },
                    { 67, "Ray Gun" },
                    { 68, "Ray Gun" },
                    { 69, "Winter's howl" },
                    { 70, "Winter's howl" },
                    { 72, "Crossbow" },
                    { 73, "Crossbow" },
                    { 74, "Ballistic Knife" },
                    { 75, "Ballistic Knife" },
                    { 76, "Ballistic Knife" },
                    { 77, "Ballistic Knife" },
                }
            },
            new MapData()
            {
                MapId = "zombie_cosmodrome",
                MapName = "Ascension",
                AutoDisplayWeapons = { "Thundergun", "Gersh" },
                WeaponsBeingTraded = { "Thundergun" },
                UpgradedWeaponIds = { 8, 10, 17, 19, 30, 34, 40, 43, 45, 48, 50, 52, 54, 56, 58, 60, 62, 64, 68, 70, 72, 74, 76 },
                WeaponTable = {
                    { 7, "Python" },
                    { 8, "Python" },
                    { 9, "CZ75" },
                    { 10, "CZ75" },
                    { 16, "G11" },
                    { 17, "G11" },
                    { 18, "FAMAS" },
                    { 19, "FAMAS" },
                    { 29, "Spectre" },
                    { 30, "Spectre" },
                    { 32, "CZ75x2" },
                    { 34, "CZ75x2" },
                    { 39, "SPAS-12" },
                    { 40, "SPAS-12" },
                    { 41, "HS-10" },
                    { 43, "HS-10" },
                    { 44, "AUG" },
                    { 45, "AUG" },
                    { 47, "Galil" },
                    { 48, "Galil" },
                    { 49, "Commando" },
                    { 50, "Commando" },
                    { 51, "FN FAL" },
                    { 52, "FN FAL" },
                    { 53, "Dragunov" },
                    { 54, "Dragunov" },
                    { 55, "L96A1" },
                    { 56, "L96A1" },
                    { 57, "RPK" },
                    { 58, "RPK" },
                    { 59, "HK21" },
                    { 60, "HK21" },
                    { 61, "M72 LAW" },
                    { 62, "M72 LAW" },
                    { 63, "China Lake" },
                    { 64, "China Lake" },
                    { 65, "Gersh" },
                    { 66, "Matrioshka" },
                    { 67, "Ray Gun" },
                    { 68, "Ray Gun" },
                    { 69, "Thundergun" },
                    { 70, "Thundergun" },
                    { 71, "Crossbow" },
                    { 72, "Crossbow" },
                    { 73, "Ballistic Knife" },
                    { 74, "Ballistic Knife" },
                    { 75, "Ballistic Knife" },
                    { 76, "Ballistic Knife" },
                }
            },
            new MapData()
            {
                MapId = "zombie_coast",
                MapName = "Call of The Dead",
                AutoDisplayWeapons = { "VR-11", "Scavenger", "Ray Gun" }, // M72 LAW: off by default, tick it under Counting...
                WeaponsBeingTraded = { "VR-11", "Scavenger", "Ray Gun" },
                UpgradedWeaponIds = { 9, 11, 18, 20, 31, 36, 43, 46, 48, 51, 53, 55, 57, 59, 61, 63, 65, 67, 69, 71, 73, 75, 78, 80 },
                WeaponTable = {
                    { 8, "Python" },
                    { 9, "Python" },
                    { 10, "CZ75" },
                    { 11, "CZ75" },
                    { 17, "G11" },
                    { 18, "G11" },
                    { 19, "FAMAS" },
                    { 20, "FAMAS" },
                    { 30, "Spectre" },
                    { 31, "Spectre" },
                    { 35, "CZ75x2" },
                    { 37, "CZ75x2" },
                    { 42, "SPAS-12" },
                    { 43, "SPAS-12" },
                    { 44, "HS-10" },
                    { 46, "HS-10" },
                    { 47, "AUG" },
                    { 48, "AUG" },
                    { 50, "Galil" },
                    { 51, "Galil" },
                    { 52, "Commando" },
                    { 53, "Commando" },
                    { 54, "FN FAL" },
                    { 55, "FN FAL" },
                    { 56, "Dragunov" },
                    { 57, "Dragunov" },
                    { 58, "L96A1" },
                    { 59, "L96A1" },
                    { 60, "RPK" },
                    { 61, "RPK" },
                    { 62, "HK21" },
                    { 63, "HK21" },
                    { 64, "M72 LAW" },
                    { 65, "M72 LAW" },
                    { 66, "China Lake" },
                    { 67, "China Lake" },
                    { 68, "Ray Gun" },
                    { 69, "Ray Gun" },
                    { 70, "Crossbow" },
                    { 71, "Crossbow" },
                    { 72, "VR-11" },
                    { 73, "VR-11" },
                    { 74, "Scavenger" },
                    { 75, "Scavenger" },
                    { 77, "Ballistic Knife" },
                    { 78, "Ballistic Knife" },
                    { 79, "Ballistic Knife" },
                    { 80, "Ballistic Knife" },
                }
            },
            new MapData()
            {
                MapId = "zombie_temple",
                MapName = "Shangri-La",
                AutoDisplayWeapons = { "31-79 Jgb 215" },
                WeaponsBeingTraded = { "31-79 Jgb 215" },
                UpgradedWeaponIds = { 9, 11, 18, 20, 31, 35, 41, 44, 46, 49, 51, 53, 55, 57, 59, 61, 63, 65, 68, 70, 72, 74, 76 },
                WeaponTable = {
                    { 8, "Python" },
                    { 9, "Python" },
                    { 10, "CZ75" },
                    { 11, "CZ75" },
                    { 17, "G11" },
                    { 18, "G11" },
                    { 19, "FAMAS" },
                    { 20, "FAMAS" },
                    { 30, "Spectre" },
                    { 31, "Spectre" },
                    { 33, "CZ75x2" },
                    { 35, "CZ75x2" },
                    { 40, "SPAS-12" },
                    { 41, "SPAS-12" },
                    { 42, "HS-10" },
                    { 44, "HS-10" },
                    { 45, "AUG" },
                    { 46, "AUG" },
                    { 48, "Galil" },
                    { 49, "Galil" },
                    { 50, "Commando" },
                    { 51, "Commando" },
                    { 52, "FN FAL" },
                    { 53, "FN FAL" },
                    { 54, "Dragunov" },
                    { 55, "Dragunov" },
                    { 56, "L96A1" },
                    { 57, "L96A1" },
                    { 58, "RPK" },
                    { 59, "RPK" },
                    { 60, "HK21" },
                    { 61, "HK21" },
                    { 62, "M72 LAW" },
                    { 63, "M72 LAW" },
                    { 64, "China Lake" },
                    { 65, "China Lake" },
                    { 67, "Ray Gun" },
                    { 68, "Ray Gun" },
                    { 69, "31-79 Jgb 215" },
                    { 70, "31-79 Jgb 215" },
                    { 71, "Crossbow" },
                    { 72, "Crossbow" },
                    { 73, "Ballistic Knife" },
                    { 74, "Ballistic Knife" },
                    { 75, "Ballistic Knife" },
                    { 76, "Ballistic Knife" },
                }
            },
            new MapData()
            {
                MapId = "zombie_moon",
                MapName = "Moon",
                AutoDisplayWeapons = { "Wavegun", "Gersh", "QED" },
                WeaponsBeingTraded = { "Gersh", "QED" },
                UpgradedWeaponIds = { 10, 12, 19, 21, 34, 38, 44, 47, 49, 52, 54, 56, 58, 60, 62, 64, 66, 68, 70, 72, 75, 81 },
                WeaponTable = {
                    { 9, "Python" },
                    { 10, "Python" },
                    { 11, "CZ75" },
                    { 12, "CZ75" },
                    { 18, "G11" },
                    { 19, "G11" },
                    { 20, "FAMAS" },
                    { 21, "FAMAS" },
                    { 33, "Spectre" },
                    { 34, "Spectre" },
                    { 36, "CZ75x2" },
                    { 38, "CZ75x2" },
                    { 43, "SPAS-12" },
                    { 44, "SPAS-12" },
                    { 45, "HS-10" },
                    { 47, "HS-10" },
                    { 48, "AUG" },
                    { 49, "AUG" },
                    { 51, "Galil" },
                    { 52, "Galil" },
                    { 53, "Commando" },
                    { 54, "Commando" },
                    { 55, "FN FAL" },
                    { 56, "FN FAL" },
                    { 57, "Dragunov" },
                    { 58, "Dragunov" },
                    { 59, "L96A1" },
                    { 60, "L96A1" },
                    { 61, "RPK" },
                    { 62, "RPK" },
                    { 63, "HK21" },
                    { 64, "HK21" },
                    { 65, "M72 LAW" },
                    { 66, "M72 LAW" },
                    { 67, "China Lake" },
                    { 68, "China Lake" },
                    { 69, "Ballistic Knife" },
                    { 70, "Ballistic Knife" },
                    { 71, "Ballistic Knife" },
                    { 72, "Ballistic Knife" },
                    { 73, "Gersh" },
                    { 74, "Ray Gun" },
                    { 75, "Ray Gun" },
                    { 76, "QED" },
                    { 78, "Wavegun" },
                    { 81, "Wavegun" },
                }
            },
            new MapData()
            {
                MapId = "zombie_cod5_prototype",
                MapName = "Nacht Der Untoten",
                AutoDisplayWeapons = { "Thundergun" },
                WeaponsBeingTraded = { "Thundergun" },
                WeaponTable = {
                    { 5, "Python" },
                    { 6, "CZ75" },
                    { 7, "G11" },
                    { 8, "FAMAS" },
                    { 9, "Spectre" },
                    { 11, "CZ75x2" },
                    { 12, "SPAS-12" },
                    { 13, "HS-10" },
                    { 14, "AUG" },
                    { 15, "Galil" },
                    { 16, "Commando" },
                    { 17, "FN FAL" },
                    { 18, "Dragunov" },
                    { 19, "L96A1" },
                    { 20, "RPK" },
                    { 21, "HK21" },
                    { 22, "M72 LAW" },
                    { 23, "China Lake" },
                    { 25, "Ray Gun" },
                    { 26, "Crossbow" },
                    { 27, "Ballistic Knife" },
                    { 37, "Thundergun" },
                }
            },
            new MapData()
            {
                MapId = "zombie_cod5_asylum",
                MapName = "Verruckt",
                AutoDisplayWeapons = { "Ray Gun", "Winter's howl" }, // M72 LAW: off by default, tick it under Counting...
                WeaponsBeingTraded = { "Ray Gun", "Winter's howl" },
                WeaponTable = {
                    { 5, "Python" },
                    { 6, "CZ75" },
                    { 7, "G11" },
                    { 8, "FAMAS" },
                    { 9, "Spectre" },
                    { 11, "CZ75x2" },
                    { 12, "SPAS-12" },
                    { 13, "HS-10" },
                    { 14, "AUG" },
                    { 15, "Galil" },
                    { 16, "Commando" },
                    { 17, "FN FAL" },
                    { 18, "Dragunov" },
                    { 19, "L96A1" },
                    { 20, "RPK" },
                    { 21, "HK21" },
                    { 22, "M72 LAW" },
                    { 23, "China Lake" },
                    { 25, "Ray Gun" },
                    { 26, "Crossbow" },
                    { 27, "Ballistic Knife" },
                    { 39, "Winter's howl" },
                }
            },
            new MapData()
            {
                MapId = "zombie_cod5_sumpf",
                MapName = "Shi No Numa",
                AutoDisplayWeapons = { "Wunderwaffe DG-2" },
                WeaponsBeingTraded = { "Wunderwaffe DG-2" },
                WeaponTable = {
                    { 6, "Python" },
                    { 7, "CZ75" },
                    { 8, "G11" },
                    { 9, "FAMAS" },
                    { 10, "Spectre" },
                    { 12, "CZ75x2" },
                    { 13, "SPAS-12" },
                    { 14, "HS-10" },
                    { 15, "AUG" },
                    { 16, "Galil" },
                    { 17, "Commando" },
                    { 18, "FN FAL" },
                    { 19, "Dragunov" },
                    { 20, "L96A1" },
                    { 21, "RPK" },
                    { 22, "HK21" },
                    { 23, "M72 LAW" },
                    { 24, "China Lake" },
                    { 26, "Ray Gun" },
                    { 27, "Crossbow" },
                    { 28, "Ballistic Knife" },
                    { 39, "Wunderwaffe DG-2" },
                }
            },
            new MapData()
            {
                MapId = "zombie_cod5_factory",
                MapName = "Der Riese",
                AutoDisplayWeapons = { "Wunderwaffe DG-2" },
                WeaponsBeingTraded = { "Wunderwaffe DG-2" },
                UpgradedWeaponIds = { 31, 32, 33, 34, 35, 37, 38, 40, 41, 43, 44, 45, 46, 47, 48, 49, 50, 51, 52, 53, 54, 77, 79 },
                WeaponTable = {
                    { 6, "Python" },
                    { 31, "Python" },
                    { 7, "CZ75" },
                    { 32, "CZ75" },
                    { 8, "G11" },
                    { 33, "G11" },
                    { 9, "FAMAS" },
                    { 34, "FAMAS" },
                    { 10, "Spectre" },
                    { 35, "Spectre" },
                    { 12, "CZ75x2" },
                    { 37, "CZ75x2" },
                    { 13, "SPAS-12" },
                    { 38, "SPAS-12" },
                    { 14, "HS-10" },
                    { 40, "HS-10" },
                    { 15, "AUG" },
                    { 41, "AUG" },
                    { 16, "Galil" },
                    { 43, "Galil" },
                    { 17, "Commando" },
                    { 44, "Commando" },
                    { 18, "FN FAL" },
                    { 45, "FN FAL" },
                    { 19, "Dragunov" },
                    { 46, "Dragunov" },
                    { 20, "L96A1" },
                    { 47, "L96A1" },
                    { 21, "RPK" },
                    { 48, "RPK" },
                    { 22, "HK21" },
                    { 49, "HK21" },
                    { 23, "M72 LAW" },
                    { 50, "M72 LAW" },
                    { 24, "China Lake" },
                    { 51, "China Lake" },
                    { 26, "Crossbow" },
                    { 52, "Crossbow" },
                    { 27, "Ballistic Knife" },
                    { 53, "Ballistic Knife" },
                    { 28, "Ballistic Knife" },
                    { 54, "Ballistic Knife" },
                    { 76, "Ray Gun" },
                    { 77, "Ray Gun" },
                    { 78, "Wunderwaffe DG-2" },
                    { 79, "Wunderwaffe DG-2" },
                }
            },
        };
    }
}