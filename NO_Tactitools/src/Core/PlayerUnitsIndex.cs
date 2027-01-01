using HarmonyLib;
using UnityEngine;
using System;
using System.Collections.Generic;

namespace NO_Tactitools.Core;

public static class PlayerUnitsIndex {
    public static void Init() {
        if (!initialized) {
            Plugin.harmony.PatchAll(typeof(OnUnitRegistryRegisterUnit));
            Plugin.harmony.PatchAll(typeof(OnUnitRegistryUnregisterUnit));

            initialized = true;
        }
    }

    public static bool initialized { get; private set; } = false;

    public static HashSet<Unit> Units = new ();

    public static bool Contains(Unit unit, bool skipPlayerAircraft = true) {
        if (!initialized)
            throw new Exception ("PlayerUnitIndex is not initialized");
        return Units.Contains(unit) && !(skipPlayerAircraft && GameManager.GetLocalAircraft(out var aircraft) && aircraft == unit);
    }

    private static bool CheckUnit(Unit unit) {
        if (unit == null)
            return false;

        if (UnitRegistry.TryGetPersistentUnit(unit.persistentID, out var unitPersistentUnit) &&
            GameManager.GetLocalPlayer<NuclearOption.Networking.BasePlayer>(out var localPlayer)) {
            var result = unitPersistentUnit.player == localPlayer;
            return result;
        }
        else
            return false;
    }

    [HarmonyPatch(typeof(UnitRegistry), "RegisterUnit")]
    private class OnUnitRegistryRegisterUnit {
        public static void Postfix(Unit unit) {
            if (unit == null)
                return;
            if (CheckUnit(unit))
                Units.Add(unit);
        }
    }

    [HarmonyPatch(typeof(UnitRegistry), "UnregisterUnit")]
    private class OnUnitRegistryUnregisterUnit {
        public static void Prefix(Unit unit) {
            if (unit == null)
                return;
            Units.Remove(unit);
        }
    }
}
