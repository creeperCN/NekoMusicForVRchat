// SPDX-License-Identifier: AGPL-3.0-only
using UnityEditor;
using UnityEngine;
using UdonSharp;
using UdonSharpEditor;

public static class KtvCompile
{
    public static void Run()
    {
        foreach (var name in new[] { "KtvDeck", "KtvWords" })
        {
            string path = "Assets/Ktv/" + name;
            if (AssetDatabase.LoadAssetAtPath<UdonSharpProgramAsset>(path + ".asset")) continue;
            var program = ScriptableObject.CreateInstance<UdonSharpProgramAsset>();
            program.sourceCsScript = AssetDatabase.LoadAssetAtPath<MonoScript>(path + ".cs");
            AssetDatabase.CreateAsset(program, path + ".asset");
        }
        AssetDatabase.SaveAssets();
        UdonSharpProgramAsset.CompileAllCsPrograms(true);
        AssetDatabase.SaveAssets();
        Debug.Log("KTV compile finished");
    }
}
