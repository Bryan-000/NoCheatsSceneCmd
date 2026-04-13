namespace NoCheatsSceneCmd;

using BepInEx;
using GameConsole;
using GameConsole.Commands;
using HarmonyLib;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.AddressableAssets.ResourceLocators;
using UnityEngine.ResourceManagement.ResourceProviders;
using UnityDebug = UnityEngine.Debug;

[BepInPlugin(PluginInfo.GUID, PluginInfo.Name, PluginInfo.Version)]
public class Plugin : BaseUnityPlugin
{
    public static IEnumerable<string> SceneInstanceNames 
    { 
        get
        {
            if (field != default)
                return field;

            IResourceLocator MainAddressablesLocator = Addressables.ResourceLocators
                .FirstOrDefault(loc => loc.LocatorId == "AddressablesMainContentCatalog");

            field = from key in MainAddressablesLocator.Keys
                    where MainAddressablesLocator.Locate(key, typeof(SceneInstance), out _)
                    select key.ToString();

            return default;
        }
    }

    public void Awake() =>
        new Harmony(PluginInfo.GUID).PatchAll(typeof(Plugin));

    public static bool CanBeLoaded(string sceneName) =>
        SceneInstanceNames.Contains(sceneName);

    [HarmonyTranspiler] [HarmonyPatch(typeof(Scene), "Execute")]
    public static IEnumerable<CodeInstruction> Transgender(IEnumerable<CodeInstruction> instructions, ILGenerator il)
    {
        UnityDebug.Log("Transgender ran");
        MethodInfo con_CheatBlocker = AccessTools.Method(typeof(Console), "CheatBlocker");
        MethodInfo get_isDebugBuild = AccessTools.PropertyGetter(typeof(UnityDebug), "isDebugBuild");
        MethodInfo CanBeLoaded = AccessTools.Method(typeof(Plugin), "CanBeLoaded");
        MethodInfo IsSceneSpecial = AccessTools.Method(typeof(SceneHelper), "IsSceneSpecial");

        foreach (CodeInstruction instruction in instructions)
        {
            // Editing these instructions in GameConsole.Commands.Scene.Execute():
            // (C# Code: `if (con.CheatBlocker())`)

            // IL_0000: ldarg.1 :: Load con onto the evaluation stack
            // IL_0001: callvirt instance bool GameConsole.Console::CheatBlocker() :: call .CheatBlocker()
            // IL_0006: brfalse.s IL_0009 :: skip the return if CheatBlocker returned false
            // IL_0008: ret :: return

            // replace if (con.CheatBlocker()) with if (false)
            if (instruction.Calls(con_CheatBlocker)) // if the instruction is calling Console.CheatBlocker we know its IL_0001 since its never called anywhere else
            {
                yield return new(OpCodes.Pop); // pop `con` off of the evaluation stack
                yield return new(OpCodes.Ldc_I4_0); // false is actually just a 32 bit integer with the value 0,
                continue;                           // so put that on the evaluation stack to emulate Console.CheatBlocker returning false
            }

            // (C# Code:
            // 	 if (!Debug.isDebugBuild && SceneHelper.Instance.IsSceneSpecial(sceneName))
            //      Log.Info("Scene is special and cannot be loaded in release mode.");
            //
            // 	 else
            //      SceneHelper.LoadScene(sceneName); // <- we want this to ALWAYS run if the scene actually exists
            // )
            // so we make the if statement use our own method

            // we can do that by making either of the statements on either side of the && return false,
            // (IL Code:
            //  IL_002d: call bool Debug.get_isDebugBuild() -- call Debug.get_isDebugBuild() and put its return value on the evaluation stack
            //  IL_0032: brtrue.s IL_0055 -- if Debug.get_isDebugBuild() returned true, skip the if statement's contents
            //
            //  IL_0034: call !0 class SceneHelper.get_Instance() -- put SceneHelper.Instance on the evaluation stack
            //  IL_0039: ldloc.0 -- load sceneName onto the evaluation stack
            //  IL_003a: callvirt instance bool SceneHelper.IsSceneSpecial(string) -- call SceneHelper.IsSceneSpecial and put the return value on the LIBHRGJLBHrWBLJ H
            //  IL_003f: brfalse.s IL_0055 -- if SceneHelper.IsSceneSpecial(string) false, skip the if statement's contents
            //
            //  IL_0041: ldarg.0 -- load the GameConsole.Commands.Scene instance onto the evaluation stack
            //  IL_0042: call instance class plog.Logger GameConsole.Commands.Scene.get_Log() -- get the current instance's Plog.Logger
            //  IL_0047: ldstr "Scene is special and cannot be loaded in release mode." -- load string onto the evaluation stack
            //  IL_004c: ldnull -- these are default field entries being put onto the evaluation stack to be consumed by Log.Info
            //  IL_004d: ldnull
            //  IL_004e: ldnull
            //  IL_004f: callvirt instance void plog.Logger.Info()
            // )

            // so we're gonna replace `if (!Debug.isDebugBuild... ` with if `(!Plugin.CanBeLoaded(sceneName)... `
            if (instruction.Calls(get_isDebugBuild)) // Debug.isDebugBuild is only called once exactly where we wanna replace it
            {
                yield return new(OpCodes.Ldloc_0); // load `sceneName` onto the evaluation stack
                yield return new(OpCodes.Call, CanBeLoaded); // call our method

                continue;
            }

            // also replace `SceneHelper.Instance.IsSceneSpecial(sceneName)` with just `true`
            if (instruction.Calls(IsSceneSpecial))
            {
                yield return new(OpCodes.Pop); // pop off `ldloc.0`/`sceneName` off the evaluation stack
                yield return new(OpCodes.Pop); // pop off `SceneHelper.Instance` off the evaluation stack

                yield return new(OpCodes.Ldc_I4_1); // true is just a 32 bit integer with the value '1'
                continue;
            }

            // change scene is special text to "Couldn't find or can't load provided scene."
            if (instruction.opcode == OpCodes.Ldstr && instruction.operand.ToString().StartsWith("Scene is special"))
                instruction.operand = "Couldn't find or can't load provided scene.";

            // return the original instruction if we havent needed to edit it
            yield return instruction;
        }
    }
}