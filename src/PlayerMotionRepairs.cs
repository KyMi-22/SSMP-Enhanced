using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;

namespace Silksong.CoopAssist
{
    /// <summary>
    /// SSMP 0.5.38 already owns interpolation, prediction, carriers and coasting. The old
    /// player-only replacement filter is retired; keeping it would fight the carrier model
    /// and the native pause of prediction on lifts. What remains is the measured sampling
    /// repair: SSMP still compares an integer stopwatch with 16 ms, which silently halves
    /// the send cadence on a steady 60 FPS display. Only the first (rate-limit) read is
    /// replaced; the native 250 ms idle heartbeat is deliberately left untouched so idle
    /// players do not send 60 updates per second.
    /// </summary>
    internal static class PlayerMotionRepairs
    {
        static readonly ConditionalWeakTable<Stopwatch, PositionCadence> sendClocks = new ConditionalWeakTable<Stopwatch, PositionCadence>();
        static readonly MethodInfo Elapsed = AccessTools.PropertyGetter(typeof(Stopwatch), "ElapsedMilliseconds");
        static readonly MethodInfo Gate = AccessTools.Method(typeof(PlayerMotionRepairs), nameof(SampleElapsed));
        static long sampleGates;

        internal static double Now => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;

        internal static void Install()
        {
            var assembly = typeof(SSMP.SSMPPlugin).Assembly;
            var h = new Harmony("silksong.coopassist.playermotion");
            h.Patch(AccessTools.Method(assembly.GetType("SSMP.Game.Client.ClientManager", true), "OnHeroControllerUpdate"),
                transpiler: new HarmonyMethod(typeof(PlayerMotionRepairs), nameof(SamplingGate)));
        }

        static IEnumerable<CodeInstruction> SamplingGate(IEnumerable<CodeInstruction> input)
        {
            var code = new List<CodeInstruction>(input);
            var count = 0;
            var replaced = false;
            foreach (var instruction in code)
            {
                if (!instruction.Calls(Elapsed)) continue;
                count++;
                if (replaced) continue;
                // Both replacements keep the stack signature Stopwatch -> Int64.
                instruction.opcode = OpCodes.Call;
                instruction.operand = Gate;
                replaced = true;
            }
            if (count != 2 || !replaced)
                throw new InvalidOperationException("Position sampling target changed; expected two stopwatch reads");
            return code;
        }

        static long SampleElapsed(Stopwatch clock)
        {
            if (!sendClocks.GetValue(clock, _ => new PositionCadence()).Due(Now)) return 0;
            sampleGates++;
            return 17; // The native test is greater than the integer constant 16.
        }

        internal static string Report()
        {
            var text = "[Motion] native SSMP interpolation; position sampling gates=" + sampleGates +
                "; correction cap=" + RuntimeRepairs.LowLatency + ".";
            sampleGates = 0;
            return text;
        }
    }
}
