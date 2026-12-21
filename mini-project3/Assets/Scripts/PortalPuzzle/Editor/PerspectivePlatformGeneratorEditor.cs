#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace MiniProject.PortalPuzzle
{
    [CustomEditor(typeof(PerspectivePlatformGenerator))]
    public class PerspectivePlatformGeneratorEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            PerspectivePlatformGenerator generator = (PerspectivePlatformGenerator)target;

            // 繪製頂部狀態提示框
            EditorGUILayout.Space(5);
            EditorGUILayout.HelpBox(
                "【破碎傳送門浮空平台生成器 - 視線 100% 淨空與多分支探索版】\n" +
                "• 視線零遮擋保證：前方 130° 視野與傳送門軸線保留為純淨空域，平台嚴格生成於後方/側翼安全區。\n" +
                "• 豐富多分支可達網絡：生成 4~6 條獨立可達探索支線 (登高眺望台/左右兩翼大群島/低處後方環線)，每塊石板步步可跳。\n" +
                "• 防重疊保證：邊界保留懸空縫隙，石板 100% 有效站立面積，杜絕穿插重疊。",
                MessageType.Info
            );

            // 顯示當前即時換算數據
            EditorGUILayout.BeginVertical("box");
            EditorGUILayout.LabelField("📊 當前關卡與校準狀態", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("角色相機眼睛高度 (Eye Height):", $"{generator.CalculatedEyeHeight:F3} m");
            EditorGUILayout.LabelField("解答平台預期頂面高度 (Top Surface Y):", $"{generator.SolvedPlayerStandPos.y:F3} m");
            EditorGUILayout.LabelField("解答平台中心世界座標 (Center):", $"{generator.SolvedPlatformCenterPos}");
            
            if (generator.TotalPlatformCount > 0)
            {
                EditorGUILayout.LabelField("目前生成平台總數 (Total Platforms):", $"{generator.TotalPlatformCount} 個平台 (含 {generator.TotalBranchCount} 條探索支線)");
                EditorGUILayout.LabelField("解答視線防護狀態 (Sightline):", "✅ 100% 淨空無遮擋 (前方視野為純淨空域)");
            }
            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(8);

            // 操作按鈕群組
            GUI.backgroundColor = new Color(0.35f, 0.85f, 0.45f);
            if (GUILayout.Button("🚀 一鍵生成浮空平台 (含多分支探索路徑)", GUILayout.Height(38)))
            {
                Undo.RecordObject(generator, "Generate Floating Platforms");
                generator.GeneratePlatforms();
                EditorUtility.SetDirty(generator);
            }

            GUI.backgroundColor = Color.white;
            EditorGUILayout.BeginHorizontal();

            GUI.backgroundColor = new Color(0.95f, 0.45f, 0.45f);
            if (GUILayout.Button("🗑️ 清除所有平台", GUILayout.Height(28)))
            {
                Undo.RecordObject(generator, "Clear Floating Platforms");
                generator.ClearPlatforms();
                EditorUtility.SetDirty(generator);
            }

            GUI.backgroundColor = new Color(0.35f, 0.75f, 1.0f);
            if (GUILayout.Button("🎯 傳送玩家至解答點測試", GUILayout.Height(28)))
            {
                generator.TeleportPlayerToSolvedView();
            }

            EditorGUILayout.EndHorizontal();
            GUI.backgroundColor = Color.white;

            EditorGUILayout.Space(10);

            // 繪製其餘 Inspector 屬性
            DrawDefaultInspector();
        }
    }
}
#endif
