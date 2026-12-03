// Outlastaphobia - Megalophobia level: compiles every shader the level's materials use for Android
// (Quest), without switching the build target or building a player.
// Menu: Tools > Outlastaphobia > Megalophobia > Check Shaders For Android
// Command line: -executeMethod Outlastaphobia.Megalophobia.EditorTools.MegalophobiaShaderCheck.RunFromCommandLine

using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace Outlastaphobia.Megalophobia.EditorTools
{
    public static class MegalophobiaShaderCheck
    {
        const string MaterialDir = "Assets/Scenes/Megalophobia/Materials";
        const string Tag = "[Megalophobia Shaders] ";

        static readonly ShaderCompilerPlatform[] Platforms = { ShaderCompilerPlatform.Vulkan, ShaderCompilerPlatform.GLES3x };

        [MenuItem("Tools/Outlastaphobia/Megalophobia/Check Shaders For Android")]
        public static void RunMenu()
        {
            int errors = Run();
            if (!Application.isBatchMode)
                EditorUtility.DisplayDialog("Megalophobia", errors == 0
                    ? "Every shader used by the level compiles for Android (Vulkan and GLES3)."
                    : errors + " shader compile error(s) for Android. See the Console.", "OK");
        }

        public static void RunFromCommandLine()
        {
            EditorApplication.Exit(Run() == 0 ? 0 : 1);
        }

        /// <summary>Returns the number of programs that failed to compile.</summary>
        static int Run()
        {
            // Materials the generated scene uses, plus the vignette (its material is copied at runtime).
            var materials = new List<Material>();
            foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { MaterialDir }))
                materials.Add(AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid)));

            int compiled = 0, failed = 0;
            var seen = new HashSet<string>();
            foreach (Material material in materials)
            {
                if (material == null || material.shader == null) continue;
                Shader shader = material.shader;
                string[] keywords = material.shaderKeywords;
                string key = shader.name + "|" + string.Join(",", keywords);
                if (!seen.Add(key)) continue;

                ShaderData data = ShaderUtil.GetShaderData(shader);
                for (int s = 0; s < data.SubshaderCount; s++)
                {
                    ShaderData.Subshader subshader = data.GetSubshader(s);
                    for (int p = 0; p < subshader.PassCount; p++)
                    {
                        ShaderData.Pass pass = subshader.GetPass(p);
                        foreach (ShaderCompilerPlatform platform in Platforms)
                        {
                            foreach (ShaderType stage in new[] { ShaderType.Vertex, ShaderType.Fragment })
                            {
                                if (!pass.HasShaderStage(stage)) continue;
                                ShaderData.VariantCompileInfo info = pass.CompileVariant(stage, keywords, platform, BuildTarget.Android, false);
                                compiled++;
                                if (info.Success) continue;
                                failed++;
                                var messages = new List<string>();
                                foreach (ShaderMessage m in info.Messages) messages.Add(m.message + " (line " + m.line + ")");
                                Debug.LogError(Tag + shader.name + ", subshader " + s + ", pass '" + pass.Name + "', " + stage + ", " + platform +
                                               " [" + string.Join(" ", keywords) + "]: " + string.Join("; ", messages));
                            }
                        }
                    }
                }
            }
            Debug.Log(Tag + (failed == 0 ? "OK" : "FAILED") + ": " + compiled + " programs compiled for Android from " +
                      seen.Count + " shader/keyword combinations, " + failed + " failed.");
            return failed;
        }
    }
}
