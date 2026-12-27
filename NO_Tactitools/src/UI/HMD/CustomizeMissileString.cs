using HarmonyLib;
using System;
using System.Text;
using System.Reflection;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using NuclearOption.PhysicalHUD;
using NO_Tactitools.Core;

namespace NO_Tactitools.UI.HMD;

public class CustomizeMissileStringComponent {
    [HarmonyPatch(typeof(MainMenu), "Start")]
    public class OnMainMenuStart {
        static void Postfix() {
            if (!initialized) {
                Plugin.Log($"[CMS] Customize Missile String component starting !");

                Plugin.harmony.PatchAll(typeof(OnThreatItemAnimateItem));
                Plugin.harmony.PatchAll(typeof(OnPhysicalThreatItemRefreshDisplay));
                Plugin.harmony.PatchAll(typeof(OnNotchIndicatorInstanceUpdateSteering));

                var bindings = new List<BindingHelper.Binding> {
                    new (typeof(CustomizeMissileStringComponent), "EntryFormatString", Plugin.CustomizeMissileString.EntryFormatString),
                    new (typeof(CustomizeMissileStringComponent), "NotchFormatString", Plugin.CustomizeMissileString.NotchFormatString),
                };
                BindingHelper.ApplyBindings(bindings);

                initialized = true;

                Plugin.Log($"[CMS] Customize Missile String component started !");
            }
        }
    }

    [HarmonyPatch(typeof(ThreatItem), "AnimateItem")]
    public class OnThreatItemAnimateItem {
        public static void Postfix(Text ___text, Text ___notchIndicatorLabel, Missile ___missile) {
            var aircraft = GameBindings.Player.Aircraft.GetAircraft();
            if (aircraft == null || ___missile == null)
                return;

            if (___text != null)
                ___text.text = MakeText(EntryFormatString, aircraft, ___missile);

            if (___notchIndicatorLabel != null)
                ___notchIndicatorLabel.text = MakeText(NotchFormatString, aircraft, ___missile);
        }
    }

    [HarmonyPatch(typeof(PhysicalThreatItem), "RefreshDisplay")]
    public class OnPhysicalThreatItemRefreshDisplay {
        public static void Prefix(ref bool canUpdateText, ref bool __state) {
            //Need to set canUpdateText to false to disable calling threatText.SetDistanceReadingWithPrefix() in target method,
            //because it conflicts with assigning new text to threatText.text (label contents blink)
            __state = (bool)canUpdateText;
            canUpdateText = false;
        }

        public static void Postfix(PhysicalThreatItem __instance, TextMeshPro ___threatText, TextBox ___textBox, ref int ___stringLength, Aircraft aircraft, bool __state) {
            var missile = __instance.TrackedMissile;
            if (missile == null || missile.disabled || aircraft == null || !__state)
                return;
            ___threatText.text = MakeText(EntryFormatString, aircraft, missile);
            var textLength = ___threatText.text.Length;
			if (textLength != ___stringLength) {
				___stringLength = textLength;
				___textBox.RefreshBox();
			}
        }
    }

    [HarmonyPatch]
    public class OnNotchIndicatorInstanceUpdateSteering {
        public static MethodBase TargetMethod() {
            return AccessTools.Method(AccessTools.TypeByName("NuclearOption.PhysicalHUD.PhysicalThreatDisplayOverlay+NotchIndicatorInstance"), "UpdateSteering");
        }

        public static void Prefix(ref bool canUpdateText, ref bool __state) {
            __state = (bool)canUpdateText;
            canUpdateText = false;
        }

        public static void Postfix(TextMeshPro ___label, Aircraft aircraft, Missile missile, bool __state) {
            if (missile == null || missile.disabled || aircraft == null || !__state)
                return;
            ___label.text = MakeText(NotchFormatString, aircraft, missile);
        }
    }

    private static bool initialized = false;
    private static string EntryFormatString = "";
    private static string NotchFormatString = "";
    private static Dictionary<string, string> strings = new ();

    private static string MakeText(string format, Aircraft aircraft, Missile missile) {
        if (aircraft == null || missile == null)
            return "";

        var distanceVector = aircraft.GlobalPosition() - missile.GlobalPosition();
        (var distanceVectorNormalized, var distanceVectorMagnitude) = MathUtils.CalcNormalizedAndMagnitude(distanceVector);
        var velocityVector = missile.rb.velocity;
        var projectedVelocity = Vector3.Dot(velocityVector, distanceVectorNormalized);
        int timeToImpact = projectedVelocity > 0.001f ? (int)(distanceVectorMagnitude / projectedVelocity) : -1;
        strings["{distance}"] = UnitConverter.DistanceReading(distanceVectorMagnitude);
        strings["{tti}"] = timeToImpact > 0 ? $"{timeToImpact.ToString()}s" : "";
        strings["{name}"] = missile.definition.unitName;
        strings["{seeker}"] = missile.GetSeekerType();

        var sb = new StringBuilder (format);
        foreach ((var parameter, var replacement) in strings)
            sb.Replace(parameter, replacement);
        return sb.ToString();
    }
}
