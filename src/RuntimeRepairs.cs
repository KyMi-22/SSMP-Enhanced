using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine.SceneManagement;

namespace Silksong.CoopAssist
{
    internal static class RuntimeRepairs
    {
        static readonly Assembly Ssmp = typeof(SSMP.SSMPPlugin).Assembly;
        static Type T(string name) => Ssmp.GetType(name, true);
        static readonly MethodInfo Canonical = AccessTools.Method(T("SSMP.Util.SceneUtil"), "GetCurrentSceneName");
        public static bool LowLatency = true;

        public static void Install()
        {
            var h = new Harmony("silksong.coopassist.repairs");

            // SSMP 0.5.38 compares the scene-host transfer name with Unity's active
            // scene directly. When the gameplay room is a loaded subscene those names
            // differ; rewriting only the packet's name to the active subscene lets the
            // complete native transfer run (entity manager, arena and co-op save).
            h.Patch(AccessTools.Method(T("SSMP.Game.Client.ClientManager"), "OnSceneHostTransfer"),
                prefix: new HarmonyMethod(typeof(RuntimeRepairs), nameof(BeforeTransfer)));
            h.Patch(AccessTools.Method(T("SSMP.Fsm.PredictiveInterpolation"), "AdaptToRTT"),
                postfix: new HarmonyMethod(typeof(RuntimeRepairs), nameof(AfterTiming)));
            // This debug-only routine walks every FSM/state/action two seconds after every
            // scene load and writes one line per reader. Keep cheap timing metrics instead.
            h.Patch(AccessTools.Method(T("SSMP.Game.Client.Save.CoopSave"), "LogStoryReadersNow"),
                prefix: new HarmonyMethod(typeof(RuntimeRepairs), nameof(SkipStoryReaderDump)));
        }

        static bool SkipStoryReaderDump() => false;
        static object V(object obj, string name) => ReflectionCache.Get(obj, name);
        static bool B(object obj, string name) => V(obj, name) is bool b && b;

        static void BeforeTransfer(object __instance, object __0)
        {
            var scene = V(__0, "SceneName") as string;
            var active = SceneManager.GetActiveScene().name;
            if (active == scene || (string) Canonical.Invoke(null, null) != scene) return;
            ReflectionCache.Set(__0, "SceneName", active);
        }

        static void AfterTiming(float __0, ref float ____adaptedCorrectionTime)
        {
            if (!LowLatency || __0 < 0 || __0 > 120) return;
            var cap = __0 <= 60 ? .03f : .06f;
            // This runs for every replica, every frame. Field injection avoids boxing two
            // floats and invoking reflection repeatedly in a scene full of creatures.
            if (____adaptedCorrectionTime > cap) ____adaptedCorrectionTime = cap;
        }
    }
}
