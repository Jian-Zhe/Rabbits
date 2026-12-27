using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using MiniProject.Audio;
using MiniProject.Portals;

namespace MiniProject.EditorTools
{
    /// <summary>
    /// Full Audio Pipeline Setup:
    /// - Level 2-1 (BrokenPortalScene): level2-1.wav continuous loop + Dungeon Music Reverb + 3D Torches + Stone Dungeon ReverbZone
    /// - Level 2-2 (InfiniteStairsScene): level2-2.wav (6s silent gap) + Ethereal Abyss Music Reverb
    ///   + inspiration.wav one-shot smooth crossfade on footprint loop closure
    ///   + flame.wav 3D spatial fly-by whoosh on jumping into the void
    ///   + 3D Torches + Abyss Hall ReverbZone
    /// - Level1_Main, BossArena, RabbitKingdom_Night: 3D spatial AudioSources + scene-tailored AudioReverbZones
    /// - Audio Importers: stereo preserved for music; forceToMono = true on 3D positional SFX for crisp directional localization.
    /// </summary>
    public static class LevelAudioSetupTool
    {
        private const string Bgm21Path = "Assets/Audio/level2-1.wav";
        private const string Bgm22Path = "Assets/Audio/level2-2.wav";
        private const string InspirationPath = "Assets/Audio/inspiration.wav";
        private const string FlamePath = "Assets/Audio/flame.wav";
        private const string TorchFirePath = "Assets/Audio/torch_fire.wav";

        private const string BrokenPortalScenePath = "Assets/Scenes/BrokenPortalScene.unity";
        private const string InfiniteStairsPath = "Assets/Scenes/InfiniteStairsScene.unity";
        private const string Level1MainPath = "Assets/Scenes/Level1_Main.unity";
        private const string BossArenaPath = "Assets/Scenes/BossArena.unity";
        private const string RabbitKingdomPath = "Assets/Scenes/RabbitKingdom_Night.unity";
        private const string Level1TorchPrefabPath = "Assets/Level1/prefab/Torch_A.prefab";

        [MenuItem("Tools/Audio/Setup Level2 BGM And Torch Fire Audio")]
        public static void RunSetup()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("[LevelAudioSetupTool] Please exit Play Mode first.");
                return;
            }

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            // 1. Optimize Audio Importers:
            //    - Stereo BGM music: keep full stereo (forceToMono = false), Streaming
            //    - 3D Positional SFX: forceToMono = true so Unity 3D panner localizes L/R/Front/Back sharply!
            OptimizeAudioClip(Bgm21Path, AudioClipLoadType.Streaming, forceToMono: false);
            OptimizeAudioClip(Bgm22Path, AudioClipLoadType.Streaming, forceToMono: false);
            OptimizeAudioClip(InspirationPath, AudioClipLoadType.Streaming, forceToMono: false);
            OptimizeAudioClip(TorchFirePath, AudioClipLoadType.CompressedInMemory, forceToMono: true);
            OptimizeAudioClip(FlamePath, AudioClipLoadType.DecompressOnLoad, forceToMono: true);

            ConfigureSfxFolderMono("Assets/Resources/SFX", AudioClipLoadType.DecompressOnLoad);
            ConfigureSfxFolderMono("Assets/Level1/Audio", AudioClipLoadType.DecompressOnLoad);
            OptimizeAudioClip("Assets/Level1/Audio/maou_game_dangeon16.mp3", AudioClipLoadType.Streaming, forceToMono: false);

            AudioClip clip21 = AssetDatabase.LoadAssetAtPath<AudioClip>(Bgm21Path);
            AudioClip clip22 = AssetDatabase.LoadAssetAtPath<AudioClip>(Bgm22Path);
            AudioClip clipInspiration = AssetDatabase.LoadAssetAtPath<AudioClip>(InspirationPath);
            AudioClip clipFlame = AssetDatabase.LoadAssetAtPath<AudioClip>(FlamePath);
            AudioClip clipTorch = AssetDatabase.LoadAssetAtPath<AudioClip>(TorchFirePath);

            if (clip21 == null || clip22 == null || clipTorch == null || clipInspiration == null || clipFlame == null)
            {
                Debug.LogError("[LevelAudioSetupTool] Missing one or more clips in Assets/Audio/ (level2-1, level2-2, inspiration, flame, torch_fire)!");
                return;
            }

            string originalScene = SceneManager.GetActiveScene().path;

            // 2. BrokenPortalScene (Level 2-1 Broken Portal)
            ConfigureLevel2Scene(
                BrokenPortalScenePath,
                clip21,
                bgmVolume: 0.40f,
                loopGapSeconds: 0f,
                clipTorch: clipTorch,
                musicRoom: -780f, musicRoomHF: -520f, musicDecay: 2.05f, musicRefl: -620f, musicRev: -220f,
                zoneRoom: -780, zoneRoomHF: -550, zoneDecay: 1.95f, zoneRefl: -550, zoneRev: -80,
                clipInspiration: null,
                clipFlame: null);

            // 3. InfiniteStairsScene (Level 2-2 Infinite Staircase)
            ConfigureLevel2Scene(
                InfiniteStairsPath,
                clip22,
                bgmVolume: 0.62f,
                loopGapSeconds: 6.0f,
                clipTorch: clipTorch,
                musicRoom: -640f, musicRoomHF: -420f, musicDecay: 2.65f, musicRefl: -520f, musicRev: -120f,
                zoneRoom: -680, zoneRoomHF: -450, zoneDecay: 2.45f, zoneRefl: -480, zoneRev: 80,
                clipInspiration: clipInspiration,
                clipFlame: clipFlame);

            // 4. Spatialize & Add Tailored Reverb Zones to Level1_Main, BossArena, RabbitKingdom_Night
            ConfigureOtherPlayableScene(Level1MainPath, zoneRoom: -950, zoneRoomHF: -620, zoneDecay: 1.55f, zoneRefl: -680, zoneRev: -240);
            ConfigureOtherPlayableScene(BossArenaPath, zoneRoom: -820, zoneRoomHF: -520, zoneDecay: 1.85f, zoneRefl: -580, zoneRev: -160);
            ConfigureOtherPlayableScene(RabbitKingdomPath, zoneRoom: -1350, zoneRoomHF: -900, zoneDecay: 1.05f, zoneRefl: -1050, zoneRev: -620);

            // 5. Attach 3D torch_fire.wav to Level1 Torch_A.prefab
            ConfigureTorchPrefab(Level1TorchPrefabPath, clipTorch);

            // Restore original open scene
            if (!string.IsNullOrEmpty(originalScene))
            {
                EditorSceneManager.OpenScene(originalScene, OpenSceneMode.Single);
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[LevelAudioSetupTool] Complete! Wired inspiration.wav crossfade, flame.wav 3D fly-by, 3D spatial SFX (forceToMono), and atmospheric Reverb across all playable scenes.");
        }

        private static void ConfigureLevel2Scene(
            string scenePath,
            AudioClip bgmClip,
            float bgmVolume,
            float loopGapSeconds,
            AudioClip clipTorch,
            float musicRoom, float musicRoomHF, float musicDecay, float musicRefl, float musicRev,
            int zoneRoom, int zoneRoomHF, float zoneDecay, int zoneRefl, int zoneRev,
            AudioClip clipInspiration,
            AudioClip clipFlame)
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath) == null) return;
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

            // Level BGM player + dedicated atmospheric Music Reverb
            GameObject bgmObj = GameObject.Find("Level_BGM_Player");
            if (bgmObj == null)
                bgmObj = new GameObject("Level_BGM_Player");

            LevelBgmPlayer bgm = bgmObj.GetComponent<LevelBgmPlayer>();
            if (bgm == null) bgm = bgmObj.AddComponent<LevelBgmPlayer>();
            bgm.Configure(bgmClip, bgmVolume, loopGapSeconds, fadeSeconds: 1.2f);
            bgm.ConfigureReverb(true, musicRoom, musicRoomHF, musicDecay, musicRefl, musicRev);
            EditorUtility.SetDirty(bgm);

            // Wire inspiration.wav to PenroseFootprintPuzzle (Level 2-2)
            if (clipInspiration != null)
            {
                PenroseFootprintPuzzle fp = Object.FindAnyObjectByType<PenroseFootprintPuzzle>();
                if (fp != null)
                {
                    fp.ConfigureInspirationBgm(clipInspiration, crossfadeSeconds: 3.0f, targetVolume: 0.30f);
                    EditorUtility.SetDirty(fp);
                }
            }

            // Wire flame.wav to PenroseVoidFinale (Level 2-2)
            if (clipFlame != null)
            {
                PenroseVoidFinale vf = Object.FindAnyObjectByType<PenroseVoidFinale>();
                if (vf == null)
                {
                    GameObject vfObj = new GameObject("Level2_Void_Finale");
                    vf = vfObj.AddComponent<PenroseVoidFinale>();
                }
                vf.ConfigureVoidAudio(clipFlame, volume: 0.90f);
                EditorUtility.SetDirty(vf);
            }

            // Attach 3D proximity fire crackle to every DungeonTorchLight
            DungeonTorchLight[] torches = Object.FindObjectsByType<DungeonTorchLight>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            int torchCount = 0;
            for (int i = 0; i < torches.Length; i++)
            {
                if (torches[i] == null) continue;
                TorchFireAudio tfa = torches[i].GetComponent<TorchFireAudio>();
                if (tfa == null) tfa = torches[i].gameObject.AddComponent<TorchFireAudio>();
                tfa.Configure(clipTorch, targetVolume: 0.65f, minDist: 1.0f, maxDist: 7.5f);
                EditorUtility.SetDirty(tfa);
                torchCount++;
            }

            // Scene-wide 3D AudioReverbZone
            EnsureSceneReverbZone(zoneRoom, zoneRoomHF, zoneDecay, zoneRefl, zoneRev);

            // Ensure all non-BGM AudioSources in scene use 3D spatial blend + reverb zone
            int spatialized = SpatializeSceneSfxSources();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, scenePath);
            Debug.Log($"[LevelAudioSetupTool] {scenePath}: BGM='{bgmClip.name}' (gap={loopGapSeconds:F1}s, reverb decay={musicDecay:F2}s), Torches={torchCount}, 3D SFX sources={spatialized}.");
        }

        private static void ConfigureOtherPlayableScene(
            string scenePath,
            int zoneRoom, int zoneRoomHF, float zoneDecay, int zoneRefl, int zoneRev)
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath) == null) return;
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

            EnsureSceneReverbZone(zoneRoom, zoneRoomHF, zoneDecay, zoneRefl, zoneRev);
            int spatialized = SpatializeSceneSfxSources();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, scenePath);
            Debug.Log($"[LevelAudioSetupTool] {scenePath}: ReverbZone (decay={zoneDecay:F2}s) & 3D SFX sources={spatialized}.");
        }

        private static void EnsureSceneReverbZone(int room, int roomHF, float decayTime, int reflections, int reverb)
        {
            GameObject zoneObj = GameObject.Find("Scene_AudioReverbZone");
            if (zoneObj == null)
                zoneObj = new GameObject("Scene_AudioReverbZone");

            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            zoneObj.transform.position = playerObj != null ? playerObj.transform.position : Vector3.zero;
            AudioReverbZone zone = zoneObj.GetComponent<AudioReverbZone>();
            if (zone == null) zone = zoneObj.AddComponent<AudioReverbZone>();

            zone.minDistance = 400f;
            zone.maxDistance = 600f;
            zone.reverbPreset = AudioReverbPreset.User;
            zone.room = room;
            zone.roomHF = roomHF;
            zone.roomLF = -100;
            zone.decayTime = decayTime;
            zone.decayHFRatio = 0.72f;
            zone.reflections = reflections;
            zone.reflectionsDelay = 0.020f;
            zone.reverb = reverb;
            zone.reverbDelay = 0.040f;
            zone.HFReference = 5000f;
            zone.LFReference = 250f;
            zone.diffusion = 92f;
            zone.density = 95f;
            EditorUtility.SetDirty(zone);
        }

        private static int SpatializeSceneSfxSources()
        {
            AudioSource[] allSources = Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            int count = 0;
            for (int i = 0; i < allSources.Length; i++)
            {
                AudioSource src = allSources[i];
                if (src == null) continue;

                // Keep BGM channels 2D stereo (they have dedicated Music Reverb filters)
                if (src.GetComponent<LevelBgmPlayer>() != null || src.GetComponentInParent<LevelBgmPlayer>() != null)
                    continue;

                // Keep TorchFireAudio's exact Linear proximity rolloff intact
                if (src.GetComponent<TorchFireAudio>() != null)
                {
                    src.bypassReverbZones = false;
                    src.reverbZoneMix = 1.0f;
                    EditorUtility.SetDirty(src);
                    count++;
                    continue;
                }

                // Make all other SFX AudioSources 3D spatial & reverb-enabled
                src.spatialBlend = 1.0f;
                src.rolloffMode = AudioRolloffMode.Logarithmic;
                if (src.minDistance < 0.8f) src.minDistance = 1.0f;
                if (src.maxDistance < 12f || src.maxDistance > 100f) src.maxDistance = 22f;
                src.spread = 22f;
                src.dopplerLevel = 0f;
                src.bypassReverbZones = false;
                src.reverbZoneMix = 1.0f;
                EditorUtility.SetDirty(src);
                count++;
            }
            return count;
        }

        private static void ConfigureTorchPrefab(string prefabPath, AudioClip clipTorch)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) == null) return;

            GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                TorchFireAudio tfa = root.GetComponent<TorchFireAudio>();
                if (tfa == null) tfa = root.AddComponent<TorchFireAudio>();
                tfa.Configure(clipTorch, targetVolume: 0.58f, minDist: 1.0f, maxDist: 7.5f);
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                Debug.Log($"[LevelAudioSetupTool] Attached 3D proximity torch_fire to {prefabPath}.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void ConfigureSfxFolderMono(string folderPath, AudioClipLoadType loadType)
        {
            if (!AssetDatabase.IsValidFolder(folderPath)) return;
            string[] guids = AssetDatabase.FindAssets("t:AudioClip", new[] { folderPath });
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                string fileName = Path.GetFileName(path);
                if (fileName.Contains("決定ボタン") || fileName.Contains("maou_game_dangeon16")) continue; // UI click & BGM stay as-is
                OptimizeAudioClip(path, loadType, forceToMono: true);
            }
        }

        private static void OptimizeAudioClip(string assetPath, AudioClipLoadType loadType, bool forceToMono)
        {
            AudioImporter importer = AssetImporter.GetAtPath(assetPath) as AudioImporter;
            if (importer == null) return;

            bool changed = false;
            if (importer.forceToMono != forceToMono)
            {
                importer.forceToMono = forceToMono;
                changed = true;
            }

            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            if (settings.loadType != loadType)
            {
                settings.loadType = loadType;
                changed = true;
            }
            if (loadType == AudioClipLoadType.DecompressOnLoad && !settings.preloadAudioData)
            {
                settings.preloadAudioData = true;
                changed = true;
            }
            if (settings.compressionFormat != AudioCompressionFormat.Vorbis)
            {
                settings.compressionFormat = AudioCompressionFormat.Vorbis;
                settings.quality = 0.75f;
                changed = true;
            }
            if (changed)
            {
                importer.defaultSampleSettings = settings;
                importer.SaveAndReimport();
            }
        }
    }
}
