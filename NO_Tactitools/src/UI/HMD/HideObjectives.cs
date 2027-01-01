using HarmonyLib;
using UnityEngine.UI;
using NuclearOption.PhysicalHUD;
using System.Collections.Generic;
using NO_Tactitools.Core;

namespace NO_Tactitools.UI.HMD;

/* Objective marker and text, as well as airbase marker and text, on HMD will be hidden if "OBJ" button in Map settings is off. */

//Assuming that AirbaseOverlay and ObjectiveOverlayManager are essentially singletones.

[HarmonyPatch(typeof(MainMenu), "Start")]
public class HideObjectivesPlugin {
    private static bool initialized = false;
    static void Postfix() {
        if (!initialized) {
            Plugin.Log($"[HO] Hide Objectives plugin starting !");
            Plugin.harmony.PatchAll(typeof(HideObjectivesComponent.OnAirbaseOverlayDisplayMarkers));
            Plugin.harmony.PatchAll(typeof(HideObjectivesComponent.OnObjectiveOverlayManagerUpdateOverlays));
            Plugin.harmony.PatchAll(typeof(HideObjectivesComponent.OnPhysicalObjectiveOverlayGetAllPositions));
            Plugin.harmony.PatchAll(typeof(HideObjectivesComponent.OnPhysicalAirbaseOverlayPositionMarkers));
            initialized = true;
            Plugin.Log($"[HO] Hide Objectives plugin started !");
        }
    }
}

class HideObjectivesComponent {
  [HarmonyPatch(typeof(AirbaseOverlay), "DisplayMarkers")]
  public class OnAirbaseOverlayDisplayMarkers {
      public static void Postfix(ref Image ___airbaseMarker, ref Text ___airbaseLabel) {
        if (UIBindings.Game.GetMapOptionsComponent().showObjectives == false) {
          ___airbaseMarker.enabled = false;
          ___airbaseLabel.enabled = false;
        }
      }
  }

  [HarmonyPatch(typeof(ObjectiveOverlayManager), "UpdateOverlays")]
  public class OnObjectiveOverlayManagerUpdateOverlays {
      public static void Postfix(ref List<ObjectiveOverlay> ___overlays) {
        if (UIBindings.Game.GetMapOptionsComponent().showObjectives == false) {
          foreach (ObjectiveOverlay overlay in  ___overlays)
            overlay.HideOverlay();
        }
      }
  }

  [HarmonyPatch(typeof(PhysicalObjectiveOverlay), "GetAllPositions")]
  public class OnPhysicalObjectiveOverlayGetAllPositions {
      public static void Postfix(List<MissionPosition.PositionResult> __result) {
          if (UIBindings.Game.GetMapOptionsComponent().showObjectives == false) {
              __result.Clear();
          }
      }
  }

  [HarmonyPatch(typeof(PhysicalAirbaseOverlay), "PositionMarkers")]
  public class OnPhysicalAirbaseOverlayPositionMarkers {
      public static void Postfix(ref bool __result) {
          if (UIBindings.Game.GetMapOptionsComponent().showObjectives == false) {
              __result = false;
          }
      }
  }
}
