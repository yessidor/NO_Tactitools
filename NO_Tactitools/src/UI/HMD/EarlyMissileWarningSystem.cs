using HarmonyLib;
using System;
using System.Reflection;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using NuclearOption.UI;
using NuclearOption.UIStyleSystem;
using NuclearOption.PhysicalHUD;
using NO_Tactitools.Core;

namespace NO_Tactitools.UI.HMD;

public class EMWSComponent {
    public static void Init() {
        if (!initialized) {
            Plugin.Log("[EMWS] Initializing Early Missile Warning System component");

            Plugin.harmony.PatchAll(typeof(OnDynamicMapTrySpawnIcon));
            Plugin.harmony.PatchAll(typeof(OnDynamicMapRemoveIcon));
            Plugin.harmony.PatchAll(typeof(OnHUDUnitMarkerUpdateColor));
            Plugin.harmony.PatchAll(typeof(OnHUDUnitMarkerUpdateMaximized));
            Plugin.harmony.PatchAll(typeof(OnUnitMapIcon_UpdateColor));
            Plugin.harmony.PatchAll(typeof(OnUnitMapIconUpdateIcon));
            Plugin.harmony.PatchAll(typeof(OnPhysicalHUDMarkerManagerSetupMarkerForUnit));
            Plugin.harmony.PatchAll(typeof(OnPlatformStart));
            Plugin.harmony.PatchAll(typeof(OnPlatformStop));
            Plugin.harmony.PatchAll(typeof(OnPlatformUpdate));

            var bindings = new List<BindingHelper.Binding> ();

            bindings.Add(new BindingHelper.Binding (typeof(EMWSComponent), "DistanceUnit", Plugin.EMWS.DistanceUnit));
            bindings.Add(new BindingHelper.Binding (typeof(EMWSComponent), "ProcessOnlyEnemyMissiles", Plugin.EMWS.ProcessOnlyEnemyMissiles));
            bindings.Add(new BindingHelper.Binding (typeof(EMWSComponent), "HideOnMissileWarning", Plugin.EMWS.HideOnMissileWarning));

            foreach (var missileConfigData in Plugin.EMWS.MissileConfigDatum) {
                var missileData = new MissileData ();
                missileDatum.Add(missileData);

                bindings.Add(new BindingHelper.Binding (missileData.SeekerTypes, "Entries", missileConfigData.SeekerTypes));
                bindings.Add(new BindingHelper.Binding (missileData, "Angle", missileConfigData.Angle));
                bindings.Add(new BindingHelper.Binding (missileData, "ClosestApproach", missileConfigData.ClosestApproach));
                bindings.Add(new BindingHelper.Binding (missileData, "IgnoreY", missileConfigData.IgnoreY));
                bindings.Add(new BindingHelper.Binding (missileData, "Distance", missileConfigData.Distance));
                bindings.Add(new BindingHelper.Binding (missileData, "ItemColor", missileConfigData.ItemColor));
                bindings.Add(new BindingHelper.Binding (missileData, "FlashMarker", missileConfigData.FlashMarker));
                bindings.Add(new BindingHelper.Binding (missileData, "ShowNotchLine", missileConfigData.ShowNotchLine));
                bindings.Add(new BindingHelper.Binding (missileData, "ShowVectorLine", missileConfigData.ShowVectorLine));
                bindings.Add(new BindingHelper.Binding (missileData, "ShowNotchIndicator", missileConfigData.ShowNotchIndicator));
                bindings.Add(new BindingHelper.Binding (missileData, "ShowText", missileConfigData.ShowText));
                bindings.Add(new BindingHelper.Binding (missileData, "HMDMarkerScale", missileConfigData.HMDMarkerScale));
                bindings.Add(new BindingHelper.Binding (missileData, "MapIconScale", missileConfigData.MapIconScale));
            }

            BindingHelper.ApplyBindings(bindings);

            initialized = true;

            Plugin.Log("[EMWS] Initialized Early Missile Warning System component");
        }
    }

    public static GameBindings.Units.DistanceUnits DistanceUnit {
        get;
        set {
            field = value;
            foreach (var missileData in missileDatum)
                missileData.distance_m = GameBindings.Units.ConvertToMeters(missileData.Distance, value);
        }
    } = GameBindings.Units.DistanceUnits.m;

    public static bool ProcessOnlyEnemyMissiles = true;
    public static bool HideOnMissileWarning = false;

    public static bool ProcessingUnit(Unit unit) {
        return unit is Missile missile && threatItems.TryGetValue(missile, out var threatItemData) && threatItemData.Active;
    }

    public static bool ProcessingMarker(HUDUnitMarker marker) {
        return ProcessingUnit(marker.unit);
    }

    public static bool initialized { get; private set; }= false;
    private static MissileWarning missileWarningSystem = null;

    private class MissileData {
        public RegexEntries SeekerTypes = new ();
        public float Angle { get; set { field = value; dotThreshold = value < 0 ? -1f : Mathf.Cos(0.5f * value * Mathf.Deg2Rad); } } = 30f;
        public float ClosestApproach { get; set { field = value; closestApproachThreshold_m2 = value < 0 ? -1f : (float)Math.Pow(GameBindings.Units.ConvertToMeters(value, DistanceUnit), 2f); } } = 10f;
        public float Distance { get; set { field = value; distance_m = GameBindings.Units.ConvertToMeters(value, DistanceUnit); } } = 50000f;
        public bool IgnoreY = true;

        public Color ItemColor = Color.grey;
        public bool FlashMarker = true;

        public bool ShowNotchLine = true;
        public bool ShowVectorLine = true;
        public bool ShowNotchIndicator = true;
        public bool ShowText = true;

        public float HMDMarkerScale = 1f;
        public float MapIconScale = 1f;

        public float dotThreshold = 0f;
        public float distance_m = 0f;
        public float closestApproachThreshold_m2 = 0f;
    }

    private static List<MissileData> missileDatum = new ();

    private class ThreatItemData {
        public MissileData missileData = null;
        public Missile missile = null;
        public ThreatItem threatItem = null;
        public Text text = null;
        public GameObject notchLine = null;
        public Image notchLineImage = null;
        public GameObject vectorLine = null;
        public Image vectorLineImage = null;
        public GameObject notchIndicator = null;
        public Image notchIndicatorBox = null;
        public Text notchIndicatorLabel = null;
        public HUDUnitMarker hmdMarker = null;
        public UnitMapIcon mapIcon = null;
        public Color hmdMarkerColor = Color.white;
        public Color hmdMarkerImageColor = Color.white;
        public bool hmdMarkerFlashing = false;
        public bool hmdMarkerAlwaysMaximized = false;
        public float hmdMarkerScale = 1.0f;
        public Color mapIconColor = Color.black;
        public bool mapIconFlashing = false;
        public float mapIconScale = 1.0f;
        public PhysicalThreatItem physicalThreatItem = null;
        public object physicalNotchIndicator = null;

        public ThreatItemData(Missile missile, MissileData missileData) {
            this.missileData = missileData;
            this.missile = missile;

            var combatHUD = UIBindings.Game.GetCombatHUDComponent();
            var threatList = threatListCache.GetValue(combatHUD);
            var transform = threatList.gameObject.transform;
            var threatItemPrefab = threatItemPrefabCache.GetValue(threatList);
            threatItem = UnityEngine.Object.Instantiate(threatItemPrefab, transform).GetComponent<ThreatItem>();

            threatItem.SetItem(missile.persistentID);
            //FoundIcon() initializes threatItem
            if (!(bool)foundIconInfo.Invoke(threatItem, null)) {
                DestroySelf();
                return;
            }

            text = (Text)textInfo.GetValue(threatItem);

            notchLine = (GameObject)notchLineInfo.GetValue(threatItem);
            if (notchLine == null) {
                notchLine = UIBindings.Game.GetDynamicMapComponent().ShowNotchLine();
                notchLineInfo.SetValue(threatItem, notchLine);
            }
            notchLineImage = (Image)notchLine.GetComponent<Image>();

            vectorLine = (GameObject)vectorLineInfo.GetValue(threatItem);
            vectorLineImage = (Image)vectorLine.GetComponent<Image>();

            notchIndicator = (GameObject)notchIndicatorInfo.GetValue(threatItem);
            if (notchIndicator == null) {
                notchIndicator = UIBindings.Game.GetCombatHUDComponent().ShowNotchIndicator();
                notchIndicatorInfo.SetValue(threatItem, notchIndicator);
            }
            notchIndicatorBox = (Image)notchIndicator.GetComponent<Image>();
            notchIndicatorBoxInfo.SetValue(threatItem, notchIndicatorBox);
            notchIndicatorLabel = (Text)notchIndicator.GetComponentInChildren<Text>();
            notchIndicatorLabelInfo.SetValue(threatItem, notchIndicatorLabel);

            //deferring initialization of hmdMarker and mapIcon

            physicalThreatItem = GetOrCreatePhysicalThreatItem();
            if (physicalThreatItem != null) {
                physicalThreatItem.Bind(missile);
                physicalThreatItem.gameObject.SetActive(false);
            }

            physicalNotchIndicator = GetOrCreatePhysicalNotchIndicator();

            Active = false;
        }

        public void DestroySelf() {
            if (threatItem != null) {
                UnityEngine.Object.Destroy(threatItem.gameObject);
                threatItem = null;
            }

            if (physicalThreatItem != null) {
                physicalThreatItem.Release();
                UnityEngine.Object.Destroy(physicalThreatItem.gameObject);
                physicalThreatItem = null;
            }

            if (physicalNotchIndicator != null) {
                UnityEngine.Object.Destroy((GameObject)physicalNotchIndicatorGameObjectInfo.GetValue(physicalNotchIndicator));
                physicalNotchIndicator = null;
            }
        }

        public bool Active {
            get {
                field = Valid && threatItem.gameObject.activeSelf;
                return field;
            }
            set {
                if (!Valid)
                    return;

                threatItem.gameObject.SetActive(value);
                text.gameObject.SetActive(value && missileData.ShowText);
                notchLine.gameObject.SetActive(value && missileData.ShowNotchLine);
                vectorLine.gameObject.SetActive(value && missileData.ShowVectorLine);
                bool notchIndicatorActive = value && missileData.ShowNotchIndicator && !UIBindings.Game.IsPhysicalHUDEnabled();
                notchIndicator.gameObject.SetActive(notchIndicatorActive);
                notchIndicatorBox.gameObject.SetActive(notchIndicatorActive);
                notchIndicatorLabel.gameObject.SetActive(notchIndicatorActive);

                if (field != value) {
                    field = value;

                    if (hmdMarker == null && UIBindings.Game.GetCombatHUDComponent().TryGetMarker((Unit)missile, out var marker)) {
                        hmdMarker = marker;
                        SaveHMDMarkerProps();
                    }

                    if (mapIcon == null && DynamicMap.TryGetMapIcon((Unit)missile, out var icon)) {
                        mapIcon = icon;
                        SaveMapIconProps();
                    }

                    if (value) {
                        SetHMDMarkerColor();
                        SetHMDMarkerScale();
                        SetMapIconColor();
                        SetMapIconScale();
                    }
                    else {
                        RestoreHMDMarkerProps();
                        RestoreMapIconProps();
                    }

                    bool physicalEnabled = value && UIBindings.Game.IsPhysicalHUDEnabled();
                    physicalThreatItem.gameObject.SetActive(physicalEnabled);
                    ((GameObject)physicalNotchIndicatorGameObjectInfo.GetValue(physicalNotchIndicator)).SetActive(physicalEnabled);
                }
            }
        } = false;

        public bool Valid {
            get {
                field = threatItem != null;
                return field;
            }
            private set;
        }

        public void Animate() {
            if (!Valid || !Active)
                return;

            threatItem.AnimateItem();

            var color = missileData.ItemColor;

            //Common
            if (notchLine != null) {
                if (missileData.ShowNotchLine) {
                    if (!notchLine.activeSelf)
                        notchLine.SetActive(true);
                    notchLineImage.color = color;
                }
                else if (notchLine.activeSelf)
                    notchLine.SetActive(false);
            }

            if (vectorLine != null && vectorLineImage != null) {
                if (missileData.ShowVectorLine) {
                    //assuming that if vector line was enabled, it was also aligned
                    if (!vectorLine.activeSelf) {
                        vectorLine.SetActive(true);
                        alignVectorLineInfo.Invoke(threatItem, null);
                    }
                    vectorLineImage.color = color;
                }
                else if (vectorLine.activeSelf)
                    vectorLine.SetActive(false);
            }

            if (mapIcon == null && DynamicMap.TryGetMapIcon((Unit)missile, out var icon)) {
                mapIcon = icon;
                SaveMapIconProps();
                SetMapIconColor();
                SetMapIconScale();
            }

            if (!UIBindings.Game.IsPhysicalHUDEnabled()) {
                //Legacy HUD
                if (text != null && text.gameObject != null) {
                    if (missileData.ShowText) {
                        if (!text.gameObject.activeSelf)
                            text.gameObject.SetActive(true);
                        text.color = color;
                    }
                    else if (text.gameObject.activeSelf)
                        text.gameObject.SetActive(false);
                }

                if (notchIndicator != null && notchIndicatorBox != null && notchIndicatorLabel != null) {
                    if (missileData.ShowNotchIndicator) {
                        if (!notchIndicator.activeSelf) {
                            notchIndicator.SetActive(true);
                        }
                        notchIndicatorBox.color = color;
                        notchIndicatorLabel.color = color;
                    }
                    else if (notchIndicator.activeSelf)
                        notchIndicator.SetActive(false);
                }
                var combatHUD = UIBindings.Game.GetCombatHUDComponent();
                if (hmdMarker == null && combatHUD.TryGetMarker((Unit)missile, out var marker)) {
                    hmdMarker = marker;
                    SaveHMDMarkerProps();
                    SetHMDMarkerColor();
                    SetHMDMarkerScale();
                }
            }
            else {
                //Physical HUD
                //TODO Move into PhysicalThreatDisplayOverlay.LateUpdate() Postfix()?
                var aircraft = GameBindings.Player.Aircraft.GetAircraft();
                if (physicalThreatItem != null)
                    physicalThreatItem.RefreshDisplay(aircraft, color, color, true);

                if (physicalNotchIndicator != null) {
                    var physicalNotchIndicatorGameObject = (GameObject)physicalNotchIndicatorGameObjectInfo.GetValue(physicalNotchIndicator);
                    if (missileData.ShowNotchIndicator) {
                        if (!physicalNotchIndicatorGameObject.activeSelf)
                            physicalNotchIndicatorGameObject.SetActive(true);
                        var physicalHUDRoot = SceneSingleton<PhysicalHUDRoot>.i;
                        var mainCamera = SceneSingleton<CameraStateManager>.i.mainCamera;
                        float collimationDistance = (physicalHUDRoot != null) ? physicalHUDRoot.CollimationDistance : 100f;
                        var args = new object[] { mainCamera, aircraft, missile, collimationDistance, missileData.ItemColor, missileData.ItemColor, true };
                        physicalNotchIndicatorUpdateSteeringInfo.Invoke(physicalNotchIndicator, args);
                    }
                    else if (physicalNotchIndicatorGameObject.activeSelf)
                        physicalNotchIndicatorGameObject.SetActive(false);
                }
            }
        }

        //HMD marker

        public void SaveHMDMarkerProps() {
            if (hmdMarker == null)
                return;

            hmdMarkerColor = (Color)hudumColorInfo.GetValue(hmdMarker);
            hmdMarkerImageColor = hmdMarker.image.color;
            hmdMarkerFlashing = (bool)hudumFlashingInfo.GetValue(hmdMarker);

            hmdMarkerScale = hmdMarker.image.transform.localScale.x;
            hmdMarkerAlwaysMaximized = hmdMarker.alwaysMaximized;
        }

        public void RestoreHMDMarkerProps() {
            if (MissileManagedByThreatList() || hmdMarker == null)
                return;

            hudumColorInfo.SetValue(hmdMarker, hmdMarkerColor);
            hmdMarker.image.color = hmdMarkerImageColor;
            if (missileData.FlashMarker)
                hmdMarker.SetFlashing(hmdMarkerFlashing);

            var transform = hmdMarker.image.transform;
            transform.localScale = Vector3.one * hmdMarkerScale;
            hmdMarker.alwaysMaximized = hmdMarkerAlwaysMaximized;
        }

        public void SetHMDMarkerColor() {
            if (hmdMarker == null)
                return;

            var color = missileData.ItemColor;
            hudumColorInfo.SetValue(hmdMarker, color);
            hmdMarker.image.color = color;
            if (missileData.FlashMarker)
                hmdMarker.SetFlashing(true);
        }

        public void SetHMDMarkerScale() {
            if (hmdMarker == null)
                return;

            var transform = hmdMarker.image.transform;
            transform.localScale = Vector3.one * hmdMarker.unit.definition.iconSize * missileData.HMDMarkerScale;
            hmdMarker.alwaysMaximized = true;
        }

        //Map icon

        public void SaveMapIconProps() {
            if (mapIcon == null)
                return;

            mapIconColor = mapIcon.iconImage.color;
            mapIconFlashing = (bool)mapIconFlashingInfo.GetValue(mapIcon);
            mapIconScale = (float)mapIconUnitSizeFactorInfo.GetValue(mapIcon);
        }

        public void RestoreMapIconProps() {
            if (mapIcon == null)
                return;

            if (!MissileManagedByThreatList()) {
                //works ok without call to UnitMapIcon_UpdateColor()
                //mapIcon.UnitMapIcon_UpdateColor();
                mapIcon.iconImage.color = mapIconColor;
                if (missileData.FlashMarker)
                    mapIconFlashingInfo.SetValue(mapIcon, mapIconFlashing);
            }

            //unitSizeFactor should be restored even if missile is managed by ThreatList
            mapIconUnitSizeFactorInfo.SetValue(mapIcon, mapIconScale);
        }

        public void SetMapIconColor() {
            if (mapIcon == null)
                return;

            mapIcon.iconImage.color = missileData.ItemColor;
            if (missileData.FlashMarker)
                mapIconFlashingInfo.SetValue(mapIcon, true);
        }

        public void SetMapIconScale() {
            if (mapIcon == null)
                return;

            var unitSizeFactor = (float)mapIconUnitSizeFactorInfo.GetValue(mapIcon);
            unitSizeFactor = missileData.MapIconScale;
            mapIconUnitSizeFactorInfo.SetValue(mapIcon, unitSizeFactor);
        }

        public bool MissileManagedByThreatList() {
            var combatHUD = UIBindings.Game.GetCombatHUDComponent();
            var threatList = threatListCache.GetValue(combatHUD);
            var itemLookup = threatListItemLookupCache.GetValue(threatList);
            return itemLookup.ContainsKey(missile.persistentID);
        }
    }

    private static Aircraft currentAircraft = null;
    private static Dictionary<Missile, ThreatItemData> threatItems = new ();
    private static List<Missile> toRemove = new ();
    private static List<PhysicalThreatItem> physicalThreatItemPool = new ();
    private static List<object> physicalNotchIndicatorPool = new ();

    private static TraverseCache<CombatHUD, ThreatList> threatListCache = new ("threatList");
    private static TraverseCache<ThreatList, GameObject> threatItemPrefabCache = new ("threatItemPrefab");
    private static TraverseCache<ThreatList, Dictionary<PersistentID, ThreatItem>> threatListItemLookupCache = new ("itemLookup");
    private static FieldInfo textInfo = AccessTools.Field(typeof(ThreatItem), "text");
    private static FieldInfo notchIndicatorInfo = AccessTools.Field(typeof(ThreatItem), "notchIndicator");
    private static FieldInfo notchIndicatorBoxInfo = AccessTools.Field(typeof(ThreatItem), "notchIndicatorBox");
    private static FieldInfo notchIndicatorLabelInfo = AccessTools.Field(typeof(ThreatItem), "notchIndicatorLabel");
    private static FieldInfo notchLineInfo = AccessTools.Field(typeof(ThreatItem), "notchLine");
    private static FieldInfo vectorLineInfo = AccessTools.Field(typeof(ThreatItem), "vectorLine");
    private static MethodInfo foundIconInfo = AccessTools.Method(typeof(ThreatItem), "FoundIcon");
    private static MethodInfo alignVectorLineInfo = AccessTools.Method(typeof(ThreatItem), "AlignVectorLine");
    private static FieldInfo hudumColorInfo = AccessTools.Field(typeof(HUDUnitMarker), "color");
    private static FieldInfo hudumFlashingInfo = AccessTools.Field(typeof(HUDUnitMarker), "flashing");
    private static FieldInfo mapIconUnitSizeFactorInfo = AccessTools.Field(typeof(UnitMapIcon), "unitSizeFactor");
    private static FieldInfo mapIconFlashingInfo = AccessTools.Field(typeof(UnitMapIcon), "flashing");
    private static FieldInfo mapIconSelectedInfo = AccessTools.Field(typeof(UnitMapIcon), "isSelected");

    private static FieldInfo rowSpacingInfo = AccessTools.Field(typeof(PhysicalThreatDisplayOverlay), "rowSpacing");
    private static FieldInfo stackUpwardInfo = AccessTools.Field(typeof(PhysicalThreatDisplayOverlay), "stackUpward");
    private static FieldInfo activeThreatsInfo = AccessTools.Field(typeof(PhysicalThreatDisplayOverlay), "activeThreats");
    private static FieldInfo physicalThreatItemPrefabInfo = AccessTools.Field(typeof(PhysicalThreatDisplayOverlay), "threatItemPrefab");
    private static FieldInfo physicalThreatStackRootInfo = AccessTools.Field(typeof(PhysicalThreatDisplayOverlay), "threatStackRoot");
    private static FieldInfo physicalNotchIndicatorPrefabInfo = AccessTools.Field(typeof(PhysicalThreatDisplayOverlay), "notchIndicatorPrefab");
    private static FieldInfo physicalTextScalerInfo = AccessTools.Field(typeof(PhysicalThreatDisplayOverlay), "textScaler");

    private static void UpdateMissileWarningSystem() {
        var aircraft = GameBindings.Player.Aircraft.GetAircraft();
        var mws = aircraft != null ? aircraft.GetMissileWarningSystem() : null;
        if (mws == missileWarningSystem) return;
        // Remove only our callbacks when leaving an aircraft (including no cockpit).
        if (missileWarningSystem != null) {
            missileWarningSystem.onMissileWarning -= OnMissileWarning;
            missileWarningSystem.offMissileWarning -= OffMissileWarning;
        }
        missileWarningSystem = mws;
        if (missileWarningSystem != null) {
            missileWarningSystem.onMissileWarning += OnMissileWarning;
            missileWarningSystem.offMissileWarning += OffMissileWarning;
        }
    }

    private static void AddThreatItemIfNeeded(Missile missile) {
        //ThreatItem.FoundIcon() will throw exception if either players' aircraft or missile is null
        if (GameBindings.Player.Aircraft.GetAircraft() == null || missile == null) {
            return;
        }

        if (ProcessOnlyEnemyMissiles && GameBindings.GameState.GetFactionMode(missile) == FactionMode.Friendly) {
            return;
        }

        MissileData missileData = null;
        var seekerType = missile.GetSeekerType();
        foreach (var md in missileDatum) {
            if (md.SeekerTypes.Matches(seekerType)) {
                missileData = md;
                break;
            }
        }
        if (missileData == null) {
            return;
        }

        var threatItemData = new ThreatItemData (missile, missileData);
        if (!threatItemData.Valid) {
            return;
        }

        threatItems[missile] = threatItemData;
    }

    private static void RemoveThreatItemIfNeeded(Missile missile) {
        if (threatItems.TryGetValue(missile, out var threatItemData)) {
            threatItemData.Active = false;
            threatItemData.physicalThreatItem.Release();
            ((GameObject)physicalNotchIndicatorGameObjectInfo.GetValue(threatItemData.physicalNotchIndicator)).SetActive(false);
            threatItems.Remove(missile);
        }
    }

    private static void UpdateThreatItems() {
        toRemove.Clear();
        try {
            var aircraft = GameBindings.Player.Aircraft.GetAircraft();
            if (aircraft == null)
                return;
            var hq = aircraft.NetworkHQ;
            if (hq == null)
                return;

            if (aircraft != currentAircraft) {
                currentAircraft = aircraft;
                DestroyThreatItems();
            }
            else {
                foreach ((var missile, var threatItemData) in threatItems) {
                    if (missile == null) {
                        threatItemData.Active = false;
                        UnityEngine.Object.Destroy(threatItemData.threatItem.gameObject);
                        UnityEngine.Object.Destroy(threatItemData.physicalThreatItem.gameObject);
                        toRemove.Add(missile);
                    }
                }
                foreach (var missile in toRemove)
                    threatItems.Remove(missile);
            }

            if (HideOnMissileWarning && missileWarningSystem.knownMissiles.Count > 0) {
                foreach (var threatItemData in threatItems.Values)
                    threatItemData.Active = false;
                return;
            }

            var aircraftGlobalPos = aircraft.GlobalPosition();
            foreach ((var missile, var threatItemData) in threatItems) {
                var shouldAnimate = false;
                if (!threatItemData.MissileManagedByThreatList() && hq.TryGetKnownPosition(missile, out var missileGlobalPos)) {
                    if (threatItemData.missileData.IgnoreY) {
                        aircraftGlobalPos.y = 0;
                        missileGlobalPos.y = 0;
                    }
                    (var toAircraftNormalized, var toAircraftMagniture_m) = MathUtils.CalcNormalizedAndMagnitude(aircraftGlobalPos - missileGlobalPos);
                    var distance_m = threatItemData.missileData.distance_m;
                    if (distance_m > 0 && toAircraftMagniture_m < distance_m) {
                        var dotThreshold = threatItemData.missileData.dotThreshold;
                        var closestApproachThreshold_m2 = threatItemData.missileData.closestApproachThreshold_m2;
                        if (dotThreshold > 0) {
                            var missileVelocityNormalized = missile.rb.velocity.normalized;
                            if (Vector3.Dot(toAircraftNormalized, missileVelocityNormalized) > dotThreshold)
                                shouldAnimate |= true;
                        }
                        if (!shouldAnimate && closestApproachThreshold_m2 > 0) {
                            /* Qa = Pa + Va*t, Qm = Pm + Vm*t, D = |Qa - Qm|
                              Qax = Pax + Vax*t, ...
                              D**2 = (Qax - Qmx)**2 + (Qay - Qmy)**2 + ... = (Pax - Pmx + (Vax - Vmx)*t)**2 + ... = (dPx + dVx*t)**2 + ... = 
                              = dPx**2 + dPy**2 + dPz**2 + 2*(dPx*dVx + dPy*dVy + dPz*dVz)*t + (dVx**2 + dVy**2 + dVz**2)*t**2 = 
                              = dot(dP, dP) + 2*dot(dP, dV)*t + dot(dV, dV)*t**2
                              diff by t: E = 2*dot(dP, dV) + 2*dot(dV, dV)*t
                              min D => E = 0 => 2*dot(dP, dV) + 2*dot(dV, dV)*t = 0 => t = -dot(dP, dV)/dot(dV, dV),
                              so for t > 0 dot(dP, dV) < 0
                              Calc t, if t > 0 calc D**2, calc D = sqrt(D**2), if D < threshold, animate */
                            var deltaPos = aircraftGlobalPos - missileGlobalPos;
                            var deltaVel = aircraft.rb.velocity - missile.rb.velocity;
                            if (threatItemData.missileData.IgnoreY) {
                                deltaVel.y = 0;
                            }
                            var deltaVelMagnitudeSquared = Vector3.Dot(deltaVel, deltaVel);
                            if (deltaVelMagnitudeSquared > 1e-6) {
                                var dotDeltaPosDeltaVel = Vector3.Dot(deltaPos, deltaVel);
                                if (dotDeltaPosDeltaVel < 0) {
                                    var t = -dotDeltaPosDeltaVel / deltaVelMagnitudeSquared;
                                    var closestApproach_m2 = Vector3.Dot(deltaPos, deltaPos) + 2.0f*dotDeltaPosDeltaVel*t + deltaVelMagnitudeSquared*t*t;
                                    if (closestApproach_m2 < closestApproachThreshold_m2)
                                        shouldAnimate |= true;
                                }
                            }
                        }
                    }
                }

                if (shouldAnimate) {
                    if (!threatItemData.Active) {
                        threatItemData.Active = true;
                    }

                    threatItemData.Animate();

                }
                else if (threatItemData.Active) {
                    threatItemData.Active = false;
                }
            }

            if (UIBindings.Game.IsPhysicalHUDEnabled()) {
                //sort (?) and align physical threat items
                var physicalThreatDisplayOverlay = PhysicalThreatDisplayOverlay.Instance;
                if (physicalThreatDisplayOverlay != null) {
                    var rowSpacing = (float)rowSpacingInfo.GetValue(physicalThreatDisplayOverlay);
                    var direction = (bool)stackUpwardInfo.GetValue(physicalThreatDisplayOverlay) ? 1f : -1f;
                    var activeThreats = (List<PhysicalThreatItem>)activeThreatsInfo.GetValue(physicalThreatDisplayOverlay);
                    var activeThreatsCount = activeThreats.Count;
                    var threatItemsValues = threatItems.Values;
                    int i = 0;
                    foreach (var threatItem in threatItemsValues) {
                        var physicalThreatItem = threatItem.physicalThreatItem;
                        if (physicalThreatItem != null && !physicalThreatItem.gameObject.activeSelf)
                            continue;
                        var y = (float)(i + activeThreatsCount) * direction * rowSpacing;
                        physicalThreatItem.transform.localPosition = new Vector3(0f, y, 0f);
                        i++;
                    }
                }
            }
        } finally {
            toRemove.Clear();
        }
    }

    private static void DestroyThreatItems() {
        toRemove.Clear();
        foreach (var threatItemData in threatItems.Values) {
            threatItemData.DestroySelf();
        }
        threatItems.Clear();
        physicalThreatItemPool.Clear();
        physicalNotchIndicatorPool.Clear();
    }

    private static void OnMissileWarning(MissileWarning.OnMissileWarning e) {
        if (threatItems.TryGetValue(e.missile, out var threatItemData)) {
            threatItemData.Active = false;
        }
    }

    private static void OffMissileWarning(MissileWarning.OffMissileWarning e) {
        if (threatItems.TryGetValue(e.missile, out var threatItemData)) {
            threatItemData.Active = true;
        }
    }

    private static PhysicalThreatItem GetOrCreatePhysicalThreatItem() {
        PhysicalThreatItem physicalThreatItem = null;

        foreach (var physicalThreatItem2 in physicalThreatItemPool) {
            if (!physicalThreatItem2.IsActive)
                physicalThreatItem = physicalThreatItem2;
        }

        if (physicalThreatItem == null) {
            var physicalThreatDisplayOverlay = PhysicalThreatDisplayOverlay.Instance;
            if (physicalThreatDisplayOverlay != null) {
                var physicalThreatItemPrefab = (GameObject)physicalThreatItemPrefabInfo.GetValue(physicalThreatDisplayOverlay);
                var physicalThreatStackRoot = (Transform)physicalThreatStackRootInfo.GetValue(physicalThreatDisplayOverlay);
                var rootTransform = physicalThreatStackRoot != null ? physicalThreatStackRoot : physicalThreatDisplayOverlay.transform;
                physicalThreatItem = UnityEngine.Object.Instantiate(physicalThreatItemPrefab, rootTransform).GetComponent<PhysicalThreatItem>();
                if (physicalThreatItem != null)
                    physicalThreatItemPool.Add(physicalThreatItem);
            }
        }

        return physicalThreatItem;
    }

    private static Type notchIndicatorType = AccessTools.Inner(typeof(PhysicalThreatDisplayOverlay), "NotchIndicatorInstance");
    private static ConstructorInfo physicalNotchIndicatorCtor = AccessTools.Constructor(notchIndicatorType, Type.EmptyTypes);
    private static FieldInfo physicalNotchIndicatorGameObjectInfo = AccessTools.Field(notchIndicatorType, "gameObject");
    private static FieldInfo physicalNotchIndicatorTransformInfo = AccessTools.Field(notchIndicatorType, "transform");
    private static FieldInfo physicalNotchIndicatorBoxLinesInfo = AccessTools.Field(notchIndicatorType, "boxLines");
    private static FieldInfo physicalNotchIndicatorLabelInfo = AccessTools.Field(notchIndicatorType, "label");
    private static MethodInfo physicalNotchIndicatorUpdateSteeringInfo = AccessTools.Method(notchIndicatorType, "UpdateSteering");

    //returns NotchIndicatorInstance
    private static object GetOrCreatePhysicalNotchIndicator() {
        object physicalNotchIndicator = null;

        foreach (var physicalNotchIndicator2 in physicalNotchIndicatorPool) {
            var gameObject = (GameObject)physicalNotchIndicatorGameObjectInfo.GetValue(physicalNotchIndicator2);
            if (!gameObject.activeSelf)
                physicalNotchIndicator = physicalNotchIndicator2;
        }

        if (physicalNotchIndicator == null) {
            var physicalThreatDisplayOverlay = PhysicalThreatDisplayOverlay.Instance;
            if (physicalThreatDisplayOverlay != null) {
                var physicalNotchIndicatorPrefab = (GameObject)physicalNotchIndicatorPrefabInfo.GetValue(physicalThreatDisplayOverlay);
                var physicalNotchIndicatorGameObject = UnityEngine.Object.Instantiate(physicalNotchIndicatorPrefab, physicalThreatDisplayOverlay.transform);
                if (physicalNotchIndicatorGameObject != null) {
                    physicalNotchIndicatorGameObject.name = $"EMWSNotchIndicator_{physicalNotchIndicatorPool.Count}";
                    physicalNotchIndicator = physicalNotchIndicatorCtor.Invoke(Array.Empty<object>());
                    if (physicalNotchIndicator != null) {
                        physicalNotchIndicatorGameObjectInfo.SetValue(physicalNotchIndicator, physicalNotchIndicatorGameObject);
                        physicalNotchIndicatorTransformInfo.SetValue(physicalNotchIndicator, physicalNotchIndicatorGameObject.transform);
                        physicalNotchIndicatorBoxLinesInfo.SetValue(physicalNotchIndicator, physicalNotchIndicatorGameObject.GetComponentsInChildren<MeshRenderer>(includeInactive: true));
                        physicalNotchIndicatorLabelInfo.SetValue(physicalNotchIndicator, physicalNotchIndicatorGameObject.GetComponentInChildren<TextMeshPro>(includeInactive: true));
                    };
                    physicalNotchIndicatorPool.Add(physicalNotchIndicator);
                    physicalNotchIndicatorGameObject.SetActive(false);
                    var textScaler = (PhysicalTextScaler)physicalTextScalerInfo.GetValue(physicalThreatDisplayOverlay);
                    textScaler.Apply(PhysicalHUDScaling.TextFactor, (TextMeshPro)physicalNotchIndicatorLabelInfo.GetValue(physicalNotchIndicator));
                }
            }
        }

        return physicalNotchIndicator;
    }

    [HarmonyPatch(typeof(MainMenu), "Start")]
    public class OnMainMenuStart {
        static void Postfix() {
            Init();
        }
    }

    //ThreatItem depends on UnitMapIcon created for missile, so hooking DynamicMap methods that create and remove map icons
    [HarmonyPatch(typeof(DynamicMap), "TrySpawnIcon")]
    private class OnDynamicMapTrySpawnIcon {
        public static void Postfix(bool __result, Unit unit) {
            if (__result && unit is Missile missile) {
                AddThreatItemIfNeeded(missile);
            }
        }
    }

    [HarmonyPatch(typeof(DynamicMap), "RemoveIcon")]
    private class OnDynamicMapRemoveIcon {
        public static void Prefix(MapIcon mapIcon) {
            if (mapIcon is UnitMapIcon unitMapIcon && unitMapIcon.unit is Missile missile) {
                RemoveThreatItemIfNeeded(missile);
            }
        }
    }

    [HarmonyPatch(typeof(HUDUnitMarker), "UpdateColor")]
    public class OnHUDUnitMarkerUpdateColor {
        public static void Postfix(ref HUDUnitMarker __instance) {
            if (__instance.selected)
               return;
            var missile = __instance.unit as Missile;
            if (missile == null)
                return;
            if (!threatItems.TryGetValue(missile, out var threatItemData))
                return;
            if (!threatItemData.Active)
                return;

            threatItemData.SetHMDMarkerColor();
        }
    }

    //Overriding scale set by UpdateMaximized()
    [HarmonyPatch(typeof(HUDUnitMarker), "UpdateMaximized")]
    public class OnHUDUnitMarkerUpdateMaximized {
        public static void Postfix(ref HUDUnitMarker __instance) {
            if (__instance.selected)
               return;
            var missile = __instance.unit as Missile;
            if (missile == null)
                return;
            if (!threatItems.TryGetValue(missile, out var threatItemData))
                return;
            if (!threatItemData.Active)
                return;

            threatItemData.SetHMDMarkerScale();
        }
    }

    [HarmonyPatch]
    public class OnUnitMapIcon_UpdateColor {
        [HarmonyTargetMethods]
        private static IEnumerable<MethodInfo> TargetMethods() {
            var unitMapIconUpdateColorInfo = AccessTools.Method(typeof(UnitMapIcon), "UpdateColor");
            var unitMapIcon_UpdateColorInfo = AccessTools.Method(typeof(UnitMapIcon), "UnitMapIcon_UpdateColor");
            yield return unitMapIconUpdateColorInfo != null ? unitMapIconUpdateColorInfo : unitMapIcon_UpdateColorInfo;
        }

        [HarmonyPostfix]
        private static void Postfix(ref UnitMapIcon __instance, ref bool ___isSelected) {
            if (___isSelected)
               return;
            var missile = __instance.unit as Missile;
            if (missile == null)
                return;
            if (!threatItems.TryGetValue(missile, out var threatItemData))
                return;
            if (!threatItemData.Active)
                return;

            threatItemData.SetMapIconColor();
        }
    }

    //Overriding colors of flashing map icon
    [HarmonyPatch(typeof(UnitMapIcon), "UpdateIcon")]
    public class OnUnitMapIconUpdateIcon {
        public static void Postfix(ref UnitMapIcon __instance, ref bool ___flashing) {
            if (!___flashing)
                return;
            var missile = __instance.unit as Missile;
            if (missile == null)
                return;
            if (!threatItems.TryGetValue(missile, out var threatItemData))
                return;
            if (!threatItemData.Active)
                return;

            float t = Mathf.Sin(Time.realtimeSinceStartup * 20f) * 0.5f + 0.5f;
            __instance.iconImage.color = Color.Lerp(threatItemData.missileData.ItemColor, ThemeManager.Active.ColorTheme.MapIconHostileSelected, t);
        }
    }

    private static Type frameStateType = AccessTools.TypeByName("NuclearOption.PhysicalHUD.PhysicalHUDMarkerManager+FrameState");
    private static FieldInfo hasTargetsInfo = AccessTools.Field(frameStateType, "hasTargets");
    private static FieldInfo weaponManagerInfo = AccessTools.Field(frameStateType, "weaponManager");

    public static bool SetupPhysicalHUDMarker(ref PhysicalHUDMarkerManager.MarkerInput markerInput, Unit unit) {
        if (unit is Missile missile && threatItems.TryGetValue(missile, out var threatItemData) && threatItemData.Active) {
            var missileData = threatItemData.missileData;
            markerInput.isFlashing = (byte)(missileData.FlashMarker ? 1 : 0);
            markerInput.color = missileData.ItemColor;
            markerInput.isMinimized = (byte)0;
            markerInput.drawState = (byte)1; //Observed
            markerInput.baseIconSize = unit.definition.iconSize * missileData.HMDMarkerScale;
            return true;
        }
        else
            return false;
    }

    [HarmonyPatch(typeof(PhysicalHUDMarkerManager), "SetupMarkerForUnit")]
    public class OnPhysicalHUDMarkerManagerSetupMarkerForUnit {
        public static void Postfix(ref PhysicalHUDMarkerManager.MarkerInput __result, ref object frame, Unit unit) {
            if (HMDDeclutterPlugin.initialized)
                return;
            bool isTarget = (bool)hasTargetsInfo.GetValue(frame) && ((WeaponManager)weaponManagerInfo.GetValue(frame)).CheckIsTarget(unit);
            if (isTarget)
                return;
            else
                SetupPhysicalHUDMarker(ref __result, unit);
        }
    }

    [HarmonyPatch(typeof(TacScreen), "Initialize")]
    public static class OnPlatformStart {
        static void Postfix() {
            UpdateMissileWarningSystem();
        }
    }

    [HarmonyPatch(typeof(TacScreen), "OnDestroy")]
    public static class OnPlatformStop {
        static void Prefix() {
            DestroyThreatItems();
        }
    }

    [HarmonyPatch(typeof(TacScreen), "Update")]
    public static class OnPlatformUpdate {
        static void Postfix() {
            UpdateThreatItems();
        }
    }
};
