namespace NoCheatsSceneCmd;

using BepInEx;
using GameConsole;
using GameConsole.Commands;
using HarmonyLib;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;

[BepInPlugin(PluginInfo.GUID, PluginInfo.Name, PluginInfo.Version)]
public class Plugin : BaseUnityPlugin
{
    public void Awake() =>
        new Harmony(PluginInfo.GUID).PatchAll(typeof(Plugin));

    [HarmonyTranspiler] [HarmonyPatch(typeof(Scene), "Execute")]
    public static IEnumerable<CodeInstruction> Transgender(IEnumerable<CodeInstruction> instructions)
    {
        MethodInfo con_CheatBlocker = AccessTools.Method(typeof(Console), "CheatBlocker");
        MethodInfo get_isDebugBuild = AccessTools.PropertyGetter(typeof(UnityEngine.Debug), "isDebugBuild");

        foreach (CodeInstruction instruction in instructions)
        {
            // replace if (con.CheatBlocker()) with if (false)
            if (instruction.Calls(con_CheatBlocker))
            {
                yield return new(OpCodes.Pop); // pop con off of the evaluation stack
                yield return new(OpCodes.Ldc_I4_0); // false is actually just a 32 bit integer with the value 0
            }

            // replace if (!Debug.isDebugBuild... if (!true...
            else if (instruction.Calls(get_isDebugBuild))
                yield return new(OpCodes.Ldc_I4_1); // same with true but the value 1

            else yield return instruction;
        }
    }
}