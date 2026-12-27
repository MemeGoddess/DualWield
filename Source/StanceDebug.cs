using System.Text;
using DualWield.Extensions;
using DualWield.Storage;
using HarmonyLib;
using Tacticowl.DualWield;
using UnityEngine;
using Verse;

namespace DualWield
{
#if DEBUG
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.GetInspectString))]
    public class StanceDebug
    {
        public static void Postfix(Pawn __instance, ref string __result)
        {
            var stanceString = __instance.GetStanceText();
            __result += stanceString;
        } 
    }

    public static class StanceText
    {
        public static string GetStanceText(this Pawn pawn)
        {
            var component = DualWieldUtility.Component;
            if (pawn == null || component == null)
                return "";
            var state = component.GetOrCreatePawnState(pawn);

            var arms = GetArmStateText(state, Find.TickManager?.TicksGame ?? 0);
            var stance = pawn.stances.curStance;
            var stanceTest = stance.GetType().Name.Colorize(stance.StanceBusy ? Color.red : Color.green);

            return "\n" + stanceTest + arms;
        }

        private static string GetArmStateText(DualWieldPawnState state, int nowTick)
        {
            var text = new StringBuilder();
            foreach (var arm in state.armSlots)
            {
                var armName = string.IsNullOrEmpty(arm.Name) ? $"Arm (part {arm.partIndex})" : arm.Name;
                var equipment = arm.BoundWeapon?.LabelNoParenthesisCap;
                if (string.IsNullOrEmpty(equipment) && arm.boundEquipmentThingId != -1)
                    equipment = $"weapon #{arm.boundEquipmentThingId}";
                else if (string.IsNullOrEmpty(equipment) && arm.boundAsSecondary != -1)
                    equipment = $"secondary for #{arm.boundAsSecondary}";
                equipment ??= "free";

                text.Append("\n").Append(armName).Append(": ").Append(equipment).Append(" | ");
                if (arm.reservationType == ReservationType.None)
                {
                    text.Append("Idle (<color=green>0</color> ticks)");
                    continue;
                }

                var ticksLeft = arm.untilTick - nowTick;
                text.Append(arm.reservationType).Append(" (")
                    .Append("<color=red>").Append(ticksLeft).Append("</color> ticks)");

                var verbText = GetVerbText(arm.Verb);
                if (!string.IsNullOrEmpty(verbText))
                    text.Append(" ").Append(verbText);
            }

            return text.ToString();
        }

        private static string GetVerbText(Verb verb)
        {
            if (verb == null)
                return "";

            var action = verb.maneuver?.ToString() ?? (verb is Verb_Shoot ? "Shoot" : verb.GetType().Name);
            var source = verb.tool?.LabelCap ?? verb.EquipmentSource?.LabelNoParenthesisCap;
            return string.IsNullOrEmpty(source) ? action : action + " by " + source;
        }
    }
#endif
}
