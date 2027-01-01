using HarmonyLib;
using UnityEngine;
using System;
using System.Collections.Generic;

namespace NO_Tactitools.Core;

public class TargetableUnitsIndex {
    public static void Init() {
        if (!initialized) {
            Plugin.harmony.PatchAll(typeof(OnTargetListSelectorSetFilters));
            Plugin.harmony.PatchAll(typeof(OnTargetListSelectorCheckAllExclusions));
            Plugin.harmony.PatchAll(typeof(OnUnitRegistryRegisterUnit));
            Plugin.harmony.PatchAll(typeof(OnUnitRegistryUnregisterUnit));

            initialized = true;
        }
    }

    public static bool initialized { get; private set; } = false;

    public static readonly HashSet<Unit> Units = new ();

    public static bool Contains(Unit unit) => Units.Contains(unit);

    private static void Refresh() {
        Units.Clear();

        foreach (var unit in UnitRegistry.allUnits) {
            if (!GameBindings.Player.TargetFilter.CheckExclusions(unit))
                Units.Add(unit);
        } 
    }

    [HarmonyPatch(typeof(TargetListSelector), "SetFilters")]
    private class OnTargetListSelectorSetFilters {
        public static void Postfix() {
            Refresh();
        }
    }

    [HarmonyPatch(typeof(TargetListSelector), "CheckAllExclusions")]
    private class OnTargetListSelectorCheckAllExclusions {
        public static void Postfix() {
            Refresh();
        }
    }

    [HarmonyPatch(typeof(UnitRegistry), "RegisterUnit")]
    private class OnUnitRegistryRegisterUnit {
        public static void Postfix(Unit unit) {
            if (!GameBindings.Player.TargetFilter.CheckExclusions(unit))
                Units.Add(unit);
        }
    }

    [HarmonyPatch(typeof(UnitRegistry), "UnregisterUnit")]
    private class OnUnitRegistryUnregisterUnit {
        public static void Prefix(Unit unit) {
            Units.Remove(unit);
        }
    }
}
