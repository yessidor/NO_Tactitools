using HarmonyLib;
using System;
using System.Reflection;
using System.Collections.Generic;
using UnityEngine;
using TMPro;
using NuclearOption.Networking;
using NO_Tactitools.Core;
using NO_Tactitools.UI.HMD;

namespace NO_Tactitools.Controls;

[HarmonyPatch(typeof(MainMenu), "Start")]
class AltTargetSelectionPlugin {
    static void Postfix() {
        AltTargetSelectionComponent.Init(); 
    }
}


public enum AltTargetSelectionModes { distance, angle };

class AltTargetSelectionComponent {
    private static bool initialized = false;
    public static void Init() {
        if (!initialized) {
            Plugin.Log("[TS] Alternative Target Selection Plugin initializing");

            Plugin.harmony.PatchAll(typeof(OnCombatHUDTargetSelect));

            if (Plugin.AltTargetSelection.ShowUnitInfo.Value) {
                Plugin.harmony.PatchAll(typeof(OnCombatHUDSetAircraft));
                Plugin.harmony.PatchAll(typeof(OnCombatHUDUpdateMarkers));
            }

            var bindings = new BindingHelper.Binding[] {
                new (typeof(AltTargetSelectionComponent), "FOVFraction", Plugin.AltTargetSelection.FOVFraction),
                new (typeof(AltTargetSelectionComponent), "MaxDistance", Plugin.AltTargetSelection.MaxDistance),
                new (typeof(AltTargetSelectionComponent), "PickActive", Plugin.AltTargetSelection.PickActive),
                new (typeof(AltTargetSelectionComponent), "SelectionMode", Plugin.AltTargetSelection.SelectionMode),
                new (typeof(AltTargetSelectionComponent), "ShowUnitInfoForSelected", Plugin.AltTargetSelection.ShowUnitInfoForSelected)
            };
            BindingHelper.ApplyBindings(bindings);

            TargetableUnitsIndex.Init();

            initialized = true;
            Plugin.Log("[TS] Alternative Target Selection Plugin initialized");
        }
    }

    public static float FOVFraction { set; get; } = 0.1f;
    public static float MaxDistance { set; get; } = 0f;
    public static bool PickActive = false;
    public static AltTargetSelectionModes SelectionMode = AltTargetSelectionModes.distance;
    public static bool ShowUnitInfoForSelected = false;

    public struct PreviewedMarkerData {
        public Unit unit;
        public HUDUnitMarker marker;
        public float distance;
    }

    public static event Action<PreviewedMarkerData> OnPreviewedMarkerUpdate;

    public static bool TargetSelect(ref bool paint) {
        Plugin.Log("[TS] TargetSelect()");

        if (DynamicMap.mapMaximized)
            return false;

        if (paint) {
            var targetableUnits = TargetableUnitsIndex.Units;
            var unitDatum = PickUnits(units: targetableUnits, pickActive: PickActive, paint: true);
            if (unitDatum.Count > 0)
                GameBindings.Player.TargetList.AddTargets(unitDatum.ConvertAll(d => d.unit));
        }
        else {
            Unit unit = null;

            var targetableUnits = TargetableUnitsIndex.Units;
            var unitDatum = PickUnits(units: targetableUnits, pickActive: PickActive, paint: false);
            if (unitDatum.Count > 0)
                unit = unitDatum[0].unit;

            if (unit != null) {
                var targetList = GameBindings.Player.TargetList.GetTargets();
                if (!targetList.Contains(unit))
                    GameBindings.Player.TargetList.AddTarget(unit);
                else if (PickActive) {
                    GameBindings.Player.TargetList.DeselectUnit(unit);
                    GameBindings.Player.TargetList.AddTarget(unit);
                }
            }
        }

        return false;
    }

    [HarmonyPatch(typeof(CombatHUD), "TargetSelect")]
    public class OnCombatHUDTargetSelect {
        static bool Prefix(ref bool paint) {
            return TargetSelect(ref paint);
        }
    }

    private static void RefreshPreviewedUnit() {
        Unit unit = null;
        float distance = -1f;

        var targetableUnits = TargetableUnitsIndex.Units;
        var unitDatum = PickUnits(units: targetableUnits, pickActive: true, paint: false);
        if (unitDatum.Count == 0) {
            unit = null;
        }
        else if (unitDatum.Count == 1) {
            var unitData = unitDatum[0];
            unit = unitData.unit;
            distance = unitData.worldDistance;
        }
        else {
            Plugin.Log($"[TS] Unexpected number of units: {unitDatum.Count}");
            return;
        }

        if (unit != previewedMarkerData.unit || distance != previewedMarkerData.distance) {
            previewedMarkerData.unit = unit;
            var combatHUD = UIBindings.Game.GetCombatHUDComponent();
            if (combatHUD != null && combatHUD.TryGetMarker(unit, out var marker))
                previewedMarkerData.marker = marker;
            previewedMarkerData.distance = distance;
            OnPreviewedMarkerUpdate?.Invoke (previewedMarkerData);
        }
    }

    private struct UnitData {
        public Unit unit;
        public float worldDistance;
        public float screenDistance;

        public UnitData(Unit unit, float worldDistance, float screenDistance) {
            this.unit = unit;
            this.worldDistance = worldDistance;
            this.screenDistance = screenDistance;
        }

        public static UnitData CreateSq(Unit unit, float worldDistanceSquared, float screenDistanceSquared) {
            return new UnitData(unit, Mathf.Sqrt(worldDistanceSquared), Mathf.Sqrt(screenDistanceSquared));
        }
    };

    private static List<UnitData> PickUnits(IEnumerable<Unit> units, bool pickActive, bool paint) {
        bool ShouldSelect(float worldDistanceCurrent, float worldDistanceCompared, float screenDistanceCurrent, float screenDistanceCompared) {
            if (SelectionMode == AltTargetSelectionModes.distance)
                return worldDistanceCurrent < worldDistanceCompared;
            else if (SelectionMode == AltTargetSelectionModes.angle)
                return screenDistanceCurrent < screenDistanceCompared;
            else
                throw new Exception ($"Unknown selection mode: {SelectionMode}");
        }

        List<UnitData> result = new ();

        var combatHUD = UIBindings.Game.GetCombatHUDComponent();
        if (combatHUD == null)
            return result;
        var aircraft = combatHUD.aircraft;
        if (aircraft == null)
            return result;
        var hq = aircraft.NetworkHQ;
        if (hq == null)
            return result;
        var targetList = GameBindings.Player.TargetList.GetTargets();

        var camera = UIBindings.Game.GetCameraStateManager().mainCamera;

        var halfFOV = 0.5f * Mathf.Deg2Rad * camera.fieldOfView;
        var angle = halfFOV * FOVFraction;
        var yn = Mathf.Tan(angle) / Mathf.Tan(halfFOV);
        var screenDistanceThreshold = 0.5f * camera.pixelHeight * yn;
        var screenDistanceSquaredThreshold = screenDistanceThreshold * screenDistanceThreshold;

        var cameraTransform = camera.transform;
        var worldCameraPosition = cameraTransform.position;
        var worldDistanceSquaredThreshold = MaxDistance <= 0f ? -1f : MaxDistance * MaxDistance;
        var worldHMDDeclutterDistance = HMDDeclutterComponent.GetCurrentDistance();
        var worldHMDDeclutterDistanceSquared = worldHMDDeclutterDistance <= 0f ? -1f : worldHMDDeclutterDistance * worldHMDDeclutterDistance;
        if (worldDistanceSquaredThreshold > 0f && worldHMDDeclutterDistanceSquared > 0f)
            worldDistanceSquaredThreshold = Mathf.Min(worldDistanceSquaredThreshold, worldHMDDeclutterDistanceSquared);
        else if (worldHMDDeclutterDistanceSquared > 0f)
            worldDistanceSquaredThreshold = worldHMDDeclutterDistanceSquared;

        var screenTargetDesignatorPosition = combatHUD.targetDesignator.gameObject.transform.position;
        screenTargetDesignatorPosition.z = 0.0f;

        Unit unselectedUnit = null;
        var unselectedScreenDistanceSquared = float.PositiveInfinity;
        var unselectedWorldDistanceSquared = float.PositiveInfinity;

        Unit selectedUnit = null;
        var selectedScreenDistanceSquared = float.PositiveInfinity;
        var selectedWorldDistanceSquared = float.PositiveInfinity;

        foreach (var unit in units) {
            //TODO Dot't check for this?
            if (unit.disabled)
                continue;
            if (!hq.TryGetKnownPosition(unit, out var globalUnitPosition))
                continue;
            var worldUnitPosition = globalUnitPosition.ToLocalPosition();
            var worldDistanceSquared = FastMath.SquareDistance(worldCameraPosition, worldUnitPosition);
            var screenUnitPosition = camera.WorldToScreenPoint(worldUnitPosition);
            screenUnitPosition.z = 0.0f;
            var screenDistanceSquared = FastMath.SquareDistance(screenTargetDesignatorPosition, screenUnitPosition);
            if (screenDistanceSquared > screenDistanceSquaredThreshold)
                continue;

            if (!targetList.Contains(unit)) {
                if (worldDistanceSquaredThreshold <= 0f || worldDistanceSquared <= worldDistanceSquaredThreshold) {
                    if (paint)
                        result.Add(UnitData.CreateSq(unit, worldDistanceSquared, screenDistanceSquared));
                    else if (ShouldSelect(worldDistanceSquared, unselectedWorldDistanceSquared, screenDistanceSquared, unselectedScreenDistanceSquared)) {
                        unselectedUnit = unit;
                        unselectedWorldDistanceSquared = worldDistanceSquared;
                        unselectedScreenDistanceSquared = screenDistanceSquared;
                    }
                }
            }
            else if (pickActive && ShouldSelect(worldDistanceSquared, selectedWorldDistanceSquared, screenDistanceSquared, selectedScreenDistanceSquared)) {
                selectedUnit = unit;
                selectedWorldDistanceSquared = worldDistanceSquared;
                selectedScreenDistanceSquared = screenDistanceSquared;
            }
        }

        if (!paint) {
            if (unselectedUnit != null)
                result.Add(UnitData.CreateSq(unselectedUnit, unselectedWorldDistanceSquared, unselectedScreenDistanceSquared));
            else if (pickActive && selectedUnit != null)
                result.Add(UnitData.CreateSq(selectedUnit, selectedWorldDistanceSquared, selectedScreenDistanceSquared));
        }

        return result;
    }

    private static TextMeshProUGUI previewedMarkerInfo = null;
    private static PreviewedMarkerData previewedMarkerData = new PreviewedMarkerData { marker = null, unit = null, distance = -1f };

    private static void CreatePreviewedInfo() {
        if (previewedMarkerInfo != null)
            UnityEngine.Object.Destroy(previewedMarkerInfo.gameObject);
        previewedMarkerInfo = UIBindings.Game.DuplicateCombatHUDTargetInfo();
        previewedMarkerInfo.alignment = TextAlignmentOptions.Center;
        previewedMarkerInfo.enabled = false;
    }

    private static void RefreshPreviewedInfo() {
        RefreshPreviewedUnit();

        if (ShowUnitInfoForSelected) {
            var activeTarget = GameBindings.Player.TargetList.GetActiveTarget();
            previewedMarkerInfo.enabled = previewedMarkerData.marker != null && previewedMarkerData.unit != activeTarget;
        }
        else
            previewedMarkerInfo.enabled = previewedMarkerData.marker != null && !previewedMarkerData.marker.selected;

        if (previewedMarkerInfo.enabled) {
            previewedMarkerInfo.text = "";
            var unit = previewedMarkerData.unit;
            Aircraft aircraft = unit as Aircraft;
            if (aircraft != null && aircraft.pilots[0] != null && aircraft.Player != null) {
                previewedMarkerInfo.text = aircraft.Player.GetDisplayName(PlayerNameContext.Other) + "\n";
            }
            previewedMarkerInfo.text = previewedMarkerInfo.text + unit.definition.code + "\n\n\n" + (previewedMarkerData.distance > 0f ? UnitConverter.DistanceReading(previewedMarkerData.distance) : "?");
            previewedMarkerInfo.color = previewedMarkerData.marker.image.color;
            previewedMarkerInfo.transform.position = previewedMarkerData.marker.image.transform.position;
        }
    }

    [HarmonyPatch(typeof(CombatHUD), "SetAircraft")]
    public class OnCombatHUDSetAircraft {
        public static void Postfix() {
            CreatePreviewedInfo();
        }
    }

    //TODO Update in async that is called less frequently ?
    [HarmonyPatch(typeof(CombatHUD), "UpdateMarkers")]
    public class OnCombatHUDUpdateMarkers {
        public static void Postfix() {
            //RefreshPreviewedInfo();
        }
    }
}
