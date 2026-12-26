using System;
using System.Collections.Generic;
using System.Globalization;

namespace PalServerLauncher
{
    public enum SettingControlType
    {
        Toggle,
        Text,
        Dropdown
    }

    public enum SettingValueFormat
    {
        Unquoted,
        Quoted,
        Bool
    }

    public class SettingDef
    {
        public string Key { get; private set; }
        public string Category { get; private set; }
        public string Label { get; private set; }
        public string Description { get; private set; }
        public SettingControlType ControlType { get; private set; }
        public SettingValueFormat ValueFormat { get; private set; }
        public string[] Options { get; private set; }
        public string DefaultValue { get; private set; }

        public SettingDef(
            string key,
            string category,
            string label,
            string description,
            SettingControlType controlType,
            SettingValueFormat valueFormat,
            string defaultValue,
            string[] options)
        {
            Key = key;
            Category = category;
            Label = label;
            Description = description;
            ControlType = controlType;
            ValueFormat = valueFormat;
            DefaultValue = defaultValue ?? string.Empty;
            Options = options ?? new string[0];
        }
    }

    public static class SettingsSchema
    {
        private static readonly HashSet<string> QuickConfigKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "AdminPassword",
            "RESTAPIEnabled",
            "RESTAPIPort"
        };

        private static readonly List<SettingDef> Definitions = BuildDefinitions();

        public static bool IsQuickConfigKey(string key)
        {
            return QuickConfigKeys.Contains(key);
        }

        public static IList<SettingDef> All
        {
            get { return Definitions; }
        }

        public static Dictionary<string, SettingDef> BuildLookup()
        {
            Dictionary<string, SettingDef> map = new Dictionary<string, SettingDef>(StringComparer.OrdinalIgnoreCase);
            foreach (SettingDef def in Definitions)
            {
                map[def.Key] = def;
            }
            return map;
        }

        private static SettingDef Toggle(string key, string cat, string label, string desc, string defVal)
        {
            return new SettingDef(key, cat, label, desc, SettingControlType.Toggle, SettingValueFormat.Bool, defVal, null);
        }

        private static SettingDef Text(string key, string cat, string label, string desc, string defVal, bool quoted)
        {
            return new SettingDef(key, cat, label, desc, SettingControlType.Text, quoted ? SettingValueFormat.Quoted : SettingValueFormat.Unquoted, defVal, null);
        }

        private static SettingDef Drop(string key, string cat, string label, string desc, string defVal, string[] options)
        {
            return new SettingDef(key, cat, label, desc, SettingControlType.Dropdown, SettingValueFormat.Unquoted, defVal, options);
        }

        private static List<SettingDef> BuildDefinitions()
        {
            List<SettingDef> list = new List<SettingDef>();

            // --- Server & Network ---
            string c = "Server & Network";
            list.Add(Text("ServerName", c, "Server Name", "Display name shown in the server list.", "Default Palworld Server", true));
            list.Add(Text("ServerDescription", c, "Server Description", "Short description displayed in the server browser.", "", true));
            list.Add(Text("ServerPassword", c, "Server Password", "Password required for players to join (leave blank for open).", "", true));
            list.Add(Text("ServerPlayerMaxNum", c, "Max Players", "Maximum concurrent players on the server (1-32).", "32", false));
            list.Add(Text("CoopPlayerMaxNum", c, "Co-op Max Players", "Max players for co-op mode.", "4", false));
            list.Add(Text("PublicPort", c, "Public Port", "UDP game port players connect to (default 8211).", "8211", false));
            list.Add(Text("PublicIP", c, "Public IP", "Public IP address reported to the server list (blank for auto).", "", true));
            list.Add(Text("Region", c, "Region", "Server region tag shown in the browser.", "", true));
            list.Add(Toggle("bIsMultiplay", c, "Multiplayer Mode", "Enable multiplayer mode flag.", "False"));
            list.Add(Toggle("bShowPlayerList", c, "Show Player List", "Expose online player list to connected clients.", "True"));
            list.Add(Toggle("bUseAuth", c, "Use Authentication", "Verify player accounts via Steam/EOS auth.", "True"));
            list.Add(Text("BanListURL", c, "Ban List URL", "URL to fetch global ban list from.", "https://api.palworldgame.com/api/banlist.txt", true));
            list.Add(Text("CrossplayPlatforms", c, "Crossplay Platforms", "Allowed platforms list, e.g. (Steam,Xbox,PS5,Mac).", "(Steam,Xbox,PS5,Mac)", false));
            list.Add(Drop("AllowConnectPlatform", c, "Allow Connect Platform", "Legacy platform filter (used on older server versions).", "Steam", new string[] { "Steam", "Xbox" }));
            list.Add(Toggle("RCONEnabled", c, "RCON Enabled", "Enable legacy RCON remote console access.", "False"));
            list.Add(Text("RCONPort", c, "RCON Port", "TCP port for RCON (default 25575).", "25575", false));
            list.Add(Drop("LogFormatType", c, "Log Format", "Output format for dedicated server logs.", "Text", new string[] { "Text", "Json" }));
            list.Add(Toggle("bIsUseBackupSaveData", c, "Backup Save Data", "Automatically keep rotating world save backups.", "True"));

            // --- Difficulty & Time ---
            c = "Difficulty & Time";
            list.Add(Drop("Difficulty", c, "Difficulty", "Preset difficulty (None uses custom multipliers below).", "None", new string[] { "None", "Casual", "Normal", "Hard" }));
            list.Add(Text("DayTimeSpeedRate", c, "Day Speed Rate", "Speed multiplier for daytime progression.", "1.000000", false));
            list.Add(Text("NightTimeSpeedRate", c, "Night Speed Rate", "Speed multiplier for nighttime progression.", "1.000000", false));
            list.Add(Text("ExpRate", c, "EXP Rate", "Experience multiplier for players and Pals.", "1.000000", false));
            list.Add(Text("SupplyDropSpan", c, "Supply Drop Interval", "Minutes between supply drop / meteorite events.", "180", false));
            list.Add(Toggle("bEnableFastTravel", c, "Fast Travel", "Allow fast travel between unlocked statues.", "True"));
            list.Add(Toggle("bIsStartLocationSelectByMap", c, "Select Start Location", "Let new players pick their spawn region on the map.", "True"));

            // --- Pals & Combat ---
            c = "Pals & Combat";
            list.Add(Text("PalCaptureRate", c, "Pal Capture Rate", "Multiplier for Pal Sphere capture chance.", "1.000000", false));
            list.Add(Text("PalSpawnNumRate", c, "Pal Spawn Rate", "Multiplier for wild Pal spawn density (impacts CPU).", "1.000000", false));
            list.Add(Text("PalDamageRateAttack", c, "Pal Attack Damage", "Multiplier for damage dealt by Pals.", "1.000000", false));
            list.Add(Text("PalDamageRateDefense", c, "Pal Defense (Taken)", "Multiplier for damage taken by Pals.", "1.000000", false));
            list.Add(Text("PalEggDefaultHatchingTime", c, "Egg Hatch Time (Hours)", "Hours required for huge eggs to incubate.", "72.000000", false));
            list.Add(Text("PalStomachDecreaceRate", c, "Pal Hunger Rate", "Multiplier for how quickly Pal hunger depletes.", "1.000000", false));
            list.Add(Text("PalStaminaDecreaceRate", c, "Pal Stamina Drain", "Multiplier for how quickly Pal stamina depletes.", "1.000000", false));
            list.Add(Text("PalAutoHPRegeneRate", c, "Pal HP Regen Rate", "Passive health recovery rate for Pals.", "1.000000", false));
            list.Add(Text("PalAutoHpRegeneRateInSleep", c, "Pal Sleep HP Regen", "Health recovery rate for sleeping Pals.", "1.000000", false));
            list.Add(Toggle("bEnableInvaderEnemy", c, "Base Raids", "Allow hostile raids against player bases.", "True"));
            list.Add(Toggle("bActiveUNKO", c, "Active UNKO", "Enable Pal poop drop mechanics.", "False"));

            // --- Player & Survival ---
            c = "Player & Survival";
            list.Add(Drop("DeathPenalty", c, "Death Penalty", "What players drop when they die.", "All", new string[] { "None", "Item", "ItemAndEquipment", "All" }));
            list.Add(Text("PlayerDamageRateAttack", c, "Player Attack Damage", "Multiplier for damage dealt by players.", "1.000000", false));
            list.Add(Text("PlayerDamageRateDefense", c, "Player Defense (Taken)", "Multiplier for damage taken by players.", "1.000000", false));
            list.Add(Text("PlayerStomachDecreaceRate", c, "Player Hunger Rate", "Multiplier for how quickly player hunger depletes.", "1.000000", false));
            list.Add(Text("PlayerStaminaDecreaceRate", c, "Player Stamina Drain", "Multiplier for how quickly player stamina depletes.", "1.000000", false));
            list.Add(Text("PlayerAutoHPRegeneRate", c, "Player HP Regen Rate", "Passive health recovery rate for players.", "1.000000", false));
            list.Add(Text("PlayerAutoHpRegeneRateInSleep", c, "Player Sleep HP Regen", "Health recovery rate when sleeping in a bed.", "1.000000", false));
            list.Add(Text("ItemWeightRate", c, "Item Weight Rate", "Multiplier for item weight (0 = weightless).", "1.000000", false));
            list.Add(Toggle("bExistPlayerAfterLogout", c, "Keep Offline Players", "Keep player characters in the world after logging out.", "False"));
            list.Add(Toggle("bEnableNonLoginPenalty", c, "Non-Login Penalty", "Apply decay/penalty to inactive players.", "True"));
            list.Add(Toggle("bEnableAimAssistPad", c, "Aim Assist (Controller)", "Enable aim assist for controller users.", "True"));
            list.Add(Toggle("bEnableAimAssistKeyboard", c, "Aim Assist (Keyboard)", "Enable aim assist for mouse & keyboard users.", "False"));

            // --- PvP & Guilds ---
            c = "PvP & Guilds";
            list.Add(Toggle("bIsPvP", c, "PvP Mode", "Enable player-vs-player combat rules.", "False"));
            list.Add(Toggle("bEnablePlayerToPlayerDamage", c, "Player-to-Player Damage", "Allow players to damage other players.", "False"));
            list.Add(Toggle("bEnableFriendlyFire", c, "Friendly Fire", "Allow damaging members of your own guild.", "False"));
            list.Add(Toggle("bEnableDefenseOtherGuildPlayer", c, "Attack Other Guilds", "Allow raiding/damaging other guilds' structures.", "False"));
            list.Add(Toggle("bCanPickupOtherGuildDeathPenaltyDrop", c, "Loot Other Guild Drops", "Allow picking up dropped items from other guilds.", "False"));
            list.Add(Toggle("bAdditionalDropItemWhenPlayerKillingInPvPMode", c, "PvP Bonus Drop", "Drop extra items when defeating a player in PvP.", "False"));
            list.Add(Text("AdditionalDropItemNumWhenPlayerKillingInPvPMode", c, "PvP Bonus Drop Count", "Number of bonus items dropped on PvP kill.", "1", false));
            list.Add(Text("GuildPlayerMaxNum", c, "Max Guild Members", "Maximum number of players allowed per guild.", "20", false));
            list.Add(Toggle("bAutoResetGuildNoOnlinePlayers", c, "Auto-Reset Idle Guilds", "Automatically disband guilds with no online players.", "False"));
            list.Add(Text("AutoResetGuildTimeNoOnlinePlayers", c, "Idle Guild Reset (Hours)", "Hours offline before an idle guild is disbanded.", "72.000000", false));

            // --- Base & World ---
            c = "Base & World";
            list.Add(Text("WorkSpeedRate", c, "Work Speed Rate", "Multiplier for crafting and base Pal work speed.", "1.000000", false));
            list.Add(Text("BuildObjectHpRate", c, "Structure HP Rate", "Multiplier for building/structure health.", "1.000000", false));
            list.Add(Text("BuildObjectDamageRate", c, "Structure Damage Rate", "Multiplier for damage dealt to structures.", "1.000000", false));
            list.Add(Text("BuildObjectDeteriorationDamageRate", c, "Structure Decay Rate", "Damage rate to structures built outside base radius.", "1.000000", false));
            list.Add(Text("MaxBuildingLimitNum", c, "Max Buildings / Player", "Per-player structure limit (0 = unlimited).", "0", false));
            list.Add(Text("BaseCampMaxNum", c, "Max Bases (Server)", "Maximum total base camps across the server.", "128", false));
            list.Add(Text("BaseCampMaxNumInGuild", c, "Max Bases / Guild", "Maximum base camps allowed per guild.", "4", false));
            list.Add(Text("BaseCampWorkerMaxNum", c, "Max Base Worker Pals", "Maximum working Pals assigned per base camp.", "15", false));
            list.Add(Text("CollectionDropRate", c, "Gather Drop Rate", "Multiplier for items gained from trees, rocks, etc.", "1.000000", false));
            list.Add(Text("CollectionObjectHpRate", c, "Gatherable HP Rate", "Health multiplier for resource nodes.", "1.000000", false));
            list.Add(Text("CollectionObjectRespawnSpeedRate", c, "Node Respawn Rate", "Respawn speed multiplier for resource nodes.", "1.000000", false));
            list.Add(Text("EnemyDropItemRate", c, "Enemy Drop Rate", "Multiplier for loot dropped by enemies/Pals.", "1.000000", false));
            list.Add(Text("DropItemMaxNum", c, "Max Dropped Items", "Maximum loose items kept in the world.", "3000", false));
            list.Add(Text("DropItemMaxNum_UNKO", c, "Max UNKO Items", "Maximum Pal poop items in the world.", "100", false));
            list.Add(Text("PhysicsActiveDropItemMaxNum", c, "Max Physics Drops", "Max physics-simulated dropped items (-1 = default).", "-1", false));
            list.Add(Text("DropItemAliveMaxHours", c, "Drop Lifetime (Hours)", "Hours before dropped items despawn.", "1.000000", false));

            // --- Randomizer & Voice ---
            c = "Randomizer & Voice";
            list.Add(Drop("RandomizerType", c, "Randomizer Type", "Randomize wild Pal spawns by region or world-wide.", "None", new string[] { "None", "Region", "All" }));
            list.Add(Text("RandomizerSeed", c, "Randomizer Seed", "Seed string used when Randomizer is enabled.", "", true));
            list.Add(Toggle("bIsRandomizerPalLevelRandom", c, "Randomize Pal Levels", "Randomize levels of spawned Pals when randomizing.", "False"));
            list.Add(Toggle("bEnableVoiceChat", c, "Voice Chat", "Enable in-game proximity voice chat.", "False"));
            list.Add(Text("VoiceChatMaxVolumeDistance", c, "Voice Max Volume Dist.", "Distance at which voice chat stays at full volume.", "1000.000000", false));
            list.Add(Text("VoiceChatZeroVolumeDistance", c, "Voice Zero Volume Dist.", "Distance beyond which voice chat is silent.", "10000.000000", false));

            return list;
        }
    }

    public static class DifficultyPresets
    {
        private static readonly string[] DecimalKeys = new string[]
        {
            "ExpRate",
            "PalCaptureRate",
            "CollectionDropRate",
            "EnemyDropItemRate",
            "PlayerDamageRateAttack",
            "PlayerDamageRateDefense",
            "PalDamageRateAttack",
            "PalEggDefaultHatchingTime",
            "PalStomachDecreaceRate",
            "PlayerStomachDecreaceRate",
            "WorkSpeedRate"
        };

        private static readonly HashSet<string> DecimalKeySet = new HashSet<string>(DecimalKeys, StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<string, Dictionary<string, string>> Presets = BuildPresets();

        private static readonly HashSet<string> AllPresetKeys = BuildAllPresetKeys();

        private static Dictionary<string, Dictionary<string, string>> BuildPresets()
        {
            Dictionary<string, Dictionary<string, string>> map =
                new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);

            Dictionary<string, string> casual = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            casual["ExpRate"] = "2.500000";
            casual["PalCaptureRate"] = "1.500000";
            casual["CollectionDropRate"] = "2.000000";
            casual["EnemyDropItemRate"] = "1.500000";
            casual["PlayerDamageRateAttack"] = "1.500000";
            casual["PlayerDamageRateDefense"] = "0.500000";
            casual["PalDamageRateAttack"] = "1.000000";
            casual["PalEggDefaultHatchingTime"] = "5.000000";
            casual["PalStomachDecreaceRate"] = "0.500000";
            casual["PlayerStomachDecreaceRate"] = "0.500000";
            casual["WorkSpeedRate"] = "1.500000";
            casual["DeathPenalty"] = "None";
            casual["bEnableInvaderEnemy"] = "False";
            map["Casual"] = casual;

            Dictionary<string, string> normal = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            normal["ExpRate"] = "1.000000";
            normal["PalCaptureRate"] = "1.000000";
            normal["CollectionDropRate"] = "1.000000";
            normal["EnemyDropItemRate"] = "1.000000";
            normal["PlayerDamageRateAttack"] = "1.000000";
            normal["PlayerDamageRateDefense"] = "1.000000";
            normal["PalDamageRateAttack"] = "1.000000";
            normal["PalEggDefaultHatchingTime"] = "10.000000";
            normal["PalStomachDecreaceRate"] = "1.000000";
            normal["PlayerStomachDecreaceRate"] = "1.000000";
            normal["WorkSpeedRate"] = "1.000000";
            normal["DeathPenalty"] = "Item";
            normal["bEnableInvaderEnemy"] = "True";
            map["Normal"] = normal;

            Dictionary<string, string> hard = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            hard["ExpRate"] = "0.700000";
            hard["PalCaptureRate"] = "0.800000";
            hard["CollectionDropRate"] = "1.000000";
            hard["EnemyDropItemRate"] = "0.500000";
            hard["PlayerDamageRateAttack"] = "0.800000";
            hard["PlayerDamageRateDefense"] = "1.500000";
            hard["PalDamageRateAttack"] = "0.800000";
            hard["PalEggDefaultHatchingTime"] = "72.000000";
            hard["PalStomachDecreaceRate"] = "1.000000";
            hard["PlayerStomachDecreaceRate"] = "1.000000";
            hard["WorkSpeedRate"] = "1.000000";
            hard["DeathPenalty"] = "All";
            hard["bEnableInvaderEnemy"] = "True";
            map["Hard"] = hard;

            return map;
        }

        private static HashSet<string> BuildAllPresetKeys()
        {
            HashSet<string> keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (KeyValuePair<string, Dictionary<string, string>> preset in Presets)
            {
                foreach (string key in preset.Value.Keys)
                {
                    keys.Add(key);
                }
            }
            return keys;
        }

        public static bool IsPresetKey(string key)
        {
            return !string.IsNullOrEmpty(key) && AllPresetKeys.Contains(key);
        }

        public static bool IsDecimalPresetKey(string key)
        {
            return !string.IsNullOrEmpty(key) && DecimalKeySet.Contains(key);
        }

        public static bool TryGetPreset(string difficulty, out Dictionary<string, string> preset)
        {
            if (string.IsNullOrEmpty(difficulty))
            {
                preset = null;
                return false;
            }
            return Presets.TryGetValue(difficulty, out preset);
        }

        public static string FormatSixDecimals(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return raw;
            }
            double parsed;
            if (double.TryParse(raw.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out parsed))
            {
                return parsed.ToString("0.000000", CultureInfo.InvariantCulture);
            }
            return raw.Trim();
        }

        public static string DetectMatchingDifficulty(Dictionary<string, string> currentValues)
        {
            if (currentValues == null)
            {
                return "None";
            }

            string[] order = new string[] { "Casual", "Normal", "Hard" };
            foreach (string name in order)
            {
                Dictionary<string, string> preset = Presets[name];
                bool allMatch = true;

                foreach (KeyValuePair<string, string> pair in preset)
                {
                    string actual;
                    if (!currentValues.TryGetValue(pair.Key, out actual) || actual == null)
                    {
                        allMatch = false;
                        break;
                    }

                    string normalizedActual = IsDecimalPresetKey(pair.Key)
                        ? FormatSixDecimals(actual)
                        : actual.Trim();

                    if (!string.Equals(normalizedActual, pair.Value, StringComparison.OrdinalIgnoreCase))
                    {
                        allMatch = false;
                        break;
                    }
                }

                if (allMatch)
                {
                    return name;
                }
            }

            return "None";
        }
    }
}
