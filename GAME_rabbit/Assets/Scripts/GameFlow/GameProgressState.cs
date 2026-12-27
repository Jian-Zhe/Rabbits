using UnityEngine;

namespace MiniProject.GameFlow
{
    public enum AltarVisitStage
    {
        Act1_TailOnly = 0,
        Act2_WorldRules = 1
    }

    /// <summary>
    /// Cross-scene & persistent progression + Armillary Sphere world parameter state:
    /// - TailLength01 (1.0 = Long Tail default, 0.0 = Short Tail; <= 0.35 sets TailSetToShort = true)
    /// - WorldSkyBrightness01 (0.0 = Dark Moody, 1.0 = Luminous White)
    /// - WorldDecorLevel01 (0.0 = Minimalist Stone, 1.0 = Lush Sacred Garden & Crystals)
    /// - WorldBgmVolume01 (0.0 = Silent, 1.0 = Full Volume)
    /// - KingRingInserted / KingModeUnlocked (inserting the loose small ring unlocks "Play as King" on Main Menu)
    /// </summary>
    public static class GameProgressState
    {
        private const string PrefKeyTailSetToShort    = "Rabbits_Progress_TailSetToShort";
        private const string PrefKeyLevel2Cleared     = "Rabbits_Progress_Level2Cleared";
        private const string PrefKeyKingModeUnlocked  = "Rabbits_Progress_KingModeUnlocked";
        private const string PrefKeyKingRingInserted  = "Rabbits_Progress_KingRingInserted";
        private const string PrefKeyTailLength01      = "Rabbits_World_TailLength01";
        private const string PrefKeySkyBrightness01   = "Rabbits_World_SkyBrightness01";
        private const string PrefKeyDecorLevel01      = "Rabbits_World_DecorLevel01";
        private const string PrefKeyBgmVolume01       = "Rabbits_World_BgmVolume01";
        private const string PrefKeyLastPlayedScene   = "Rabbits_Progress_LastPlayedScene";
        private const string PrefKeyLastAltarStage    = "Rabbits_Progress_LastAltarStage";

        public static AltarVisitStage NextAltarVisitStage { get; set; } = AltarVisitStage.Act1_TailOnly;
        public static bool HasExplicitAltarVisitStage { get; set; } = false;
        public static bool PendingOpeningFamilyDialogue { get; set; } = false;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetTransientStatics()
        {
            HasExplicitAltarVisitStage = false;
            PendingOpeningFamilyDialogue = false;
        }

        public static bool HasSavedProgress =>
            !string.IsNullOrEmpty(LastPlayedScene) || TailSetToShort || Level2Cleared || KingModeUnlocked || KingRingInserted;

        public static string LastPlayedScene
        {
            get => PlayerPrefs.GetString(PrefKeyLastPlayedScene, string.Empty);
            set
            {
                PlayerPrefs.SetString(PrefKeyLastPlayedScene, value ?? string.Empty);
                PlayerPrefs.Save();
            }
        }

        public static AltarVisitStage LastAltarVisitStage
        {
            get => (AltarVisitStage)PlayerPrefs.GetInt(PrefKeyLastAltarStage, (int)AltarVisitStage.Act1_TailOnly);
            set
            {
                PlayerPrefs.SetInt(PrefKeyLastAltarStage, (int)value);
                PlayerPrefs.Save();
            }
        }

        public static void RecordCurrentPlayableScene(string sceneName)
        {
            if (sceneName != "RabbitKingdom_Night" &&
                sceneName != "Level1_Main" &&
                sceneName != "BossArena" &&
                sceneName != "AltarSanctuary" &&
                sceneName != "BrokenPortalScene" &&
                sceneName != "InfiniteStairsScene")
                return;

            PlayerPrefs.SetString(PrefKeyLastPlayedScene, sceneName);
            if (sceneName == "AltarSanctuary")
            {
                AltarVisitStage stage = HasExplicitAltarVisitStage
                    ? NextAltarVisitStage
                    : (Level2Cleared ? AltarVisitStage.Act2_WorldRules : AltarVisitStage.Act1_TailOnly);
                PlayerPrefs.SetInt(PrefKeyLastAltarStage, (int)stage);
            }
            PlayerPrefs.Save();
        }

        public static void ClearLastPlayedScene()
        {
            PlayerPrefs.DeleteKey(PrefKeyLastPlayedScene);
            PlayerPrefs.DeleteKey(PrefKeyLastAltarStage);
            PlayerPrefs.Save();
        }

        public static bool TailSetToShort
        {
            get => PlayerPrefs.GetInt(PrefKeyTailSetToShort, 0) == 1;
            set
            {
                PlayerPrefs.SetInt(PrefKeyTailSetToShort, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        /// <summary>
        /// Continuous protagonist rabbit tail length (1.0 = Long Tail default across all levels, 0.0 = Short Tail).
        /// </summary>
        public static float TailLength01
        {
            get => Mathf.Clamp01(PlayerPrefs.GetFloat(PrefKeyTailLength01, 1.0f));
            set
            {
                float v = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(PrefKeyTailLength01, v);
                if (v <= 0.35f)
                    PlayerPrefs.SetInt(PrefKeyTailSetToShort, 1);
                PlayerPrefs.Save();
            }
        }

        public static float WorldSkyBrightness01
        {
            get => Mathf.Clamp01(PlayerPrefs.GetFloat(PrefKeySkyBrightness01, 0.22f));
            set
            {
                PlayerPrefs.SetFloat(PrefKeySkyBrightness01, Mathf.Clamp01(value));
                PlayerPrefs.Save();
            }
        }

        public static float WorldDecorLevel01
        {
            get => Mathf.Clamp01(PlayerPrefs.GetFloat(PrefKeyDecorLevel01, 0.35f));
            set
            {
                PlayerPrefs.SetFloat(PrefKeyDecorLevel01, Mathf.Clamp01(value));
                PlayerPrefs.Save();
            }
        }

        public static float WorldBgmVolume01
        {
            get => Mathf.Clamp01(PlayerPrefs.GetFloat(PrefKeyBgmVolume01, 0.65f));
            set
            {
                PlayerPrefs.SetFloat(PrefKeyBgmVolume01, Mathf.Clamp01(value));
                PlayerPrefs.Save();
            }
        }

        public static bool Level2Cleared
        {
            get => PlayerPrefs.GetInt(PrefKeyLevel2Cleared, 0) == 1;
            set
            {
                PlayerPrefs.SetInt(PrefKeyLevel2Cleared, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        public static bool KingRingInserted
        {
            get => PlayerPrefs.GetInt(PrefKeyKingRingInserted, 0) == 1;
            set
            {
                PlayerPrefs.SetInt(PrefKeyKingRingInserted, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        public static bool KingModeUnlocked
        {
            get => PlayerPrefs.GetInt(PrefKeyKingModeUnlocked, 0) == 1;
            set
            {
                PlayerPrefs.SetInt(PrefKeyKingModeUnlocked, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        /// <summary>
        /// Resets all Armillary Sphere world parameter rings (tail length back to Long Tail 1.0,
        /// sky brightness, decorations, BGM volume) while preserving chapter progression flags
        /// such as TailSetToShort / Level2Cleared / KingModeUnlocked.
        /// </summary>
        public static void ResetArmillaryWorldParameters()
        {
            PlayerPrefs.SetFloat(PrefKeyTailLength01, 1.0f);
            PlayerPrefs.SetFloat(PrefKeySkyBrightness01, 0.22f);
            PlayerPrefs.SetFloat(PrefKeyDecorLevel01, 0.35f);
            PlayerPrefs.SetFloat(PrefKeyBgmVolume01, 0.65f);
            PlayerPrefs.Save();
        }

        public static void ResetAllProgress()
        {
            PlayerPrefs.DeleteKey(PrefKeyTailSetToShort);
            PlayerPrefs.DeleteKey(PrefKeyLevel2Cleared);
            PlayerPrefs.DeleteKey(PrefKeyKingModeUnlocked);
            PlayerPrefs.DeleteKey(PrefKeyKingRingInserted);
            PlayerPrefs.DeleteKey(PrefKeyTailLength01);
            PlayerPrefs.DeleteKey(PrefKeySkyBrightness01);
            PlayerPrefs.DeleteKey(PrefKeyDecorLevel01);
            PlayerPrefs.DeleteKey(PrefKeyBgmVolume01);
            PlayerPrefs.DeleteKey(PrefKeyLastPlayedScene);
            PlayerPrefs.DeleteKey(PrefKeyLastAltarStage);
            PlayerPrefs.Save();
            NextAltarVisitStage = AltarVisitStage.Act1_TailOnly;
            PendingOpeningFamilyDialogue = false;
        }
    }
}
