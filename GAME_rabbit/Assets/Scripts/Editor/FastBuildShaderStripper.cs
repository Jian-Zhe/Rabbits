using System.Collections.Generic;
using UnityEditor.Build;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace MiniProject.EditorTools
{
    /// <summary>
    /// Strips strictly unused shader variants during Player Builds to dramatically reduce
    /// URP/Lit ForwardLit and custom shader compilation times while preserving Forward+,
    /// SSAO, real-time main/additional lights, shadows, and fog.
    /// </summary>
    public class FastBuildShaderStripper : IPreprocessShaders
    {
        public int callbackOrder => 100;

        private static readonly string[] StrippedKeywordNames =
        {
            "DEBUG_DISPLAY",
            "EDITOR_VISUALIZATION",
            "DOTS_INSTANCING_ON",
            "_DBUFFER_MRT1",
            "_DBUFFER_MRT2",
            "_DBUFFER_MRT3",
            "_LIGHT_LAYERS",
            "_WRITE_RENDERING_LAYERS",
            "_LIGHT_COOKIES",
            "LIGHTMAP_ON",
            "DIRLIGHTMAP_COMBINED",
            "DYNAMICLIGHTMAP_ON",
            "SHADOWS_SHADOWMASK",
            "LIGHTMAP_SHADOW_MIXING",
            "PROBE_VOLUMES_L1",
            "PROBE_VOLUMES_L2",
            "_APV_LIGHTING_BUFFER",
            "_REFLECTION_PROBE_BLENDING",
            "_REFLECTION_PROBE_BOX_PROJECTION",
            "_REFLECTION_PROBE_ATLAS",
            "LOD_FADE_CROSSFADE",
            "_PARALLAXMAP",
            "_DETAIL_MULX2",
            "_DETAIL_SCALED"
        };

        private static readonly HashSet<string> StrippedShaderNames = new HashSet<string>
        {
            "SH_Vefects_URP_VFX_Character_Showoff",
            "SH_Vefects_Grid_01",
            "SH_Vefects_Extra_Billboard_01",
            "SH_Vefects_Extra_Grid_01"
        };

        private readonly ShaderKeyword[] strippedKeywords;

        public FastBuildShaderStripper()
        {
            strippedKeywords = new ShaderKeyword[StrippedKeywordNames.Length];
            for (int i = 0; i < StrippedKeywordNames.Length; i++)
            {
                strippedKeywords[i] = new ShaderKeyword(StrippedKeywordNames[i]);
            }
        }

        public void OnProcessShader(Shader shader, ShaderSnippetData snippet, IList<ShaderCompilerData> data)
        {
            if (shader == null || data == null || data.Count == 0)
                return;

            string shaderName = shader.name;
            if (!string.IsNullOrEmpty(shaderName))
            {
                foreach (string blocked in StrippedShaderNames)
                {
                    if (shaderName.Contains(blocked))
                    {
                        data.Clear();
                        return;
                    }
                }
            }

            for (int i = data.Count - 1; i >= 0; i--)
            {
                ShaderKeywordSet kwSet = data[i].shaderKeywordSet;
                bool shouldStrip = false;
                for (int k = 0; k < strippedKeywords.Length; k++)
                {
                    if (kwSet.IsEnabled(strippedKeywords[k]))
                    {
                        shouldStrip = true;
                        break;
                    }
                }

                if (shouldStrip)
                {
                    data.RemoveAt(i);
                }
            }
        }
    }
}
