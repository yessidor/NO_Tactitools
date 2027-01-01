using HarmonyLib;
using UnityEngine;
using NO_Tactitools.Core;
using System.Collections.Generic;
using UnityEngine.UI;
using TMPro;
using NuclearOption.PhysicalHUD;

namespace NO_Tactitools.UI.MFD;

[HarmonyPatch(typeof(MainMenu), "Start")]
class AmmoConIndicatorPlugin {
    private static bool initialized = false;
    static void Postfix() {
        if (!initialized) {
            Plugin.Log($"[AC] Ammo Conservation Indicator plugin starting !");
            Plugin.harmony.PatchAll(typeof(AmmoConIndicatorComponent.OnPlatformStart));
            Plugin.harmony.PatchAll(typeof(AmmoConIndicatorComponent.OnPlatformUpdate));
            Plugin.harmony.PatchAll(typeof(AmmoConIndicatorComponent.OnHUDUnitMarkerUpdatePosition));
            Plugin.harmony.PatchAll(typeof(AmmoConIndicatorComponent.OnPhysicalHUDMarkerManagerSetupMarkerForUnit));
            Plugin.harmony.PatchAll(typeof(AmmoConIndicatorComponent.OnCombatHUDShowTargetInfo));

            var bindings = new BindingHelper.Binding[] {
                new (typeof(AmmoConIndicatorComponent.InternalState), "ColorHMDMarker", Plugin.AmmoConIndicator.ColorHMDMarker),
                new (typeof(AmmoConIndicatorComponent.InternalState), "ColorHMDLasedMarker", Plugin.AmmoConIndicator.ColorHMDLasedMarker),
                new (typeof(AmmoConIndicatorComponent.InternalState), "ColorMFDBox", Plugin.AmmoConIndicator.ColorMFDBox),
                new (typeof(AmmoConIndicatorComponent.InternalState), "DrawMFDDot", Plugin.AmmoConIndicator.DrawMFDDot),
                new (typeof(AmmoConIndicatorComponent.InternalState), "HMDTrackedMarkerColor", Plugin.AmmoConIndicator.HMDTrackedMarkerColor),
                new (typeof(AmmoConIndicatorComponent.InternalState), "HMDLasedMarkerColor", Plugin.AmmoConIndicator.HMDLasedMarkerColor),
                new (typeof(AmmoConIndicatorComponent.InternalState), "HMDDefaultMarkerColor", Plugin.AmmoConIndicator.HMDDefaultMarkerColor),
                new (typeof(AmmoConIndicatorComponent.InternalState), "MFDTrackedBoxColor", Plugin.AmmoConIndicator.MFDTrackedBoxColor),
                new (typeof(AmmoConIndicatorComponent.InternalState), "MFDDefaultBoxColor", Plugin.AmmoConIndicator.MFDDefaultBoxColor),
                new (typeof(AmmoConIndicatorComponent.InternalState), "MFDTrackedDotColor", Plugin.AmmoConIndicator.MFDTrackedDotColor)
            };
            BindingHelper.ApplyBindings(bindings);

            MissileCacheComponent.Init();
            AmmoConIndicatorComponent.InternalState.friendlyMissileCache = MissileCacheManager.GetCache<MissileData>("friendly");

            initialized = true;
            Plugin.Log("[AC] Ammo Conservation Indicator plugin successfully started !");
        }
    }
}

class AmmoConIndicatorComponent {
    static public class LogicEngine {
        public static void Init() {
        }

        public static void Update() {
        }
    }

    static public class InternalState {
        static public readonly TraverseCache<TargetScreenUI, List<Image>> _targetBoxesCache = new("targetBoxes");
        static public readonly TraverseCache<CombatHUD, Dictionary<Unit, HUDUnitMarker>> _markerLookupCache = new("markerLookup");

        static public MissileCache<MissileData> friendlyMissileCache = null;
        //markers of tracked targets
        static public HashSet<HUDUnitMarker> trackedMarkers = new ();
        //colors of target markers
        static public Dictionary<Unit, Color> targetColors = new ();
        //marker of active target (whether it's tracked by missile or not)
        static public HUDUnitMarker activeMarker = null;

        static public Dictionary<Image, UIBindings.Draw.UIRectangle> trackerDots = new ();

        static public bool ColorHMDMarker = true;
        static public bool ColorHMDLasedMarker = true;
        static public bool ColorMFDBox = true;
        static public bool DrawMFDDot = true;
        static public Color HMDTrackedMarkerColor = Color.yellow;
        static public Color HMDLasedMarkerColor = Color.red;
        static public Color HMDDefaultMarkerColor = Color.green;
        static public Color MFDTrackedBoxColor = Color.yellow;
        static public Color MFDDefaultBoxColor = Color.white;
        static public Color MFDTrackedDotColor = new Color(0f, 1f, 0f, 0.95f);
    }

    static public class DisplayEngine {
        public static void Init() {
        }

        public static void Update() {
            if (GameBindings.GameState.IsGamePaused() || GameBindings.Player.Aircraft.GetAircraft() == null)
                return;

            List<Unit> targets = GameBindings.Player.TargetList.GetTargets(copy: false);

            TargetScreenUI targetScreen = UIBindings.Game.GetTargetScreenUIComponent();
            List<Image> targetIcons = targetScreen != null ? InternalState._targetBoxesCache.GetValue(targetScreen) : null;

            bool targetIconsValid = !(targetIcons == null || targetIcons.Count < targets.Count);

            if (InternalState.DrawMFDDot) {
                List<Image> toRemove = new ();
                foreach (var icon in InternalState.trackerDots.Keys) {
                    if (icon == null)
                        toRemove.Add(icon);
                }
                foreach (var icon in toRemove)
                    InternalState.trackerDots.Remove(icon);
            }

            Dictionary<Unit, HUDUnitMarker> markerLookup = null;
            FactionHQ hq = null;
            Vector3 position = Vector3.zero;
            if (InternalState.ColorHMDMarker) {
                var currentCombatHUD = UIBindings.Game.GetCombatHUDComponent();
                markerLookup = InternalState._markerLookupCache.GetValue(currentCombatHUD);
                InternalState.trackedMarkers.Clear();
                InternalState.targetColors.Clear();
                InternalState.activeMarker = null;

                var aircraft = GameBindings.Player.Aircraft.GetAircraft();
                var currentWeaponStation = GameBindings.Player.Aircraft.Weapons.GetActiveStation();
                if (aircraft != null && currentWeaponStation != null && currentWeaponStation.WeaponInfo.laserGuided) {
                    hq = GameBindings.GameState.GetCurrentFactionHQ();
                    position = aircraft.transform.position;
                }
            }

            //'targetIcons' is indexed by i, so have to walk 'targets' list
            for (int i = 0; i < targets.Count; i++) {
                var target = targets[i];

                bool targetIconExists = targetIcons != null && i < targetIcons.Count;

                bool isTracked = InternalState.friendlyMissileCache.Targets.ContainsKey(target);

                if (InternalState.DrawMFDDot && targetIconExists) {
                    if (!InternalState.trackerDots.TryGetValue(targetIcons[i], out var trackerDot)) {
                        var parentTransform = targetIcons[i].rectTransform;
                        trackerDot = new(
                            "TrackerDot",
                            new Vector2(-5, -30),
                            new Vector2(5, -40),
                            fillColor: InternalState.MFDTrackedDotColor,
                            UIParent: parentTransform
                        );
                        trackerDot.GetImageComponent().raycastTarget = false;
                    }
                    trackerDot.GetGameObject().SetActive(isTracked);
                }

                if (InternalState.ColorMFDBox && targetIconExists)
                    targetIcons[i].color = isTracked ? InternalState.MFDTrackedBoxColor : InternalState.MFDDefaultBoxColor;

                if (InternalState.ColorHMDMarker && markerLookup.TryGetValue(target, out var marker)) {
                    if (i == 0)
                        InternalState.activeMarker = marker;
                    if (isTracked)
                        InternalState.trackedMarkers.Add(marker);

                    Color color =
                        isTracked ? InternalState.HMDTrackedMarkerColor :
                        (hq != null && target.LineOfSight(position, 1000f) && hq.IsTargetLased(target)) ? InternalState.HMDLasedMarkerColor :
                        InternalState.HMDDefaultMarkerColor;
                    InternalState.targetColors[target] = color;
                }
            }
        }

        public static void UpdateMarkerColor(HUDUnitMarker marker) {
            if (InternalState.ColorHMDMarker && InternalState.targetColors.TryGetValue(marker.unit, out Color color))
                marker.image.color = color;
        }
    }

    // HARMONY PATCHES
    [HarmonyPatch(typeof(TacScreen), "Initialize")]
    public static class OnPlatformStart {
        static void Postfix() {
            LogicEngine.Init();
            DisplayEngine.Init();
        }
    }

    [HarmonyPatch(typeof(TacScreen), "Update")]
    public static class OnPlatformUpdate {
        static void Postfix() {
            LogicEngine.Update();
            DisplayEngine.Update();
        }
    }

    [HarmonyPatch(typeof(HUDUnitMarker), "UpdatePosition")]
    public static class OnHUDUnitMarkerUpdatePosition {
        static void Postfix(HUDUnitMarker __instance) {
            DisplayEngine.UpdateMarkerColor(__instance);
        }
    }

    [HarmonyPatch(typeof(PhysicalHUDMarkerManager), "SetupMarkerForUnit")]
    public static class OnPhysicalHUDMarkerManagerSetupMarkerForUnit {
        static void Postfix(ref PhysicalHUDMarkerManager.MarkerInput __result, Unit unit) {
            if (InternalState.targetColors.TryGetValue(unit, out Color color)) {
                __result.color = color;
            }
        }
    }

    private struct State {
        public HUDUnitMarker marker;
        public Color color;
    }

    //Make ShowTargetInfo() not change active marker image color and make targetInfo inherit that color
    [HarmonyPatch(typeof(CombatHUD), "ShowTargetInfo")]
    public static class OnCombatHUDShowTargetInfo {
        static void Prefix(ref State __state) {
            if (InternalState.ColorHMDMarker) {
                var marker = InternalState.activeMarker;
                if (marker != null) {
                    __state.marker = marker;
                    __state.color = marker.image.color;
                }
                else
                    __state.marker = null;
            }
        }

        static void Postfix(ref TextMeshProUGUI ___targetInfo, ref State __state) {
            if (InternalState.ColorHMDMarker && __state.marker != null) {
                __state.marker.image.color = __state.color;
                ___targetInfo.color = __state.color;
            }
        }
    }
}
