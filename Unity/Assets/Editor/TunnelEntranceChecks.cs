using System;
#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
#endif

namespace DawnPassenger
{
    public static class TunnelEntranceChecks
    {
#if UNITY_EDITOR
        [MenuItem("Tools/Midnight Road Rule No. 7/Verify Tunnel Knock")]
#else
        public static void Main() => VerifyKnock();
#endif
        public static void VerifyKnock()
        {
            var cue = new TunnelKnockCue();
            Expect(!cue.Sample(50f, 0f), "Looking forward through the sign zone must not arm the knock.");
            Expect(!cue.Sample(65f, 0f), "Passing without looking right must stay quiet.");

            cue.Reset();
            Expect(!cue.Sample(38f, 45f), "Looking right before the sign zone must stay quiet.");
            Expect(!cue.Sample(50f, -45f), "Looking left at the sign distance must stay quiet.");
            Expect(!cue.Sample(65f, 0f), "Neither glance should arm the knock.");

            cue.Reset();
            Expect(!cue.Sample(50f, 45f), "Looking at the sign must not play the knock.");
            Expect(!cue.Sample(52f, 0f), "Returning to center inside the sign zone must stay quiet.");
            Expect(!cue.Sample(64f, 40f), "Passing the sign while looking right must stay quiet.");
            Expect(cue.Sample(65f, 4f), "The first forward glance past the sign must trigger the knock.");
            Expect(!cue.Sample(66f, 0f), "The knock must not repeat on the same run.");

            cue.Reset();
            Expect(!cue.Sample(65f, 0f), "Reset must clear the stored glance.");
            Expect(!cue.Sample(50f, 45f) && cue.Sample(65f, 0f), "A fresh run can trigger the knock again.");
#if UNITY_EDITOR
            Debug.Log("Tunnel knock checks passed.");
#else
            Console.WriteLine("Tunnel knock checks passed.");
#endif
        }

        private static void Expect(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
