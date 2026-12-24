using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace FBExpanded
{
    public class WarheadSettingEntry : IExposable
    {
        public string defName;
        public float damageMult = 1.0f;
        public float radiusMult = 1.0f;
        public float clusterCountMult = 1.0f;
        public bool ignoreWalls = false;

        public WarheadSettingEntry() { }

        public WarheadSettingEntry(string defName, bool defaultIgnoreWalls = false)
        {
            this.defName = defName;
            this.ignoreWalls = defaultIgnoreWalls;
        }

        public void ExposeData()
        {
            Scribe_Values.Look(ref defName, "defName");
            Scribe_Values.Look(ref damageMult, "damageMult", 1.0f);
            Scribe_Values.Look(ref radiusMult, "radiusMult", 1.0f);
            Scribe_Values.Look(ref clusterCountMult, "clusterCountMult", 1.0f);
            Scribe_Values.Look(ref ignoreWalls, "ignoreWalls", false);
        }
    }

    public class FBXSettings : ModSettings
    {
        public float globalDamageMult = 1.0f;
        public float globalRadiusMult = 1.0f;
        public float clusterCountMult = 1.0f;
        public bool globalIgnoreWalls = false;

        public float gasDurationMult = 1.0f;
        public float gasLethalityMult = 1.0f;
        public bool fullMapNukeStripThickRoof = true;
        public bool missileStrikeMusicEnabled = true;
        public bool disableEnemyColonyRoofCollapseAlerts = true;

        public float wpBuildingDamageMult = 2.5f;
        public bool anthraxContaminationEnabled = true;

        public List<WarheadSettingEntry> warheadEntries = new List<WarheadSettingEntry>();

        public override void ExposeData()
        {
            Scribe_Values.Look(ref globalDamageMult, "globalDamageMult", 1.0f);
            Scribe_Values.Look(ref globalRadiusMult, "globalRadiusMult", 1.0f);
            Scribe_Values.Look(ref clusterCountMult, "clusterCountMult", 1.0f);
            Scribe_Values.Look(ref globalIgnoreWalls, "globalIgnoreWalls", false);

            Scribe_Values.Look(ref gasDurationMult, "gasDurationMult", 1.0f);
            Scribe_Values.Look(ref gasLethalityMult, "gasLethalityMult", 1.0f);
            Scribe_Values.Look(ref fullMapNukeStripThickRoof, "fullMapNukeStripThickRoof", true);
            Scribe_Values.Look(ref missileStrikeMusicEnabled, "missileStrikeMusicEnabled", true);
            Scribe_Values.Look(ref disableEnemyColonyRoofCollapseAlerts, "disableEnemyColonyRoofCollapseAlerts", true);

            Scribe_Values.Look(ref wpBuildingDamageMult, "wpBuildingDamageMult", 2.5f);
            Scribe_Values.Look(ref anthraxContaminationEnabled, "anthraxContaminationEnabled", true);

            Scribe_Collections.Look(ref warheadEntries, "warheadEntries", LookMode.Deep);
            if (warheadEntries == null) warheadEntries = new List<WarheadSettingEntry>();
            base.ExposeData();
        }

        public static bool DefaultIgnoreWalls(string defName)
        {
            return defName == "FBX_Warhead_Thermobaric_Light"
                || defName == "FBX_Warhead_Thermobaric_Heavy"
                || defName == "FBX_Warhead_Nuclear_Tactical"
                || defName == "FBX_Warhead_Nuclear_FullMap"
                || defName == "FBX_Warhead_EMP";
        }

        public void ResetToDefaults()
        {
            globalDamageMult = 1.0f;
            globalRadiusMult = 1.0f;
            clusterCountMult = 1.0f;
            globalIgnoreWalls = false;
            gasDurationMult = 1.0f;
            gasLethalityMult = 1.0f;
            fullMapNukeStripThickRoof = true;
            missileStrikeMusicEnabled = true;
            disableEnemyColonyRoofCollapseAlerts = true;
            wpBuildingDamageMult = 2.5f;
            anthraxContaminationEnabled = true;
            if (warheadEntries != null)
            {
                for (int i = 0; i < warheadEntries.Count; i++)
                {
                    WarheadSettingEntry e = warheadEntries[i];
                    if (e == null) continue;
                    e.damageMult = 1.0f;
                    e.radiusMult = 1.0f;
                    e.clusterCountMult = 1.0f;
                    e.ignoreWalls = DefaultIgnoreWalls(e.defName);
                }
            }
        }

        public WarheadSettingEntry GetOrCreate(string defName)
        {
            WarheadSettingEntry found = warheadEntries.FirstOrDefault(e => e != null && e.defName == defName);
            if (found != null) return found;

            found = new WarheadSettingEntry(defName, DefaultIgnoreWalls(defName));
            warheadEntries.Add(found);
            return found;
        }
    }

    public class FBExpandedMod : Mod
    {
        public static FBXSettings Settings;
        private Vector2 scrollPos = Vector2.zero;
        private bool warheadFoldoutOpen = false;
        private List<Def> cachedWarheads;

        public FBExpandedMod(ModContentPack content) : base(content)
        {
            Settings = GetSettings<FBXSettings>();
        }

        public override string SettingsCategory() => "FBX_Settings_Category".Translate();

        private List<Def> GetAllWarheads()
        {
            if (cachedWarheads != null && cachedWarheads.Count > 0) return cachedWarheads;

            cachedWarheads = new List<Def>();
            Type partDefType = AccessTools.TypeByName("Fortified.MissilePartDef");
            if (partDefType == null) return cachedWarheads;

            FieldInfo catField = AccessTools.Field(partDefType, "category");
            foreach (Def def in GenDefDatabase.GetAllDefsInDatabaseForDef(partDefType))
            {
                if (catField?.GetValue(def)?.ToString() == "Warhead")
                {
                    cachedWarheads.Add(def);
                    Settings.GetOrCreate(def.defName);
                }
            }
            cachedWarheads = cachedWarheads.OrderBy(d => d.defName.StartsWith("FBX_") ? 0 : 1).ThenBy(d => d.label).ToList();
            return cachedWarheads;
        }

        public override void DoSettingsWindowContents(Rect inRect)
        {
            List<Def> warheads = GetAllWarheads();
            int clusterWarheadCount = warheads.Count(WarheadDefScaler.IsClusterWarhead);
            float foldoutHeight = warheadFoldoutOpen ? (warheads.Count * 86f + clusterWarheadCount * 26f + 44f) : 0f;
            Rect viewRect = new Rect(0f, 0f, inRect.width - 20f, 700f + foldoutHeight);

            Widgets.BeginScrollView(inRect, ref scrollPos, viewRect);
            Listing_Standard listing = new Listing_Standard();
            listing.Begin(viewRect);

            if (listing.ButtonText("FBX_Settings_Reset".Translate()))
            {
                Settings.ResetToDefaults();
                WarheadDefScaler.ApplyAll(log: false);
            }
            listing.Gap(4f);

            listing.Label("FBX_Settings_GlobalHeader".Translate());
            Settings.globalDamageMult = DrawSlider(listing,
                "FBX_Settings_GlobalDamage".Translate(Settings.globalDamageMult.ToString("F2")).ToString(),
                Settings.globalDamageMult, 0.2f, 5.0f);
            Settings.globalRadiusMult = DrawSlider(listing,
                "FBX_Settings_GlobalRadius".Translate(Settings.globalRadiusMult.ToString("F2")).ToString(),
                Settings.globalRadiusMult, 0.2f, 4.0f);
            Settings.clusterCountMult = DrawSlider(listing,
                "FBX_Settings_GlobalClusterCount".Translate(Settings.clusterCountMult.ToString("F2")).ToString(),
                Settings.clusterCountMult, 0.2f, 5.0f);
            listing.CheckboxLabeled("FBX_Settings_GlobalIgnoreWalls".Translate(), ref Settings.globalIgnoreWalls);
            listing.CheckboxLabeled("FBX_Settings_FullMapStripThickRoof".Translate(), ref Settings.fullMapNukeStripThickRoof);
            listing.CheckboxLabeled("FBX_Settings_MissileStrikeMusic".Translate(), ref Settings.missileStrikeMusicEnabled);
            listing.CheckboxLabeled("FBX_Settings_DisableEnemyRoofCollapseAlerts".Translate(), ref Settings.disableEnemyColonyRoofCollapseAlerts);

            listing.GapLine();
            listing.Label("FBX_Settings_GasHeader".Translate());
            Settings.gasDurationMult = DrawSlider(listing,
                "FBX_Settings_GasDuration".Translate(Settings.gasDurationMult.ToString("F2")).ToString(),
                Settings.gasDurationMult, 0.2f, 4.0f);
            Settings.gasLethalityMult = DrawSlider(listing,
                "FBX_Settings_GasLethality".Translate(Settings.gasLethalityMult.ToString("F2")).ToString(),
                Settings.gasLethalityMult, 0.2f, 4.0f);
            Settings.wpBuildingDamageMult = DrawSlider(listing,
                "FBX_Settings_WP_BuildingDamage".Translate(Settings.wpBuildingDamageMult.ToString("F2")).ToString(),
                Settings.wpBuildingDamageMult, 1.0f, 6.0f);
            listing.CheckboxLabeled("FBX_Settings_AnthraxContamination".Translate(), ref Settings.anthraxContaminationEnabled);

            listing.GapLine();
            string arrow = warheadFoldoutOpen ? "▼" : "▶";
            if (listing.ButtonText("FBX_Settings_WarheadFoldout".Translate(arrow, warheads.Count)))
            {
                warheadFoldoutOpen = !warheadFoldoutOpen;
            }

            if (warheadFoldoutOpen)
            {
                Rect rowBtns = listing.GetRect(28f);
                if (Widgets.ButtonText(new Rect(rowBtns.x, rowBtns.y, rowBtns.width * 0.48f, 26f), "FBX_Settings_AllIgnoreOn".Translate()))
                {
                    foreach (var d in warheads) Settings.GetOrCreate(d.defName).ignoreWalls = true;
                }
                if (Widgets.ButtonText(new Rect(rowBtns.x + rowBtns.width * 0.52f, rowBtns.y, rowBtns.width * 0.48f, 26f), "FBX_Settings_AllIgnoreOff".Translate()))
                {
                    foreach (var d in warheads) Settings.GetOrCreate(d.defName).ignoreWalls = false;
                }

                listing.Gap(6f);
                foreach (Def def in warheads)
                {
                    WarheadSettingEntry entry = Settings.GetOrCreate(def.defName);
                    string title = string.IsNullOrEmpty(def.label) ? def.defName : $"{def.LabelCap} ({def.defName})";
                    listing.Label(title);

                    Rect slidersRect = listing.GetRect(24f);
                    float third = slidersRect.width / 3f;
                    Widgets.Label(new Rect(slidersRect.x, slidersRect.y, third - 6f, 22f),
                        "FBX_Settings_WarheadDamage".Translate(entry.damageMult.ToString("F2")));
                    entry.damageMult = (float)Math.Round(Widgets.HorizontalSlider(new Rect(slidersRect.x + 80f, slidersRect.y + 4f, third - 92f, 18f), entry.damageMult, 0.2f, 5.0f), 2);

                    Widgets.Label(new Rect(slidersRect.x + third, slidersRect.y, third - 6f, 22f),
                        "FBX_Settings_WarheadRadius".Translate(entry.radiusMult.ToString("F2")));
                    entry.radiusMult = (float)Math.Round(Widgets.HorizontalSlider(new Rect(slidersRect.x + third + 80f, slidersRect.y + 4f, third - 92f, 18f), entry.radiusMult, 0.2f, 4.0f), 2);

                    Widgets.CheckboxLabeled(new Rect(slidersRect.x + third * 2f + 10f, slidersRect.y, third - 14f, 22f),
                        "FBX_Settings_IgnoreWalls".Translate(), ref entry.ignoreWalls);
                    if (WarheadDefScaler.IsClusterWarhead(def))
                    {
                        Rect clusterRect = listing.GetRect(24f);
                        Widgets.Label(new Rect(clusterRect.x, clusterRect.y, 150f, 22f),
                            "FBX_Settings_WarheadClusterCount".Translate(entry.clusterCountMult.ToString("F2")));
                        entry.clusterCountMult = (float)Math.Round(Widgets.HorizontalSlider(
                            new Rect(clusterRect.x + 160f, clusterRect.y + 4f, clusterRect.width - 172f, 18f),
                            entry.clusterCountMult, 0.2f, 5.0f), 2);
                    }
                    listing.GapLine(6f);
                }
            }

            listing.End();
            Widgets.EndScrollView();
            WarheadDefScaler.ApplyAll(log: false);
            base.DoSettingsWindowContents(inRect);
        }

        public override void WriteSettings()
        {
            base.WriteSettings();
            WarheadDefScaler.ApplyAll(log: true);
            if (Settings != null && !Settings.anthraxContaminationEnabled)
            {
                foreach (Map map in Find.Maps)
                {
                    MapComponent_AnthraxContamination.Get(map)?.ClearContamination();
                }
            }
        }

        private static float DrawSlider(Listing_Standard listing, string label, float value, float min, float max)
        {
            listing.Label(label);
            return (float)Math.Round(listing.Slider(value, min, max), 2);
        }
    }

    // ==================== 径向格子安全上限（兼容 VEF 200 / CE 119 冲突） ====================
    public static class FBXRadial
    {
        public const float CombatExtendedSafeRadius = 119f;
        private static bool? ceRadialCapped;

        public static float SafeMaxRadius()
        {
            float max = GenRadial.MaxRadialPatternRadius;
            if (ceRadialCapped == null)
            {
                ceRadialCapped = AccessTools.TypeByName("CombatExtended.HarmonyCE.Harmony_GenRadial") != null;
            }
            if (ceRadialCapped.Value) max = Mathf.Min(max, CombatExtendedSafeRadius);
            return Mathf.Max(1f, max);
        }

        public static float MaxExplosionRadius => Mathf.Max(0.5f, SafeMaxRadius() - 0.5f);
        public static float MaxStageRadius => Mathf.Max(0.5f, SafeMaxRadius() - 1f);
    }

    // ==================== 备份并缩放 MissileBodyDef + MissilePartDef ====================
    public static class WarheadDefScaler
    {
        private class BodyOriginal
        {
            public Def def;
            public float baseRadius;
            public int baseDamage;
        }

        private class OriginalValues
        {
            public Def def;
            public float baseRadiusOffset;
            public int baseDamageOffset;
            public List<(object stage, float radius, int amount)> stages = new List<(object, float, int)>();
            public (object effect, int amount)? tungsten;
            public (object effect, int burst, float range, int max)? cluster;
        }

        private static readonly List<BodyOriginal> bodySnapshots = new List<BodyOriginal>();
        private static readonly List<OriginalValues> snapshots = new List<OriginalValues>();
        public static readonly Dictionary<object, string> EffectToDefName = new Dictionary<object, string>();
        private static bool captured;

        private static FieldInfo bodyRadField;
        private static FieldInfo bodyDmgField;
        private static FieldInfo bodyPayloadField;
        private static FieldInfo catField;
        private static FieldInfo radOffsetField;
        private static FieldInfo dmgOffsetField;
        private static FieldInfo warheadEffectField;
        private static FieldInfo configBodyField;
        private static FieldInfo configPartsField;

        public static readonly Dictionary<Type, FieldInfo> StageListFields = new Dictionary<Type, FieldInfo>();
        public static FieldInfo StageRadiusField;
        public static FieldInfo StageAmountField;
        public static FieldInfo StageDamageDefField;
        public static FieldInfo StagePostSpawnField;
        public static PropertyInfo CurrentSourcesProperty;
        public static MethodInfo ScaledRadiusMethod;

        [ThreadStatic]
        private static string activeStageWarheadDef;

        public static string ActiveStageWarheadDef
        {
            get => activeStageWarheadDef;
            set => activeStageWarheadDef = value;
        }

        public static void EnsureCaptured()
        {
            if (!captured) CaptureOriginals();
        }

        public static bool IsWarheadPart(Def def)
        {
            EnsureCaptured();
            if (def == null || catField == null) return false;
            return catField.GetValue(def)?.ToString() == "Warhead";
        }

        public static string FindWarheadDefFromSources()
        {
            try
            {
                EnsureCaptured();
                object listObj = CurrentSourcesProperty?.GetValue(null);
                if (listObj is IEnumerable en)
                {
                    foreach (object o in en)
                    {
                        if (o is Def d && IsWarheadPart(d)) return d.defName;
                    }
                }
            }
            catch
            {
            }
            return null;
        }

        public static bool ShouldIgnoreWalls(string fallbackWarheadDef = null)
        {
            FBXSettings s = FBExpandedMod.Settings;
            if (s == null) return false;
            if (s.globalIgnoreWalls) return true;

            string wd = FindWarheadDefFromSources();
            if (string.IsNullOrEmpty(wd)) wd = activeStageWarheadDef;
            if (string.IsNullOrEmpty(wd)) wd = fallbackWarheadDef;
            if (string.IsNullOrEmpty(wd)) return false;

            WarheadSettingEntry entry = s.warheadEntries?.FirstOrDefault(e => e != null && e.defName == wd);
            if (entry == null) entry = s.GetOrCreate(wd);
            return entry != null && entry.ignoreWalls;
        }

        public static bool IsClusterWarhead(Def def)
        {
            EnsureCaptured();
            if (def == null || warheadEffectField == null) return false;
            object eff = warheadEffectField.GetValue(def);
            return eff != null && eff.GetType().FullName == "Fortified.WarheadEffect_ClusterBomblets";
        }

        public static IList GetStages(object effect)
        {
            if (effect == null) return null;
            Type et = effect.GetType();
            if (!StageListFields.TryGetValue(et, out FieldInfo f))
            {
                f = AccessTools.Field(et, "stages");
                StageListFields[et] = f;
            }
            return f?.GetValue(effect) as IList;
        }

        public static float GetStageRadius(object stage)
        {
            return stage != null && StageRadiusField?.GetValue(stage) is float f ? f : 0f;
        }

        public static int GetStageAmount(object stage)
        {
            return stage != null && StageAmountField?.GetValue(stage) is int i ? i : 0;
        }

        public static DamageDef GetStageDamageDef(object stage)
        {
            return stage != null ? StageDamageDefField?.GetValue(stage) as DamageDef : null;
        }

        public static ThingDef GetStagePostSpawn(object stage)
        {
            return stage != null ? StagePostSpawnField?.GetValue(stage) as ThingDef : null;
        }

        public static void SetStagePostSpawn(object stage, ThingDef def)
        {
            if (stage != null && StagePostSpawnField != null) StagePostSpawnField.SetValue(stage, def);
        }

        public static float GetStageEffectiveRadius(object effect, object stage, float payloadCapacity)
        {
            float raw = GetStageRadius(stage);
            if (ScaledRadiusMethod != null && effect != null)
            {
                try
                {
                    object res = ScaledRadiusMethod.Invoke(null, new object[] { effect, raw, payloadCapacity });
                    if (res is float fr) return Mathf.Min(fr, FBXRadial.MaxStageRadius);
                }
                catch
                {
                }
            }

            float scale = 1f;
            if (effect != null)
            {
                FieldInfo refField = AccessTools.Field(effect.GetType(), "referenceCapacity");
                if (refField?.GetValue(effect) is float refCap && refCap > 0f)
                {
                    scale = Mathf.Max(0.25f, payloadCapacity / refCap);
                }
            }
            return Mathf.Clamp(raw * scale, 0.5f, FBXRadial.MaxStageRadius);
        }

        public static float GetEffectiveExplosionRadius(object config)
        {
            EnsureCaptured();
            float raw = 0.1f;
            float payload = 5f;
            object warheadEffect = null;
            try
            {
                object body = configBodyField?.GetValue(config);
                IEnumerable parts = configPartsField?.GetValue(config) as IEnumerable;
                if (body != null)
                {
                    if (bodyRadField?.GetValue(body) is float br) raw = br;
                    if (bodyPayloadField?.GetValue(body) is float pc) payload = pc;
                }
                if (parts != null)
                {
                    foreach (object p in parts)
                    {
                        if (p == null) continue;
                        if (radOffsetField?.GetValue(p) is float ro) raw += ro;
                        if (p is Def d && IsWarheadPart(d))
                        {
                            warheadEffect = warheadEffectField?.GetValue(p);
                        }
                    }
                }
            }
            catch
            {
            }

            float effective = Mathf.Max(0.1f, raw);
            if (warheadEffect != null)
            {
                IList stages = GetStages(warheadEffect);
                if (stages != null)
                {
                    foreach (object st in stages)
                    {
                        if (st == null) continue;
                        float sr = GetStageEffectiveRadius(warheadEffect, st, payload);
                        if (sr > effective) effective = sr;
                    }
                }
            }
            return Mathf.Min(effective, FBXRadial.MaxExplosionRadius);
        }

        public static int GetEffectiveDamageAmount(object config)
        {
            EnsureCaptured();
            float raw = 0f;
            object warheadEffect = null;
            try
            {
                object body = configBodyField?.GetValue(config);
                IEnumerable parts = configPartsField?.GetValue(config) as IEnumerable;
                if (body != null && bodyDmgField?.GetValue(body) is int bd) raw = bd;
                if (parts != null)
                {
                    foreach (object p in parts)
                    {
                        if (p == null) continue;
                        if (dmgOffsetField?.GetValue(p) is int dio) raw += dio;
                        if (p is Def d && IsWarheadPart(d))
                        {
                            warheadEffect = warheadEffectField?.GetValue(p);
                        }
                    }
                }
            }
            catch
            {
            }

            int total = Mathf.Max(1, Mathf.RoundToInt(raw));
            if (warheadEffect != null)
            {
                IList stages = GetStages(warheadEffect);
                if (stages != null)
                {
                    foreach (object st in stages)
                    {
                        if (st == null) continue;
                        int amt = GetStageAmount(st);
                        if (amt <= 0) amt = GetStageDamageDef(st)?.defaultDamage ?? 0;
                        if (amt > 0) total += amt;
                    }
                }
            }
            return total;
        }

        public static void CaptureOriginals()
        {
            if (captured) return;
            captured = true;

            Type bodyDefType = AccessTools.TypeByName("Fortified.MissileBodyDef");
            if (bodyDefType != null)
            {
                bodyRadField = AccessTools.Field(bodyDefType, "baseExplosionRadius");
                bodyDmgField = AccessTools.Field(bodyDefType, "baseDamageAmount");
                bodyPayloadField = AccessTools.Field(bodyDefType, "payloadCapacity");
                foreach (Def bdef in GenDefDatabase.GetAllDefsInDatabaseForDef(bodyDefType))
                {
                    float br = bodyRadField?.GetValue(bdef) is float f ? f : 0f;
                    int bd = bodyDmgField?.GetValue(bdef) is int a ? a : 0;
                    bodySnapshots.Add(new BodyOriginal { def = bdef, baseRadius = br, baseDamage = bd });
                }
            }

            Type partDefType = AccessTools.TypeByName("Fortified.MissilePartDef");
            if (partDefType == null) return;

            catField = AccessTools.Field(partDefType, "category");
            radOffsetField = AccessTools.Field(partDefType, "explosionRadiusOffset");
            dmgOffsetField = AccessTools.Field(partDefType, "damageAmountOffset");
            warheadEffectField = AccessTools.Field(partDefType, "warheadEffect");

            Type configType = AccessTools.TypeByName("Fortified.MissileConfig");
            if (configType != null)
            {
                configBodyField = AccessTools.Field(configType, "body");
                configPartsField = AccessTools.Field(configType, "parts");
            }

            Type compositeType = AccessTools.TypeByName("Fortified.CompositeExplosion");
            if (compositeType != null)
            {
                StageRadiusField = AccessTools.Field(compositeType, "radius");
                StageAmountField = AccessTools.Field(compositeType, "amount");
                StageDamageDefField = AccessTools.Field(compositeType, "damamgeDef");
                StagePostSpawnField = AccessTools.Field(compositeType, "postExplosionSpawnThingDef");
            }

            Type utilType = AccessTools.TypeByName("Fortified.StagedDetonationUtility");
            if (utilType != null) ScaledRadiusMethod = AccessTools.Method(utilType, "ScaledRadius");
            Type explosionType = AccessTools.TypeByName("Fortified.MissileExplosion");
            if (explosionType != null) CurrentSourcesProperty = AccessTools.Property(explosionType, "CurrentSources");

            foreach (Def def in GenDefDatabase.GetAllDefsInDatabaseForDef(partDefType))
            {
                if (catField?.GetValue(def)?.ToString() != "Warhead") continue;

                OriginalValues ov = new OriginalValues { def = def };
                if (radOffsetField != null && radOffsetField.GetValue(def) is float rf) ov.baseRadiusOffset = rf;
                if (dmgOffsetField != null && dmgOffsetField.GetValue(def) is int di) ov.baseDamageOffset = di;

                object eff = warheadEffectField?.GetValue(def);
                if (eff != null)
                {
                    EffectToDefName[eff] = def.defName;
                    Type et = eff.GetType();
                    FieldInfo stagesField = AccessTools.Field(et, "stages");
                    if (stagesField != null) StageListFields[et] = stagesField;
                    if (stagesField?.GetValue(eff) is IList list)
                    {
                        foreach (object st in list)
                        {
                            if (st == null) continue;
                            EffectToDefName[st] = def.defName;
                            FieldInfo sRad = AccessTools.Field(st.GetType(), "radius");
                            FieldInfo sAmt = AccessTools.Field(st.GetType(), "amount");
                            float sr = sRad?.GetValue(st) is float f ? f : 0f;
                            int sa = sAmt?.GetValue(st) is int a ? a : 0;
                            ov.stages.Add((st, sr, sa));
                        }
                    }
                    FieldInfo tDmg = AccessTools.Field(et, "damageAmount");
                    if (tDmg?.GetValue(eff) is int td) ov.tungsten = (eff, td);

                    FieldInfo cBurst = AccessTools.Field(et, "clusterBurstCount");
                    FieldInfo cRange = AccessTools.Field(et, "forceMissingRange");
                    FieldInfo cMax = AccessTools.Field(et, "maxCount");
                    if (cBurst?.GetValue(eff) is int cb && cRange?.GetValue(eff) is float cr && cMax?.GetValue(eff) is int cm)
                    {
                        ov.cluster = (eff, cb, cr, cm);
                    }
                }
                snapshots.Add(ov);
            }
        }

        public static void ApplyAll(bool log = false)
        {
            if (!captured) CaptureOriginals();
            FBXSettings s = FBExpandedMod.Settings;
            if (s == null) return;

            float maxRad = FBXRadial.MaxExplosionRadius;
            float maxStageRad = FBXRadial.MaxStageRadius;

            for (int i = 0; i < bodySnapshots.Count; i++)
            {
                BodyOriginal bv = bodySnapshots[i];
                if (bodyRadField != null && bv.baseRadius > 0f)
                {
                    bodyRadField.SetValue(bv.def, (float)Math.Round(Mathf.Clamp(bv.baseRadius * s.globalRadiusMult, 0.5f, maxRad), 2));
                }
                if (bodyDmgField != null && bv.baseDamage > 0)
                {
                    bodyDmgField.SetValue(bv.def, Mathf.Max(1, Mathf.RoundToInt(bv.baseDamage * s.globalDamageMult)));
                }
            }

            for (int i = 0; i < snapshots.Count; i++)
            {
                OriginalValues ov = snapshots[i];
                WarheadSettingEntry entry = s.GetOrCreate(ov.def.defName);
                float dmgMult = s.globalDamageMult * entry.damageMult;
                float radMult = s.globalRadiusMult * entry.radiusMult;

                if (radOffsetField != null && Mathf.Abs(ov.baseRadiusOffset) > 0.0001f)
                {
                    float scaledRadOffset = ov.baseRadiusOffset * radMult;
                    radOffsetField.SetValue(ov.def, (float)Math.Round(Mathf.Clamp(scaledRadOffset, -maxRad, maxRad), 2));
                }
                if (dmgOffsetField != null && ov.baseDamageOffset != 0)
                {
                    dmgOffsetField.SetValue(ov.def, Mathf.RoundToInt(ov.baseDamageOffset * dmgMult));
                }

                for (int k = 0; k < ov.stages.Count; k++)
                {
                    var st = ov.stages[k];
                    FieldInfo sRad = AccessTools.Field(st.stage.GetType(), "radius");
                    FieldInfo sAmt = AccessTools.Field(st.stage.GetType(), "amount");
                    if (sRad != null && st.radius > 0f)
                    {
                        sRad.SetValue(st.stage, (float)Math.Round(Mathf.Clamp(st.radius * radMult, 0.5f, maxStageRad), 2));
                    }
                    if (sAmt != null && st.amount > 0)
                    {
                        sAmt.SetValue(st.stage, Mathf.Max(1, Mathf.RoundToInt(st.amount * dmgMult)));
                    }
                }

                if (ov.tungsten.HasValue)
                {
                    AccessTools.Field(ov.tungsten.Value.effect.GetType(), "damageAmount")
                        ?.SetValue(ov.tungsten.Value.effect, Mathf.Max(1, Mathf.RoundToInt(ov.tungsten.Value.amount * dmgMult)));
                }

                if (ov.cluster.HasValue)
                {
                    Type ct = ov.cluster.Value.effect.GetType();
                    // 覆盖面积扩大时同步增加子弹药，并叠加全局/单弹头子弹药倍率。
                    float countMult = Mathf.Max(0.05f, Mathf.Max(dmgMult, radMult) * s.clusterCountMult * entry.clusterCountMult);
                    AccessTools.Field(ct, "forceMissingRange")?.SetValue(ov.cluster.Value.effect, Mathf.Clamp(ov.cluster.Value.range * radMult, 2f, 60f));
                    int newMax = Mathf.Clamp(Mathf.RoundToInt(ov.cluster.Value.max * countMult), 4, 360);
                    int newBurst = Mathf.Clamp(Mathf.RoundToInt(ov.cluster.Value.burst * countMult), 1, newMax);
                    AccessTools.Field(ct, "clusterBurstCount")?.SetValue(ov.cluster.Value.effect, newBurst);
                    AccessTools.Field(ct, "maxCount")?.SetValue(ov.cluster.Value.effect, newMax);
                }
            }

            if (log)
            {
                Log.Message($"[弹道扩展] 已保存并同步倍率：全局伤害={s.globalDamageMult:F2}x，全局半径={s.globalRadiusMult:F2}x（弹体={bodySnapshots.Count}，弹头={snapshots.Count}）。");
            }
        }
    }

    // ==================== 白磷：分散灼烧、淡毒烟、单部位黏附烧穿 ====================
    public class Projectile_WhitePhosphorus : Projectile_Explosive
    {
        protected override void Tick()
        {
            base.Tick();
            if (Map == null || Destroyed) return;
            if (Find.TickManager.TicksGame % 3 == 0)
            {
                Vector3 pos = DrawPos;
                FleckCreationData smoke = FleckMaker.GetDataStatic(pos, Map, FleckDefOf.Smoke, Rand.Range(0.7f, 1.2f));
                smoke.instanceColor = new Color(0.98f, 0.98f, 0.96f, 0.28f);
                smoke.velocitySpeed = Rand.Range(0.10f, 0.35f);
                smoke.velocityAngle = Rand.Range(0f, 360f);
                Map.flecks.CreateFleck(smoke);
                FleckMaker.ThrowMicroSparks(pos, Map);
            }
        }

        protected override void Explode()
        {
            // 白磷子弹药只燃烧、不爆炸：不调用 Projectile_Explosive.Explode，避免产生爆炸伤害和爆炸范围。
            IntVec3 pos = Position;
            Map map = Map;
            Destroy();
            if (map != null && pos.InBounds(map))
            {
                BioChemHelper.SpawnCloudInRadius(pos, map, 1.8f, "FBX_WP_Ember", 0.28f, logResult: false);
                BioChemHelper.SpawnCloudInRadius(pos, map, 2.2f, "FBX_WP_SmokeCloud", 0.25f, logResult: false);
                FireUtility.TryStartFireIn(pos, map, Rand.Range(0.12f, 0.25f), launcher);

                foreach (IntVec3 c in GenRadial.RadialCellsAround(pos, 2.2f, true))
                {
                    if (c.InBounds(map))
                    {
                        BioChemHelper.ApplyWPBurnToPawnsAt(c, map, 0.35f);
                    }
                }
            }
        }
    }

    public class Thing_WPEmber : Thing
    {
        private int ageTicks;
        private int maxTicks = 1800;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref ageTicks, "ageTicks", 0);
            Scribe_Values.Look(ref maxTicks, "maxTicks", 1800);
        }

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
            if (!respawningAfterLoad) maxTicks = Rand.Range(1500, 2600);
        }

        protected override void Tick()
        {
            base.Tick();
            if (Map == null) return;
            ageTicks++;
            if (Map.weatherManager.RainRate > 0.2f && Rand.Chance(0.005f)) ageTicks += 5;
            if (ageTicks >= maxTicks) { Destroy(); return; }

            if (ageTicks % 30 == 0)
            {
                Vector3 p = Position.ToVector3Shifted();
                FleckMaker.ThrowMicroSparks(p, Map);
                FleckCreationData faintSmoke = FleckMaker.GetDataStatic(p, Map, FleckDefOf.Smoke, Rand.Range(0.7f, 1.1f));
                faintSmoke.instanceColor = new Color(0.98f, 0.96f, 0.90f, 0.14f);
                faintSmoke.velocitySpeed = 0.18f;
                faintSmoke.velocityAngle = Rand.Range(0f, 360f);
                Map.flecks.CreateFleck(faintSmoke);
            }

            if (ageTicks % 75 == 0)
            {
                FireUtility.TryStartFireIn(Position, Map, Rand.Range(0.18f, 0.35f), this);
                BioChemHelper.ApplyWPBurnToPawnsAt(Position, Map, 0.18f);

                List<Thing> things = Position.GetThingList(Map);
                for (int i = things.Count - 1; i >= 0; i--)
                {
                    if (things[i] is Building b && b.def.useHitPoints && b.def.destroyable)
                    {
                        float wpMult = FBExpandedMod.Settings?.wpBuildingDamageMult ?? 2.5f;
                        b.TakeDamage(new DamageInfo(DamageDefOf.Burn, 4f * Mathf.Max(0.1f, wpMult), 0.5f, -1f, this));
                    }
                }
            }
        }
    }

    public class Thing_WPSmokeCloud : Thing
    {
        private int ageTicks;
        private int maxTicks = 2200;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref ageTicks, "ageTicks", 0);
            Scribe_Values.Look(ref maxTicks, "maxTicks", 2200);
        }

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
            if (!respawningAfterLoad)
            {
                float mult = FBExpandedMod.Settings?.gasDurationMult ?? 1.0f;
                maxTicks = Mathf.RoundToInt(Rand.Range(1800, 3000) * mult);
            }
        }

        protected override void Tick()
        {
            base.Tick();
            if (Map == null) return;
            ageTicks++;
            if (ageTicks >= maxTicks) { Destroy(); return; }

            if (ageTicks % 55 == 0)
            {
                float fade = Mathf.Clamp01(1f - (float)ageTicks / maxTicks);
                FleckCreationData smoke = FleckMaker.GetDataStatic(Position.ToVector3Shifted(), Map, FleckDefOf.Smoke, Rand.Range(1.2f, 1.8f));
                smoke.instanceColor = new Color(0.95f, 0.96f, 0.90f, 0.06f + 0.09f * fade);
                smoke.velocitySpeed = Rand.Range(0.04f, 0.14f);
                smoke.velocityAngle = Rand.Range(0f, 360f);
                Map.flecks.CreateFleck(smoke);
            }

            if (ageTicks % 85 == 0)
            {
                float leth = FBExpandedMod.Settings?.gasLethalityMult ?? 1.0f;
                BioChemHelper.ApplyHediffToPawnsAt(Position, Map, "FBX_Hediff_WP_Poisoning", 0.06f * leth, ignoreProtection: false);
            }
        }
    }

    public class HediffCompProperties_WhitePhosphorus : HediffCompProperties
    {
        public HediffCompProperties_WhitePhosphorus() { compClass = typeof(HediffComp_WhitePhosphorus); }
    }

    public class HediffComp_WhitePhosphorus : HediffComp
    {
        public override void CompPostTick(ref float severityAdjustment)
        {
            base.CompPostTick(ref severityAdjustment);
            if (Pawn?.Map == null || Pawn.Dead) return;
            if (parent.Part != null && Pawn.health.hediffSet.PartIsMissing(parent.Part))
            {
                Pawn.health.RemoveHediff(parent);
                return;
            }

            if (Pawn.IsHashIntervalTick(75))
            {
                float dmg = 2.5f + parent.Severity * 4.5f;
                Pawn.TakeDamage(new DamageInfo(DamageDefOf.Burn, dmg, 0.6f, -1f, null, parent.Part));
                FleckMaker.ThrowMicroSparks(Pawn.DrawPos, Pawn.Map);
            }
        }
    }

    // ==================== 军用毒气云团 ====================
    public class Thing_ChemGasCloud : Thing
    {
        private int ageTicks;
        private int maxTicks = 2800;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref ageTicks, "ageTicks", 0);
            Scribe_Values.Look(ref maxTicks, "maxTicks", 2800);
        }

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
            if (!respawningAfterLoad)
            {
                float mult = FBExpandedMod.Settings?.gasDurationMult ?? 1.0f;
                maxTicks = Mathf.RoundToInt(Rand.Range(2400, 4200) * mult);
            }
        }

        protected override void Tick()
        {
            base.Tick();
            if (Map == null) return;
            ageTicks++;

            bool outdoors = Position.GetRoom(Map)?.PsychologicallyOutdoors ?? true;
            if (outdoors && ageTicks % 20 == 0)
            {
                // 缩短寿命而不是跳 ageTicks，避免 20 的倍数的加成把 60 的倍数的中毒 tick 跳过。
                maxTicks -= Map.weatherManager.RainRate > 0.2f ? 3 : 1;
            }
            if (ageTicks >= maxTicks) { Destroy(); return; }

            if (ageTicks % 22 == 0)
            {
                float fade = Mathf.Clamp01(1f - (float)ageTicks / maxTicks);
                FleckCreationData gas = FleckMaker.GetDataStatic(Position.ToVector3Shifted(), Map, FleckDefOf.Smoke, Rand.Range(1.8f, 2.8f));
                gas.instanceColor = new Color(0.68f, 0.88f, 0.18f, 0.35f + 0.48f * fade);
                gas.velocitySpeed = Rand.Range(0.05f, 0.20f);
                gas.velocityAngle = Rand.Range(0f, 360f);
                Map.flecks.CreateFleck(gas);
            }

            if (ageTicks % 600 == 0)
            {
                float leth = FBExpandedMod.Settings?.gasLethalityMult ?? 1.0f;
                BioChemHelper.ApplyHediffToPawnsAt(Position, Map, "FBX_Hediff_MilitaryGas", 0.06f * leth, ignoreProtection: false);
            }
        }
    }

    public class HediffCompProperties_ChemGas : HediffCompProperties
    {
        public float initialSeverity = 0.12f;
        public float severeSeverity = 0.72f;
        public int onsetTicks = 7500;
        public float fatalChance = 0.10f;
        public int fatalExtraTicks = 12500;
        public float recoveryPerDay = 0.35f;

        public HediffCompProperties_ChemGas() { compClass = typeof(HediffComp_ChemGas); }
    }

    // 军用毒气：发病后约 3 游戏小时内推进到危重，约 10% 病例继续恶化并可能死亡，其余逐步恢复。
    public class HediffComp_ChemGas : HediffComp_SeverityModifierBase
    {
        private bool rolled;
        private bool fatal;
        private bool peaked;

        public HediffCompProperties_ChemGas Props => (HediffCompProperties_ChemGas)props;

        public override void CompExposeData()
        {
            base.CompExposeData();
            Scribe_Values.Look(ref rolled, "rolled", false);
            Scribe_Values.Look(ref fatal, "fatal", false);
            Scribe_Values.Look(ref peaked, "peaked", false);
        }

        public override void CompPostPostAdd(DamageInfo? dinfo)
        {
            base.CompPostPostAdd(dinfo);
            RollFatal();
        }

        private void RollFatal()
        {
            if (rolled) return;
            rolled = true;
            fatal = Rand.Chance(Mathf.Clamp01(Props.fatalChance));
        }

        public override void CompPostTickInterval(ref float severityAdjustment, int delta)
        {
            if (Pawn != null && !Pawn.Dead && !fatal && parent.Severity >= Props.severeSeverity)
            {
                peaked = true;
            }
            base.CompPostTickInterval(ref severityAdjustment, delta);
        }

        public override float SeverityChangePerDay()
        {
            if (!rolled) RollFatal();
            float mult = Mathf.Max(0.1f, FBExpandedMod.Settings?.gasLethalityMult ?? 1f);
            float lethal = parent.def.lethalSeverity > 0f ? parent.def.lethalSeverity : 1f;
            float onsetDays = Mathf.Max(0.02f, Props.onsetTicks / 60000f);
            float onsetRate = Mathf.Max(0.05f, (Props.severeSeverity - Props.initialSeverity) / onsetDays) * mult;

            if (fatal)
            {
                if (parent.Severity >= lethal) return 0f;
                if (parent.Severity < Props.severeSeverity) return onsetRate;
                float extraDays = Mathf.Max(0.02f, Props.fatalExtraTicks / 60000f);
                return Mathf.Max(0.05f, (lethal - Props.severeSeverity) / extraDays * mult);
            }

            if (peaked || parent.Severity >= Props.severeSeverity)
            {
                peaked = true;
                return -Mathf.Max(0.01f, Props.recoveryPerDay);
            }
            return onsetRate;
        }
    }

    // ==================== 炭疽气溶胶 / 炭疽感染与器官衰竭 ====================
    public class Thing_BioAerosolCloud : Thing
    {
        private int ageTicks;
        private int maxTicks = 60000;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref ageTicks, "ageTicks", 0);
            Scribe_Values.Look(ref maxTicks, "maxTicks", 60000);
        }

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
            if (!respawningAfterLoad)
            {
                float mult = FBExpandedMod.Settings?.gasDurationMult ?? 1.0f;
                maxTicks = Mathf.Max(1000, Mathf.RoundToInt(60000f * mult));
            }
        }

        protected override void Tick()
        {
            base.Tick();
            if (Map == null) return;
            ageTicks++;
            if (ageTicks >= maxTicks) { Destroy(); return; }

            if (ageTicks % 600 == 0)
            {
                // 几乎不可见的气溶胶痕迹（无色、极低透明度）。
                FleckCreationData mist = FleckMaker.GetDataStatic(Position.ToVector3Shifted(), Map, FleckDefOf.Smoke, Rand.Range(1.2f, 1.6f));
                mist.instanceColor = new Color(1f, 1f, 1f, 0.012f);
                mist.velocitySpeed = Rand.Range(0.02f, 0.08f);
                mist.velocityAngle = Rand.Range(0f, 360f);
                Map.flecks.CreateFleck(mist);
            }

            if (ageTicks % 300 == 0)
            {
                MapComponent_AnthraxContamination comp = MapComponent_AnthraxContamination.Get(Map);
                if (comp != null)
                {
                    List<Thing> cellThings = Position.GetThingList(Map);
                    for (int i = 0; i < cellThings.Count; i++)
                    {
                        Thing t = cellThings[i];
                        if (t == null || t.Destroyed) continue;
                        if ((t is Corpse || t.def.category == ThingCategory.Item) && Rand.Chance(0.35f))
                        {
                            comp.Contaminate(t);
                        }
                    }
                }
            }

            if (ageTicks % 75 == 0)
            {
                List<Thing> things = Position.GetThingList(Map);
                for (int i = 0; i < things.Count; i++)
                {
                    if (things[i] is Pawn p && !p.Dead && !p.RaceProps.IsMechanoid)
                    {
                        float resist = BioChemHelper.GetGasProtection(p);
                        if (resist >= 0.99f) continue;
                        if (!BioChemHelper.HasAnthrax(p) && Rand.Chance(0.55f * (1f - resist)))
                        {
                            BioChemHelper.TryInfectAnthrax(p);
                        }
                        if (BioChemHelper.HasAnthrax(p))
                        {
                            // 在气溶胶内停留越久，摄入的芽孢越多，严重度叠加越快。
                            BioChemHelper.AddAnthraxExposure(p, 0.003f * (1f - resist));
                        }
                    }
                }
            }
        }
    }

    public class Hediff_Anthrax : HediffWithComps
    {
        public override bool Visible => true;

        public override string LabelBase => "FBX_Anthrax_Name".Translate();

        public override string LabelInBrackets
        {
            get
            {
                string stage = Severity < 0.55f ? "FBX_Anthrax_Stage_Onset".Translate()
                    : Severity < 0.85f ? "FBX_Anthrax_Stage_Septic".Translate()
                    : "FBX_Anthrax_Stage_Failure".Translate();
                int progress = Mathf.RoundToInt(Mathf.Clamp01(Severity) * 100f);
                string text = stage + " " + progress + "%";
                string extra = base.LabelInBrackets;
                if (!string.IsNullOrEmpty(extra)) text += ", " + extra;
                return text;
            }
        }

        public override string TipStringExtra
        {
            get
            {
                string baseTip = base.TipStringExtra;
                if (pawn == null || pawn.Dead || pawn.health == null) return baseTip;

                StringBuilder sb = new StringBuilder();
                if (!string.IsNullOrEmpty(baseTip)) sb.AppendLine(baseTip.TrimEnd());
                int progress = Mathf.RoundToInt(Mathf.Clamp01(Severity) * 100f);
                sb.AppendLine("FBX_Anthrax_TipProgress".Translate(progress).ToString());

                float immunity = pawn.health.immunity != null ? pawn.health.immunity.GetImmunity(def) : 0f;
                float immunityPerDay = 0f;
                if (pawn.health.immunity != null)
                {
                    ImmunityRecord rec = pawn.health.immunity.GetImmunityRecord(def);
                    if (rec != null)
                    {
                        try { immunityPerDay = rec.ImmunityChangePerTick(pawn, true, this) * 60000f; }
                        catch { immunityPerDay = 0f; }
                    }
                }
                if (immunity >= 0.999f)
                {
                    sb.AppendLine("FBX_Anthrax_TipImmune".Translate().ToString());
                }
                else if (immunityPerDay > 0.001f)
                {
                    float daysToImmune = Mathf.Max(0f, (1f - immunity) / immunityPerDay);
                    sb.AppendLine("FBX_Anthrax_TipImmunityDays".Translate(Mathf.RoundToInt(immunity * 100f), daysToImmune.ToString("0.0")).ToString());
                }
                else
                {
                    sb.AppendLine("FBX_Anthrax_TipImmunity".Translate(Mathf.RoundToInt(immunity * 100f)).ToString());
                }

                float failureSeverity = 0.90f;
                if (comps != null)
                {
                    for (int i = 0; i < comps.Count; i++)
                    {
                        if (comps[i] is HediffComp_Anthrax anthraxComp && anthraxComp.Props != null)
                        {
                            failureSeverity = anthraxComp.Props.organFailureSeverity;
                            break;
                        }
                    }
                }

                if (immunity < 0.999f)
                {
                    float netPerDay = 0f;
                    if (comps != null)
                    {
                        for (int i = 0; i < comps.Count; i++)
                        {
                            if (comps[i] is HediffComp_SeverityModifierBase sevComp)
                            {
                                try { netPerDay += sevComp.SeverityChangePerDay(); }
                                catch { }
                            }
                        }
                    }
                    if (netPerDay > 0.001f)
                    {
                        float daysToDeath = Severity >= failureSeverity ? 0f : Mathf.Max(0f, (failureSeverity - Severity) / netPerDay);
                        sb.AppendLine("FBX_Anthrax_TipDeathDays".Translate(daysToDeath.ToString("0.0")).ToString());
                    }
                    else
                    {
                        sb.AppendLine("FBX_Anthrax_TipNotProgressing".Translate().ToString());
                    }
                }
                return sb.ToString().TrimEnd();
            }
        }
    }

    public class Hediff_AnthraxIncubation : HediffWithComps
    {
        public override bool Visible => true;
        public override string LabelBase => "FBX_Anthrax_Unknown".Translate();
        public override string LabelInBrackets => null;
    }

    public class HediffCompProperties_AnthraxIncubation : HediffCompProperties
    {
        public float onsetSeverity = 0.25f;
        public HediffCompProperties_AnthraxIncubation() { compClass = typeof(HediffComp_AnthraxIncubation); }
    }

    // 潜伏期只保留“未知状态”；达到发病阈值后才真正添加炭疽，避免健康面板/其他界面提前显示炭疽。
    public class HediffComp_AnthraxIncubation : HediffComp
    {
        public HediffCompProperties_AnthraxIncubation Props => (HediffCompProperties_AnthraxIncubation)props;

        public override void CompPostTick(ref float severityAdjustment)
        {
            base.CompPostTick(ref severityAdjustment);
            Pawn pawn = Pawn;
            if (pawn == null || pawn.Dead || pawn.RaceProps.IsMechanoid || pawn.Map == null) return;
            if (parent.Severity < Props.onsetSeverity) return;
            HediffDef anthrax = DefDatabase<HediffDef>.GetNamedSilentFail("FBX_Hediff_Anthrax");
            if (anthrax == null) return;
            float onset = Mathf.Max(0.25f, Props.onsetSeverity);
            if (pawn.health.hediffSet.HasHediff(anthrax))
            {
                pawn.health.RemoveHediff(parent);
                return;
            }
            Hediff existing = pawn.health.hediffSet.GetFirstHediffOfDef(parent.def);
            if (existing != null) pawn.health.RemoveHediff(existing);
            Hediff h = pawn.health.AddHediff(anthrax);
            if (h != null) h.Severity = onset;
            if (Prefs.DevMode) Log.Message($"[弹道扩展] 炭疽潜伏期结束，进入发病期：{pawn.LabelShort}。");
        }
    }

    public class HediffCompProperties_Anthrax : HediffCompProperties
    {
        public float organDamageStartSeverity = 0.35f;
        public int organDamageIntervalTicks = 6000;
        public float organDamageMin = 1.0f;
        public float organDamageMax = 2.5f;
        public float organFailureSeverity = 0.90f;

        public HediffCompProperties_Anthrax() { compClass = typeof(HediffComp_Anthrax); }
    }

    public class HediffComp_Anthrax : HediffComp
    {
        private static readonly string[] OrganDefNames = { "Heart", "Lung", "Kidney", "Liver", "Stomach", "Brain" };
        private int organTickCounter;

        public HediffCompProperties_Anthrax Props => (HediffCompProperties_Anthrax)props;

        public override void CompExposeData()
        {
            base.CompExposeData();
            Scribe_Values.Look(ref organTickCounter, "organTickCounter", 0);
        }

        public override void CompPostTick(ref float severityAdjustment)
        {
            base.CompPostTick(ref severityAdjustment);
            Pawn pawn = Pawn;
            if (pawn == null || pawn.Dead || pawn.RaceProps.IsMechanoid || pawn.Map == null) return;

            // 兼容旧存档：旧的潜伏期会同时挂隐藏的炭疽与“未知状态”；只保留未知状态，避免健康面板提前显示炭疽。
            if (parent.Severity < 0.25f)
            {
                HediffDef oldIncDef = DefDatabase<HediffDef>.GetNamedSilentFail("FBX_Hediff_AnthraxIncubation");
                Hediff oldInc = oldIncDef != null ? pawn.health.hediffSet.GetFirstHediffOfDef(oldIncDef) : null;
                if (oldInc != null)
                {
                    if (parent.Severity > oldInc.Severity) oldInc.Severity = parent.Severity;
                    pawn.health.RemoveHediff(parent);
                    return;
                }
            }

            if (parent.Severity >= Props.organFailureSeverity)
            {
                TriggerOrganFailure(pawn);
                return;
            }
            if (parent.Severity < Props.organDamageStartSeverity)
            {
                organTickCounter = 0;
                return;
            }

            organTickCounter++;
            if (organTickCounter < Mathf.Max(60, Props.organDamageIntervalTicks)) return;
            organTickCounter = 0;

            List<BodyPartRecord> organs = pawn.health.hediffSet
                .GetNotMissingParts(BodyPartHeight.Undefined, BodyPartDepth.Inside)
                .Where(part => part?.def != null && OrganDefNames.Contains(part.def.defName))
                .ToList();
            if (organs.Count == 0) return;

            BodyPartRecord organ = organs[Rand.Range(0, organs.Count)];
            float progress = Mathf.InverseLerp(Props.organDamageStartSeverity, 1f, parent.Severity);
            float damage = Rand.Range(Props.organDamageMin, Props.organDamageMax) * Mathf.Lerp(0.85f, 1.5f, progress);
            pawn.TakeDamage(new DamageInfo(DamageDefOf.Blunt, damage, 999f, -1f, pawn, organ));
            if (Prefs.DevMode) Log.Message($"[弹道扩展] 炭疽器官损伤：{pawn.LabelShort} {organ.def.defName} -{damage:F1}（严重度 {parent.Severity:F2}）。");

            if (!pawn.Dead && parent.Severity >= Props.organFailureSeverity) TriggerOrganFailure(pawn);
        }

        private static void TriggerOrganFailure(Pawn pawn)
        {
            if (pawn == null || pawn.Dead) return;
            HediffDef ofDef = DefDatabase<HediffDef>.GetNamedSilentFail("FBX_Hediff_OrganFailure");
            if (ofDef == null) return;
            if (pawn.health.hediffSet.HasHediff(ofDef)) return;
            Hediff h = pawn.health.AddHediff(ofDef);
            if (h != null)
            {
                h.Severity = h.def.lethalSeverity > 0f ? h.def.lethalSeverity : 1f;
            }
        }
    }

    // ==================== 炭疽污染物：物品/尸体标签、接触传播、火焚清除 ====================
    public class MapComponent_AnthraxContamination : MapComponent
    {
        private static readonly Dictionary<Map, MapComponent_AnthraxContamination> instances = new Dictionary<Map, MapComponent_AnthraxContamination>();
        private List<Thing> contaminated = new List<Thing>();

        public MapComponent_AnthraxContamination(Map map) : base(map)
        {
            if (map != null) instances[map] = this;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref contaminated, "contaminated", LookMode.Reference);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (contaminated == null) contaminated = new List<Thing>();
                contaminated.RemoveAll(t => t == null || t.Destroyed);
                if (map != null) instances[map] = this;
            }
        }

        public static MapComponent_AnthraxContamination Get(Map map)
        {
            if (map == null) return null;
            if (instances.TryGetValue(map, out MapComponent_AnthraxContamination comp) && comp != null) return comp;
            comp = map.GetComponent<MapComponent_AnthraxContamination>();
            if (comp != null) instances[map] = comp;
            return comp;
        }

        private static bool ContaminationEnabled
        {
            get { return FBExpandedMod.Settings?.anthraxContaminationEnabled ?? true; }
        }

        public bool IsContaminated(Thing t)
        {
            return t != null && !t.Destroyed && contaminated.Contains(t);
        }

        public void ClearContamination()
        {
            if (contaminated.Count > 0)
            {
                contaminated.Clear();
            }
        }

        public bool Contaminate(Thing t)
        {
            if (!ContaminationEnabled) return false;
            if (t == null || t.Destroyed) return false;
            if (t is Pawn) return false;
            if (!(t is Corpse) && (t.def == null || t.def.category != ThingCategory.Item)) return false;
            if (contaminated.Contains(t)) return false;
            contaminated.Add(t);
            if (Prefs.DevMode) Log.Message($"[弹道扩展] 已标记炭疽污染：{t.LabelShort} ({t.ThingID})。");
            return true;
        }

        public void Decontaminate(Thing t)
        {
            if (t == null) return;
            if (contaminated.Remove(t))
            {
                if (Prefs.DevMode) Log.Message($"[弹道扩展] 炭疽污染已清除：{t.LabelShort} ({t.ThingID})。");
            }
        }

        public void DecontaminateInRadius(IntVec3 center, float radius)
        {
            if (contaminated == null || contaminated.Count == 0 || map == null || !center.IsValid) return;
            float r2 = radius * radius;
            for (int i = contaminated.Count - 1; i >= 0; i--)
            {
                Thing t = contaminated[i];
                if (t == null || t.Destroyed)
                {
                    contaminated.RemoveAt(i);
                    continue;
                }
                if (t.MapHeld != map) continue;
                IntVec3 pos = t.Spawned ? t.Position : t.PositionHeld;
                if (pos.DistanceToSquared(center) <= r2)
                {
                    contaminated.RemoveAt(i);
                    if (Prefs.DevMode) Log.Message($"[弹道扩展] 消毒弹道清除炭疽污染：{t.LabelShort} ({t.ThingID})。");
                }
            }
        }

        public int ContaminatePawnGear(Pawn pawn)
        {
            if (pawn == null || !ContaminationEnabled) return 0;
            int count = 0;
            if (pawn.equipment != null)
            {
                List<ThingWithComps> eqs = pawn.equipment.AllEquipmentListForReading;
                for (int i = 0; i < eqs.Count; i++)
                {
                    if (Contaminate(eqs[i])) count++;
                }
            }
            if (pawn.apparel != null)
            {
                List<Apparel> worn = pawn.apparel.WornApparel;
                for (int i = 0; i < worn.Count; i++)
                {
                    if (Contaminate(worn[i])) count++;
                }
            }
            if (pawn.inventory?.innerContainer != null)
            {
                for (int i = 0; i < pawn.inventory.innerContainer.Count; i++)
                {
                    if (Contaminate(pawn.inventory.innerContainer[i])) count++;
                }
            }
            Thing carried = pawn.carryTracker?.CarriedThing;
            if (carried != null && Contaminate(carried)) count++;
            return count;
        }

        public void EnsureCorpseContaminated(Corpse corpse)
        {
            if (corpse == null || corpse.Destroyed || !ContaminationEnabled) return;
            Pawn inner = corpse.InnerPawn;
            if (inner == null || !BioChemHelper.IsAnthraxInfected(inner)) return;
            Contaminate(corpse);
        }

        public override void MapComponentTick()
        {
            base.MapComponentTick();
            if (!ContaminationEnabled)
            {
                if (contaminated.Count > 0) contaminated.Clear();
                return;
            }
            int ticks = Find.TickManager?.TicksGame ?? 0;
            if (ticks % 120 != 0) return;

            for (int i = contaminated.Count - 1; i >= 0; i--)
            {
                Thing t = contaminated[i];
                if (t == null || t.Destroyed)
                {
                    contaminated.RemoveAt(i);
                    continue;
                }
                if (t.Spawned && (t.IsBurning() || CellHasFire(t)))
                {
                    Decontaminate(t);
                }
            }

            IReadOnlyList<Pawn> pawns = map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn p = pawns[i];
                if (p == null || p.Dead || p.RaceProps.IsMechanoid) continue;

                Thing carried = p.carryTracker?.CarriedThing;
                if (carried is Corpse carriedCorpse) EnsureCorpseContaminated(carriedCorpse);
                if (carried != null && IsContaminated(carried)) ExposePawn(p, carried);

                if (p.inventory?.innerContainer != null)
                {
                    for (int k = 0; k < p.inventory.innerContainer.Count; k++)
                    {
                        Thing inv = p.inventory.innerContainer[k];
                        if (IsContaminated(inv))
                        {
                            ExposePawn(p, inv);
                            break;
                        }
                    }
                }
            }

            if (ticks % 600 == 0)
            {
                List<Thing> all = map.listerThings.ThingsInGroup(ThingRequestGroup.Corpse);
                for (int i = all.Count - 1; i >= 0; i--)
                {
                    if (!(all[i] is Corpse corpse)) continue;
                    Pawn inner = corpse.InnerPawn;
                    if (inner == null || corpse.Destroyed) continue;
                    if (BioChemHelper.IsAnthraxInfected(inner))
                    {
                        EnsureCorpseContaminated(corpse);
                    }
                }
            }
        }

        private static bool CellHasFire(Thing t)
        {
            if (!t.Spawned) return false;
            List<Thing> things = t.Position.GetThingList(t.Map);
            for (int i = 0; i < things.Count; i++)
            {
                if (things[i] is Fire) return true;
            }
            return false;
        }

        public void ExposePawn(Pawn p, Thing source)
        {
            if (!ContaminationEnabled) return;
            if (p == null || p.Dead || p.RaceProps.IsMechanoid || p.health?.hediffSet == null) return;
            if (BioChemHelper.IsAnthraxInfected(p)) return;

            float resist = BioChemHelper.GetGasProtection(p);
            if (resist >= 0.99f) return;
            // 搬运感染尸体几乎必然暴露；普通污染物品也大幅提高接触感染概率。
            float baseChance = source is Corpse ? 1f : 0.9f;
            if (!Rand.Chance(Mathf.Clamp01(baseChance * (1f - resist)))) return;

            BioChemHelper.TryInfectAnthrax(p);
            if (!p.Dead)
            {
                Messages.Message(
                    "FBX_Anthrax_Contact".Translate(p.LabelShort, source?.LabelShort ?? "FBX_Anthrax_UnknownSource".Translate()).ToString(),
                    MessageTypeDefOf.ThreatSmall, false);
            }
        }
    }

    public static class BioChemHelper
    {
        private static StatDef toxicEnvStat;

        public static void SpawnCloudInRadius(IntVec3 center, Map map, float radius, string thingDefName, float chance, bool logResult = true)
        {
            if (map == null || !center.InBounds(map)) return;
            ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(thingDefName);
            if (def == null)
            {
                Log.Warning($"[弹道扩展] 未找到云团 ThingDef：{thingDefName}");
                return;
            }

            float safeRad = Mathf.Clamp(radius, 1f, FBXRadial.MaxExplosionRadius);
            int spawned = 0;
            foreach (IntVec3 c in GenRadial.RadialCellsAround(center, safeRad, true))
            {
                if (!c.InBounds(map) || !Rand.Chance(chance)) continue;
                if (c.GetFirstThing(map, def) != null) continue;
                GenSpawn.Spawn(ThingMaker.MakeThing(def), c, map);
                spawned++;
            }
            if (logResult)
            {
                Log.Message($"[弹道扩展] 已在 {center} 生成 {thingDefName} x{spawned}（半径 {safeRad:F1}）。");
            }
        }

        public static float GetGasProtection(Pawn p)
        {
            if (p == null) return 0f;
            if (toxicEnvStat == null) toxicEnvStat = DefDatabase<StatDef>.GetNamedSilentFail("ToxicEnvironmentResistance");
            float val = toxicEnvStat != null ? p.GetStatValue(toxicEnvStat) : 0f;
            return Mathf.Clamp01(val);
        }

        public static void ApplyWPBurnToPawnsAt(IntVec3 cell, Map map, float addSeverity)
        {
            HediffDef wpDef = DefDatabase<HediffDef>.GetNamedSilentFail("FBX_Hediff_WhitePhosphorusBurn");
            if (wpDef == null) return;

            List<Thing> things = cell.GetThingList(map);
            for (int i = 0; i < things.Count; i++)
            {
                if (things[i] is not Pawn p || p.Dead || p.health?.hediffSet == null) continue;
                Hediff existing = p.health.hediffSet.GetFirstHediffOfDef(wpDef);
                if (existing != null)
                {
                    existing.Severity = Mathf.Min(1.0f, existing.Severity + addSeverity);
                }
                else
                {
                    BodyPartRecord part = p.health.hediffSet
                        .GetNotMissingParts(BodyPartHeight.Undefined, BodyPartDepth.Outside)
                        .RandomElementWithFallback(null);
                    Hediff h = p.health.AddHediff(wpDef, part);
                    if (h != null) h.Severity = Mathf.Max(0.20f, addSeverity);
                }
            }
        }

        public static void ApplyHediffToPawnsAt(IntVec3 cell, Map map, string hediffDefName, float baseAdd, bool ignoreProtection)
        {
            HediffDef hd = DefDatabase<HediffDef>.GetNamedSilentFail(hediffDefName);
            if (hd == null) return;

            List<Thing> things = cell.GetThingList(map);
            for (int i = 0; i < things.Count; i++)
            {
                if (things[i] is not Pawn p || p.Dead || p.RaceProps.IsMechanoid || p.health?.hediffSet == null) continue;
                float resist = ignoreProtection ? 0f : GetGasProtection(p);
                if (resist >= 0.99f) continue;

                float add = baseAdd * (1f - resist);
                Hediff h = p.health.hediffSet.GetFirstHediffOfDef(hd);
                if (h == null)
                {
                    h = p.health.AddHediff(hd);
                    h.Severity = Mathf.Max(0.05f, add);
                }
                else
                {
                    h.Severity = Mathf.Min(1.0f, h.Severity + add);
                }
            }
        }

        public static bool HasAnthrax(Pawn p)
        {
            if (p?.health?.hediffSet == null) return false;
            HediffDef anthrax = DefDatabase<HediffDef>.GetNamedSilentFail("FBX_Hediff_Anthrax");
            if (anthrax != null && p.health.hediffSet.HasHediff(anthrax)) return true;
            HediffDef inc = DefDatabase<HediffDef>.GetNamedSilentFail("FBX_Hediff_AnthraxIncubation");
            return inc != null && p.health.hediffSet.HasHediff(inc);
        }

        public static bool IsAnthraxInfected(Pawn p)
        {
            if (p?.health?.hediffSet == null) return false;
            HediffDef anthrax = DefDatabase<HediffDef>.GetNamedSilentFail("FBX_Hediff_Anthrax");
            if (anthrax != null && p.health.hediffSet.HasHediff(anthrax)) return true;
            HediffDef inc = DefDatabase<HediffDef>.GetNamedSilentFail("FBX_Hediff_AnthraxIncubation");
            if (inc != null && p.health.hediffSet.HasHediff(inc)) return true;
            HediffDef of = DefDatabase<HediffDef>.GetNamedSilentFail("FBX_Hediff_OrganFailure");
            return of != null && p.health.hediffSet.HasHediff(of);
        }

        public static void TryInfectAnthrax(Pawn p)
        {
            if (p?.health?.hediffSet == null || p.Dead || p.RaceProps.IsMechanoid) return;
            HediffDef anthrax = DefDatabase<HediffDef>.GetNamedSilentFail("FBX_Hediff_Anthrax");
            HediffDef incubation = DefDatabase<HediffDef>.GetNamedSilentFail("FBX_Hediff_AnthraxIncubation");
            if (anthrax == null || incubation == null) return;
            if (p.health.hediffSet.HasHediff(anthrax) || p.health.hediffSet.HasHediff(incubation)) return;
            Hediff inc = p.health.AddHediff(incubation);
            if (inc != null) inc.Severity = 0.05f;
            // 仅在感染发生当下污染其现有装备；之后新刷出的装备不会自动被污染。
            MapComponent_AnthraxContamination.Get(p.MapHeld)?.ContaminatePawnGear(p);
        }

        public static void AddAnthraxExposure(Pawn p, float addSeverity)
        {
            if (p?.health?.hediffSet == null || p.Dead || p.RaceProps.IsMechanoid || addSeverity <= 0f) return;
            HediffDef anthrax = DefDatabase<HediffDef>.GetNamedSilentFail("FBX_Hediff_Anthrax");
            HediffDef incubation = DefDatabase<HediffDef>.GetNamedSilentFail("FBX_Hediff_AnthraxIncubation");
            if (anthrax == null || incubation == null) return;
            Hediff h = p.health.hediffSet.GetFirstHediffOfDef(anthrax);
            if (h != null)
            {
                h.Severity = Mathf.Min(1.0f, h.Severity + addSeverity);
                return;
            }
            Hediff inc = p.health.hediffSet.GetFirstHediffOfDef(incubation);
            if (inc == null)
            {
                TryInfectAnthrax(p);
                inc = p.health.hediffSet.GetFirstHediffOfDef(incubation);
            }
            if (inc != null)
            {
                inc.Severity = Mathf.Min(1.0f, inc.Severity + addSeverity);
            }
        }

        public static void DecontaminateArea(IntVec3 center, Map map, float radius)
        {
            if (map == null || !center.IsValid || radius <= 0f) return;
            float safeRadius = Mathf.Min(radius, FBXRadial.MaxExplosionRadius);
            float r2 = safeRadius * safeRadius;
            MapComponent_AnthraxContamination comp = MapComponent_AnthraxContamination.Get(map);
            if (comp != null) comp.DecontaminateInRadius(center, safeRadius);

            int corpsesCleaned = 0;
            int hediffsRemoved = 0;
            List<Thing> all = map.listerThings.ThingsInGroup(ThingRequestGroup.Corpse);
            for (int i = all.Count - 1; i >= 0; i--)
            {
                if (!(all[i] is Corpse corpse) || corpse.Destroyed || !corpse.Spawned) continue;
                if (corpse.Position.DistanceToSquared(center) > r2) continue;
                Pawn inner = corpse.InnerPawn;
                if (inner == null || !inner.Dead || inner.health?.hediffSet?.hediffs == null) continue;
                int removed = RemoveDeadDiseases(inner);
                if (removed > 0)
                {
                    corpsesCleaned++;
                    hediffsRemoved += removed;
                }
            }
            Log.Message($"[弹道扩展] 消毒弹头命中 {center}（半径 {safeRadius:F1}）：已清除区域污染标签，处理尸体 {corpsesCleaned} 具，移除死亡症状 {hediffsRemoved} 项。");
        }

        public static int RemoveDeadDiseases(Pawn deadPawn)
        {
            if (deadPawn?.health?.hediffSet?.hediffs == null || !deadPawn.Dead) return 0;
            List<Hediff> hediffs = deadPawn.health.hediffSet.hediffs;
            int removed = 0;
            for (int i = hediffs.Count - 1; i >= 0; i--)
            {
                Hediff h = hediffs[i];
                if (!IsDecontaminableDisease(h)) continue;
                hediffs.RemoveAt(i);
                removed++;
            }
            if (removed > 0) deadPawn.health.hediffSet.DirtyCache();
            return removed;
        }

        private static bool IsDecontaminableDisease(Hediff h)
        {
            if (h?.def == null) return false;
            string defName = h.def.defName;
            if (defName == "FBX_Hediff_Anthrax" || defName == "FBX_Hediff_AnthraxIncubation" || defName == "FBX_Hediff_OrganFailure") return true;
            if (defName == "FoodPoisoning" || defName == "LungRotExposure" || defName == "ScariaInfection") return true;
            if (h is Hediff_Injury || h is Hediff_MissingPart || h is Hediff_Addiction) return false;
            if (h.def.HasComp(typeof(HediffComp_Immunizable))) return true;
            if (h.def.HasComp(typeof(HediffComp_Discoverable))) return true;
            return false;
        }

        public static void TryInfectPawn(Pawn p)
        {
            TryInfectAnthrax(p);
        }

        public static void TriggerNukeConditions(Map map, bool guaranteedWinter)
        {
            if (map == null) return;
            bool fallout = TryStartCondition(map, new[] { "FTND_NuclearFallout", "DMSE_NuclearFallout", "ToxicFallout" }, Rand.Range(240000, 600000));
            bool winter = false;
            if (guaranteedWinter || Rand.Chance(0.35f))
            {
                winter = TryStartCondition(map, new[] { "FTND_NuclearWinter", "DMSE_NuclearWinter", "VolcanicWinter" }, Rand.Range(900000, 1800000));
            }
            bool emp = TryStartCondition(map, new[] { "FTND_NuclearFlare", "DMSE_NuclearEMP", "Flashstorm" }, Rand.Range(25000, 60000));

            string msg = (winter ? "FBX_NukeConditions_Winter" : "FBX_NukeConditions_NoWinter").Translate().ToString();
            Messages.Message(msg, MessageTypeDefOf.ThreatBig, false);
            Log.Message($"[弹道扩展] 核爆环境状态已触发：Fallout={fallout}, Winter={winter}, EMP={emp}。");
        }

        private static bool TryStartCondition(Map map, string[] candidates, int duration)
        {
            for (int i = 0; i < candidates.Length; i++)
            {
                GameConditionDef def = DefDatabase<GameConditionDef>.GetNamedSilentFail(candidates[i]);
                if (def == null) continue;
                if (!map.gameConditionManager.ConditionIsActive(def))
                {
                    map.gameConditionManager.RegisterCondition(GameConditionMaker.MakeCondition(def, duration));
                }
                return true;
            }
            return false;
        }
    }

    public class Thing_TacticalNukeEffect : Thing
    {
        private bool done;

        protected override void Tick()
        {
            base.Tick();
            if (done || Map == null) return;
            done = true;
            BioChemHelper.TriggerNukeConditions(Map, guaranteedWinter: false);
            Destroy();
        }
    }

    public class Thing_FullMapNukeEffect : Thing
    {
        private int currentRadius = 0;
        private int maxRadius = 1;
        private bool initialized;
        private Dictionary<int, List<IntVec3>> rings;

        protected override void Tick()
        {
            base.Tick();
            if (Map == null) return;

            if (!initialized)
            {
                initialized = true;
                BioChemHelper.TriggerNukeConditions(Map, guaranteedWinter: true);
                Find.CameraDriver?.shaker?.DoShake(8f);

                rings = new Dictionary<int, List<IntVec3>>();
                foreach (IntVec3 c in Map.AllCells)
                {
                    int d = Mathf.RoundToInt(c.DistanceTo(Position));
                    if (d > maxRadius) maxRadius = d;
                    if (!rings.TryGetValue(d, out List<IntVec3> list))
                    {
                        list = new List<IntVec3>();
                        rings[d] = list;
                    }
                    list.Add(c);
                }
                Log.Message($"[弹道扩展] 战略全图核弹冲击波启动：爆心={Position}，最大扫描半径={maxRadius}。");
            }

            int steps = 4;
            ThingDef ashDef = DefDatabase<ThingDef>.GetNamedSilentFail("Filth_Ash");
            bool stripThick = FBExpandedMod.Settings?.fullMapNukeStripThickRoof ?? true;

            for (int s = 0; s < steps; s++)
            {
                if (currentRadius > maxRadius)
                {
                    Destroy();
                    return;
                }

                if (rings.TryGetValue(currentRadius, out List<IntVec3> cells))
                {
                    for (int i = 0; i < cells.Count; i++)
                    {
                        IntVec3 c = cells[i];
                        RoofDef roof = Map.roofGrid.RoofAt(c);
                        if (roof != null && (stripThick || !roof.isThickRoof))
                        {
                            Map.roofGrid.SetRoof(c, null);
                        }

                        List<Thing> things = c.GetThingList(Map);
                        for (int t = things.Count - 1; t >= 0; t--)
                        {
                            Thing thing = things[t];
                            if (thing == this || thing.Destroyed) continue;

                            if (thing is Pawn p)
                            {
                                if (p.Dead) continue;
                                float dmg = p.RaceProps.IsMechanoid ? 220f : 320f;
                                p.TakeDamage(new DamageInfo(DamageDefOf.Bomb, dmg, 2.0f, -1f, this));
                                if (!p.Dead && p.RaceProps.IsMechanoid)
                                {
                                    p.TakeDamage(new DamageInfo(DamageDefOf.EMP, 150f, 2.0f, -1f, this));
                                }
                            }
                            else if (thing is Building b && b.def.destroyable)
                            {
                                b.Destroy(DestroyMode.KillFinalize);
                            }
                            else if (thing is Plant pl)
                            {
                                pl.Destroy(DestroyMode.KillFinalize);
                            }
                            else if (thing.def.category == ThingCategory.Item && thing.def.useHitPoints && thing.def.destroyable)
                            {
                                thing.TakeDamage(new DamageInfo(DamageDefOf.Bomb, 160f, 1.5f, -1f, this));
                            }
                        }

                        if (ashDef != null && Rand.Chance(0.18f)) FilthMaker.TryMakeFilth(c, Map, ashDef);
                        if (Rand.Chance(0.06f)) FireUtility.TryStartFireIn(c, Map, Rand.Range(0.4f, 0.9f), this);
                        if (currentRadius % 4 == 0 && i % 10 == 0)
                        {
                            FleckCreationData wave = FleckMaker.GetDataStatic(c.ToVector3Shifted(), Map, FleckDefOf.Smoke, Rand.Range(2.4f, 3.8f));
                            wave.instanceColor = new Color(1f, 0.88f, 0.65f, 0.55f);
                            wave.velocitySpeed = 0.45f;
                            Map.flecks.CreateFleck(wave);
                        }
                    }
                }
                currentRadius++;
            }
        }
    }

// ==================== Harmony：阶段触发 / 穿墙 / ITab 同步 ====================
    // ==================== 导弹袭击事件音乐 ====================
    public static class FBXMusic
    {
        private static readonly string[] SongDefNames =
        {
            "FBX_Song_DigitalWarfare",
            "FBX_Song_ForHonorAndCountry",
            "FBX_Song_DepictionOfFear",
            "FBX_Song_Resolution",
            "FBX_Song_DarkCityBeats"
        };

        // 敌方装填/重新瞄准造成的短暂空档不会立刻把音乐切回原版进攻音乐。
        private const float HoldSeconds = 120f;
        private const float RefreshInterval = 0.15f;

        private static int lastIndex = -1;
        private static float lastThreatTime = -9999f;
        private static float lastForceTime = -9999f;
        private static float lastCheckTime = -9999f;
        private static bool warnedError;

        private static bool reflectionReady;
        private static PropertyInfo networkCurrentProp;
        private static PropertyInfo networkTracksProp;
        private static MethodInfo targetFactionMethod;
        private static PropertyInfo mapDefWavesProp;
        private static FieldInfo waveDefenderField;
        private static FieldInfo waveTargetsField;
        private static PropertyInfo waveTargetMissileProp;

        private static bool MusicEnabled => FBExpandedMod.Settings?.missileStrikeMusicEnabled ?? true;

        private static bool IsOurSong(SongDef song)
        {
            return song != null && !string.IsNullOrEmpty(song.defName) && song.defName.StartsWith("FBX_Song_");
        }

        // 敌方导弹发射/进入来袭状态时调用；真正的循环与压制原版音乐由 Tick 驱动。
        public static void NotifyIncomingMissileThreat()
        {
            if (!MusicEnabled) return;
            lastThreatTime = Time.time;
        }

        private static void EnsureReflection()
        {
            if (reflectionReady) return;
            reflectionReady = true;
            try
            {
                Type networkType = AccessTools.TypeByName("Fortified.WorldComponent_AirDefenseNetwork");
                if (networkType != null)
                {
                    networkCurrentProp = AccessTools.Property(networkType, "Current");
                    networkTracksProp = AccessTools.Property(networkType, "MissileTracks");
                    targetFactionMethod = AccessTools.Method(networkType, "TargetFaction");
                }
                Type mapAdType = AccessTools.TypeByName("Fortified.MapComponent_AirDefense");
                Type waveType = AccessTools.TypeByName("Fortified.AirDefenseWave");
                Type targetType = AccessTools.TypeByName("Fortified.AirDefenseTarget");
                if (mapAdType != null && waveType != null)
                {
                    mapDefWavesProp = AccessTools.Property(mapAdType, "Waves");
                    waveDefenderField = AccessTools.Field(waveType, "defenderFaction");
                    waveTargetsField = AccessTools.Field(waveType, "targets");
                    waveTargetMissileProp = targetType != null ? AccessTools.Property(targetType, "Missile") : null;
                }
            }
            catch
            {
            }
        }

        private static bool WorldIncomingActive()
        {
            EnsureReflection();
            if (networkCurrentProp == null || networkTracksProp == null || targetFactionMethod == null) return false;
            object network = networkCurrentProp.GetValue(null);
            if (network == null) return false;
            if (!(networkTracksProp.GetValue(network) is IEnumerable tracks)) return false;
            foreach (object t in tracks)
            {
                if (t == null) continue;
                if (t is WorldObject wo && wo.Destroyed) continue;
                Faction target = null;
                try { target = targetFactionMethod.Invoke(null, new object[] { t }) as Faction; }
                catch { target = null; }
                if (target == null || !target.IsPlayer) continue;
                Faction attacker = (t as WorldObject)?.Faction;
                if (attacker != null && attacker.IsPlayer) continue;
                return true;
            }
            return false;
        }

        private static bool MapIncomingActive()
        {
            EnsureReflection();
            if (mapDefWavesProp == null || waveTargetMissileProp == null) return false;
            List<Map> maps = Find.Maps;
            if (maps == null) return false;
            Type mapAdType = mapDefWavesProp.DeclaringType;
            for (int m = 0; m < maps.Count; m++)
            {
                Map map = maps[m];
                if (map == null || !map.IsPlayerHome) continue;
                MapComponent comp = map.GetComponent(mapAdType);
                if (comp == null) continue;
                if (!(mapDefWavesProp.GetValue(comp) is IEnumerable waves)) continue;
                foreach (object wave in waves)
                {
                    if (wave == null) continue;
                    Faction defender = waveDefenderField?.GetValue(wave) as Faction;
                    if (defender == null || !defender.IsPlayer) continue;
                    if (!(waveTargetsField?.GetValue(wave) is IEnumerable targets)) continue;
                    foreach (object target in targets)
                    {
                        if (target == null) continue;
                        // Air defense waves also contain drop pods and player shuttles; only actual incoming-missile payloads count.
                        object missile = waveTargetMissileProp.GetValue(target);
                        if (missile != null) return true;
                    }
                }
            }
            return false;
        }

        private static SongDef PickSong()
        {
            int len = SongDefNames.Length;
            for (int attempt = 0; attempt < len * 2; attempt++)
            {
                int idx = Rand.Range(0, len);
                if (len > 1 && idx == lastIndex) continue;
                SongDef def = DefDatabase<SongDef>.GetNamedSilentFail(SongDefNames[idx]);
                if (def != null && def.clip != null)
                {
                    lastIndex = idx;
                    return def;
                }
            }
            for (int i = 0; i < len; i++)
            {
                if (len > 1 && i == lastIndex) continue;
                SongDef def = DefDatabase<SongDef>.GetNamedSilentFail(SongDefNames[i]);
                if (def != null && def.clip != null)
                {
                    lastIndex = i;
                    return def;
                }
            }
            return null;
        }

        private static void ForcePlayNext(MusicManagerPlay mm)
        {
            SongDef chosen = PickSong();
            if (chosen == null || chosen.clip == null) return;
            mm.ForcePlaySong(chosen, false);
            lastForceTime = Time.time;
            Log.Message($"[弹道扩展] 来袭导弹警报音乐：{chosen.defName}（{chosen.clip.length:F0}s）。");
        }

        public static void Tick()
        {
            try
            {
                if (!MusicEnabled)
                {
                    lastThreatTime = -9999f;
                    return;
                }
                if (Current.ProgramState != ProgramState.Playing || Find.TickManager == null || Find.MusicManagerPlay == null)
                {
                    lastThreatTime = -9999f;
                    return;
                }
                if (Time.time - lastCheckTime < RefreshInterval) return;
                lastCheckTime = Time.time;

                if (WorldIncomingActive() || MapIncomingActive())
                {
                    lastThreatTime = Time.time;
                }
                if (Time.time - lastThreatTime > HoldSeconds) return;

                MusicManagerPlay mm = Find.MusicManagerPlay;
                if (mm.IsPlaying && IsOurSong(mm.CurrentSong)) return;
                if (Time.time - lastForceTime < 0.35f) return;
                ForcePlayNext(mm);
            }
            catch (Exception ex)
            {
                if (!warnedError)
                {
                    warnedError = true;
                    Log.Warning("[弹道扩展] 来袭导弹警报音乐更新异常：" + ex);
                }
            }
        }
    }

    [StaticConstructorOnStartup]
    public static class FBXHarmonyInit
    {
        public sealed class StagePatchState
        {
            public object effect;
            public object stage;
            public IntVec3 center;
            public Map map;
            public float capacity;
            public ThingDef originalPostSpawn;
            public bool suppressed;
            public string marker;
            public string warheadDef;
            public string previousActiveWarhead;
        }

        public sealed class KillGearState
        {
            public Pawn pawn;
            public List<Thing> gear;
        }

        private static FieldInfo roofResolverMapField;
        private static FieldInfo fogGridMapField;

        [ThreadStatic]
        private static int ignoreWallsDepth;

        [ThreadStatic]
        private static int assemblyTabDepth;

        [ThreadStatic]
        private static bool computingUiStats;

        private static bool IgnoreWallsActive => ignoreWallsDepth > 0;

        static FBXHarmonyInit()
        {
            WarheadDefScaler.CaptureOriginals();
            WarheadDefScaler.ApplyAll(log: false);

            Harmony harmony = new Harmony("local.fb.expanded");
            int doStageHooks = 0;
            int wallHooks = 0;
            int uiHooks = 0;
            int musicHooks = 0;
            int sanitationHooks = 0;

            Type doStageType = AccessTools.TypeByName("Fortified.StagedDetonationUtility");
            MethodInfo doStageMethod = doStageType != null ? AccessTools.Method(doStageType, "DoStage") : null;
            if (doStageMethod != null)
            {
                harmony.Patch(doStageMethod,
                    prefix: new HarmonyMethod(typeof(FBXHarmonyInit), nameof(DoStage_Prefix)),
                    postfix: new HarmonyMethod(typeof(FBXHarmonyInit), nameof(DoStage_Postfix)),
                    finalizer: new HarmonyMethod(typeof(FBXHarmonyInit), nameof(DoStage_Finalizer)));
                doStageHooks++;
            }

            Type missileExplosionType = AccessTools.TypeByName("Fortified.MissileExplosion");
            if (missileExplosionType != null)
            {
                MethodInfo doMethod = AccessTools.Method(missileExplosionType, "Do", new[]
                {
                    typeof(IntVec3), typeof(Map), typeof(float), typeof(DamageDef), typeof(Thing), typeof(int), typeof(float)
                });
                if (doMethod != null)
                {
                    harmony.Patch(doMethod,
                        prefix: new HarmonyMethod(typeof(FBXHarmonyInit), nameof(IgnoreWallsDo_Prefix)),
                        finalizer: new HarmonyMethod(typeof(FBXHarmonyInit), nameof(IgnoreWallsScope_Finalizer)));
                    wallHooks++;
                }

                MethodInfo doCompositeMethod = AccessTools.Method(missileExplosionType, "DoComposite");
                if (doCompositeMethod != null)
                {
                    harmony.Patch(doCompositeMethod,
                        prefix: new HarmonyMethod(typeof(FBXHarmonyInit), nameof(IgnoreWallsDoComposite_Prefix)),
                        finalizer: new HarmonyMethod(typeof(FBXHarmonyInit), nameof(IgnoreWallsScope_Finalizer)));
                    wallHooks++;
                }
            }

            Type expCE = AccessTools.TypeByName("CombatExtended.ExplosionCE");
            MethodInfo ceCellsGetter = expCE != null ? AccessTools.PropertyGetter(expCE, "ExplosionCellsToHit") : null;
            if (ceCellsGetter != null)
            {
                harmony.Patch(ceCellsGetter,
                    postfix: new HarmonyMethod(typeof(FBXHarmonyInit), nameof(ExplosionCells_Postfix)));
                wallHooks++;
            }

            MethodInfo vanillaStart = AccessTools.Method(typeof(Explosion), "StartExplosion");
            if (vanillaStart != null)
            {
                harmony.Patch(vanillaStart,
                    prefix: new HarmonyMethod(typeof(FBXHarmonyInit), nameof(VanillaStartExplosion_Prefix)));
                wallHooks++;
            }

            MethodInfo inspectString = AccessTools.Method(typeof(Thing), "GetInspectString", new Type[0]);
            if (inspectString != null)
            {
                harmony.Patch(inspectString,
                    postfix: new HarmonyMethod(typeof(FBXHarmonyInit), nameof(ThingInspectString_Postfix)));
                uiHooks++;
            }

            Type incomingMissileType = AccessTools.TypeByName("Fortified.WorldObject_IncomingMissile");
            MethodInfo incomingArrived = incomingMissileType != null ? AccessTools.Method(incomingMissileType, "OnArrived", new[] { typeof(Map) }) : null;
            if (incomingArrived != null)
            {
                harmony.Patch(incomingArrived,
                    postfix: new HarmonyMethod(typeof(FBXHarmonyInit), nameof(IncomingMissileArrived_Postfix)));
                musicHooks++;
            }

            Type incomingUtilType = AccessTools.TypeByName("Fortified.IncomingMissileUtility");
            MethodInfo incomingMake = incomingUtilType != null ? AccessTools.Method(incomingUtilType, "Make") : null;
            if (incomingMake != null)
            {
                harmony.Patch(incomingMake,
                    postfix: new HarmonyMethod(typeof(FBXHarmonyInit), nameof(IncomingMissileCreated_Postfix)));
                musicHooks++;
            }

            MethodInfo musicUpdate = AccessTools.Method(typeof(MusicManagerPlay), "MusicUpdate");
            if (musicUpdate != null)
            {
                harmony.Patch(musicUpdate,
                    postfix: new HarmonyMethod(typeof(FBXHarmonyInit), nameof(MusicUpdate_Postfix)));
                musicHooks++;
            }

            Type itabType = AccessTools.TypeByName("Fortified.ITab_MissileAssembly");
            MethodInfo fillTab = itabType != null ? AccessTools.Method(itabType, "FillTab") : null;
            if (fillTab != null)
            {
                harmony.Patch(fillTab,
                    prefix: new HarmonyMethod(typeof(FBXHarmonyInit), nameof(AssemblyTab_Prefix)),
                    finalizer: new HarmonyMethod(typeof(FBXHarmonyInit), nameof(AssemblyTab_Finalizer)));
                uiHooks++;
            }

            Type configType = AccessTools.TypeByName("Fortified.MissileConfig");
            if (configType != null)
            {
                MethodInfo getRadius = AccessTools.PropertyGetter(configType, "ExplosionRadius");
                if (getRadius != null)
                {
                    harmony.Patch(getRadius,
                        prefix: new HarmonyMethod(typeof(FBXHarmonyInit), nameof(MissileConfigExplosionRadius_Prefix)));
                    uiHooks++;
                }
                MethodInfo getDamage = AccessTools.PropertyGetter(configType, "DamageAmount");
                if (getDamage != null)
                {
                    harmony.Patch(getDamage,
                        prefix: new HarmonyMethod(typeof(FBXHarmonyInit), nameof(MissileConfigDamageAmount_Prefix)));
                    uiHooks++;
                }
            }

            // 炭疽污染标签：物品/尸体标签追加“被炭疽污染”。
            MethodInfo thingLabel = AccessTools.PropertyGetter(typeof(Thing), "LabelNoCount");
            if (thingLabel != null)
            {
                harmony.Patch(thingLabel,
                    postfix: new HarmonyMethod(typeof(FBXHarmonyInit), nameof(ContaminatedLabel_Postfix)));
                uiHooks++;
            }
            MethodInfo compsLabel = AccessTools.PropertyGetter(typeof(ThingWithComps), "LabelNoCount");
            if (compsLabel != null)
            {
                harmony.Patch(compsLabel,
                    postfix: new HarmonyMethod(typeof(FBXHarmonyInit), nameof(ContaminatedLabel_Postfix)));
                uiHooks++;
            }
            MethodInfo corpseLabel = AccessTools.PropertyGetter(typeof(Corpse), "LabelNoCount");
            if (corpseLabel != null)
            {
                harmony.Patch(corpseLabel,
                    postfix: new HarmonyMethod(typeof(FBXHarmonyInit), nameof(ContaminatedLabel_Postfix)));
                uiHooks++;
            }

            // 炭疽：死亡时污染其武器/装备，搬运污染尸体/物品时立即判定接触暴露。
            MethodInfo pawnKill = AccessTools.Method(typeof(Pawn), "Kill", new[] { typeof(DamageInfo?), typeof(Hediff) });
            if (pawnKill != null)
            {
                harmony.Patch(pawnKill,
                    prefix: new HarmonyMethod(typeof(FBXHarmonyInit), nameof(PawnKill_Prefix)),
                    postfix: new HarmonyMethod(typeof(FBXHarmonyInit), nameof(PawnKill_Postfix)));
                sanitationHooks++;
            }

            Type carryType = typeof(Pawn_CarryTracker);
            MethodInfo carrySingle = AccessTools.Method(carryType, "TryStartCarry", new[] { typeof(Thing) });
            if (carrySingle != null)
            {
                harmony.Patch(carrySingle,
                    postfix: new HarmonyMethod(typeof(FBXHarmonyInit), nameof(CarryTracker_TryStartCarry_Postfix)));
                sanitationHooks++;
            }
            MethodInfo carryStack = AccessTools.Method(carryType, "TryStartCarry", new[] { typeof(Thing), typeof(int), typeof(bool) });
            if (carryStack != null)
            {
                harmony.Patch(carryStack,
                    postfix: new HarmonyMethod(typeof(FBXHarmonyInit), nameof(CarryTracker_TryStartCarry_Postfix)));
                sanitationHooks++;
            }

            // 敌方殖民地屋顶塌方：仍执行坍塌逻辑，仅屏蔽刷屏的提示/信件。
            MethodInfo roofCollapse = AccessTools.Method(typeof(RoofCollapseBufferResolver), "CollapseRoofsMarkedToCollapse");
            if (roofCollapse != null)
            {
                roofResolverMapField = AccessTools.Field(typeof(RoofCollapseBufferResolver), "map");
                harmony.Patch(roofCollapse,
                    prefix: new HarmonyMethod(typeof(FBXHarmonyInit), nameof(RoofCollapse_Prefix)));
                sanitationHooks++;
            }

            // 敌方殖民地建筑被摧毁时，“发现区域”信件与屋顶塌方提示同样只对非玩家殖民地屏蔽。
            MethodInfo areaRevealed = AccessTools.Method(typeof(FogGrid), "NotifyAreaRevealed");
            if (areaRevealed != null)
            {
                fogGridMapField = AccessTools.Field(typeof(FogGrid), "map");
                harmony.Patch(areaRevealed,
                    prefix: new HarmonyMethod(typeof(FBXHarmonyInit), nameof(AreaRevealed_Prefix)));
                sanitationHooks++;
            }

            Log.Message($"[弹道扩展] v9 初始化完成：DoStage钩子={doStageHooks}，穿墙钩子={wallHooks}，ITab/UI钩子={uiHooks}，音乐钩子={musicHooks}，卫生/提示钩子={sanitationHooks}，弹头映射数={WarheadDefScaler.EffectToDefName.Count}。");
        }

        private static bool IsManagedMarker(string marker)
        {
            return marker == "FBX_ChemGasCloud"
                || marker == "FBX_BioAerosolCloud"
                || marker == "FBX_NukeWeatherTrigger"
                || marker == "FBX_NukeTacticalTrigger"
                || marker == "FBX_DeconTrigger";
        }

        public static void DoStage_Prefix(object[] __args, out StagePatchState __state)
        {
            __state = null;
            try
            {
                if (__args == null || __args.Length < 7) return;

                object s = __args[0];
                object stage = __args[1];
                IntVec3 center = __args[2] is IntVec3 c ? c : IntVec3.Invalid;
                Map map = __args[3] as Map;
                float capacity = __args[4] is float n ? n : 0f;
                object sourcePart = __args[6];
                if (stage == null) return;

                string warheadDef = WarheadDefScaler.EffectToDefName.TryGetValue(s, out string fromEffect)
                    ? fromEffect
                    : (sourcePart as Def)?.defName;

                StagePatchState state = new StagePatchState
                {
                    effect = s,
                    stage = stage,
                    center = center,
                    map = map,
                    capacity = capacity,
                    warheadDef = warheadDef,
                    previousActiveWarhead = WarheadDefScaler.ActiveStageWarheadDef
                };
                __state = state;
                WarheadDefScaler.ActiveStageWarheadDef = warheadDef;

                ThingDef postDef = WarheadDefScaler.GetStagePostSpawn(stage);
                string marker = postDef?.defName;
                if (!IsManagedMarker(marker))
                {
                    marker = FallbackMarkerFor(warheadDef, s, stage);
                    if (IsManagedMarker(marker))
                    {
                        Log.Warning($"[弹道扩展] {warheadDef} 的 postExplosionSpawnThingDef 为空，使用兜底标记 {marker}。");
                    }
                }
                state.marker = marker;
                if (map != null && center.IsValid && center.InBounds(map) && IsManagedMarker(marker) && postDef != null)
                {
                    state.originalPostSpawn = postDef;
                    state.suppressed = true;
                    WarheadDefScaler.SetStagePostSpawn(stage, null);
                }

                if (!string.IsNullOrEmpty(warheadDef) && warheadDef.StartsWith("FBX_"))
                {
                    Log.Message($"[弹道扩展] 阶段执行：弹头={warheadDef}，标记={marker ?? "无"}，阶段原始半径={WarheadDefScaler.GetStageRadius(stage):F1}，容量N={capacity:F1}。");
                }
            }
            catch (Exception ex)
            {
                Log.Warning("[弹道扩展] DoStage Prefix 异常：" + ex);
            }
        }

        private static string FallbackMarkerFor(string warheadDef, object effect, object stage)
        {
            if (string.IsNullOrEmpty(warheadDef)) return null;
            switch (warheadDef)
            {
                case "FBX_Warhead_ChemGas": return "FBX_ChemGasCloud";
                case "FBX_Warhead_BioVirus": return "FBX_BioAerosolCloud";
                case "FBX_Warhead_Decon": return "FBX_DeconTrigger";
                case "FBX_Warhead_Nuclear_FullMap": return "FBX_NukeWeatherTrigger";
                case "FBX_Warhead_Nuclear_Tactical":
                    {
                        IList stages = WarheadDefScaler.GetStages(effect);
                        if (stages != null && stage != null && stages.IndexOf(stage) == 0) return "FBX_NukeTacticalTrigger";
                        break;
                    }
            }
            return null;
        }

        public static void DoStage_Postfix(StagePatchState __state)
        {
            if (__state == null) return;
            try
            {
                if (__state.map == null || __state.stage == null || !__state.center.IsValid || !__state.center.InBounds(__state.map)) return;
                if (WarheadDefScaler.GetStageDamageDef(__state.stage) == null) return;

                string marker = __state.marker;
                if (!IsManagedMarker(marker)) return;

                float radius = WarheadDefScaler.GetStageEffectiveRadius(__state.effect, __state.stage, __state.capacity);
                switch (marker)
                {
                    case "FBX_ChemGasCloud":
                        BioChemHelper.SpawnCloudInRadius(__state.center, __state.map, radius, "FBX_ChemGasCloud", 0.85f);
                        break;
                    case "FBX_BioAerosolCloud":
                        BioChemHelper.SpawnCloudInRadius(__state.center, __state.map, radius, "FBX_BioAerosolCloud", 0.80f);
                        break;
                    case "FBX_DeconTrigger":
                        BioChemHelper.DecontaminateArea(__state.center, __state.map, radius);
                        break;
                    case "FBX_NukeWeatherTrigger":
                        SpawnNukeTrigger("FBX_NukeWeatherTrigger", __state.center, __state.map, __state.warheadDef);
                        break;
                    case "FBX_NukeTacticalTrigger":
                        SpawnNukeTrigger("FBX_NukeTacticalTrigger", __state.center, __state.map, __state.warheadDef);
                        break;
                }
            }
            catch (Exception ex)
            {
                Log.Error("[弹道扩展] DoStage Postfix 异常：" + ex);
            }
        }

        public static void DoStage_Finalizer(StagePatchState __state)
        {
            if (__state == null) return;
            try
            {
                if (__state.suppressed && __state.stage != null)
                {
                    WarheadDefScaler.SetStagePostSpawn(__state.stage, __state.originalPostSpawn);
                }
                WarheadDefScaler.ActiveStageWarheadDef = __state.previousActiveWarhead;
            }
            catch (Exception ex)
            {
                Log.Warning("[弹道扩展] DoStage Finalizer 异常：" + ex);
            }
        }

        private static void SpawnNukeTrigger(string defName, IntVec3 center, Map map, string warheadDef)
        {
            ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
            if (def == null)
            {
                Log.Warning($"[弹道扩展] 未找到核爆控制器 ThingDef：{defName}");
                return;
            }
            Thing thing = GenSpawn.Spawn(ThingMaker.MakeThing(def), center, map);
            Log.Message($"[弹道扩展] 阶段生成：{defName} @ {(thing != null && thing.Spawned ? thing.Position.ToString() : center.ToString())}（弹头={warheadDef ?? "未知"}）。");
        }

        public static void IgnoreWallsDo_Prefix(ref float radius, out bool __state)
        {
            float max = FBXRadial.MaxExplosionRadius;
            if (radius > max) radius = max;
            __state = false;
            if (WarheadDefScaler.ShouldIgnoreWalls())
            {
                ignoreWallsDepth++;
                __state = true;
            }
        }

        public static void IgnoreWallsDoComposite_Prefix(ref float radius, out bool __state)
        {
            float max = FBXRadial.MaxExplosionRadius;
            if (radius > max) radius = max;
            __state = false;
            if (WarheadDefScaler.ShouldIgnoreWalls())
            {
                ignoreWallsDepth++;
                __state = true;
            }
        }

        public static void IgnoreWallsScope_Finalizer(bool __state)
        {
            if (__state && ignoreWallsDepth > 0) ignoreWallsDepth--;
        }

        private static List<IntVec3> BuildFullBlastCells(Map map, IntVec3 center, float radius)
        {
            List<IntVec3> cells = new List<IntVec3>();
            if (map == null || radius <= 0f) return cells;
            float safeRadius = Mathf.Min(radius, FBXRadial.MaxExplosionRadius);
            foreach (IntVec3 c in GenRadial.RadialCellsAround(center, safeRadius, true))
            {
                if (c.InBounds(map)) cells.Add(c);
            }
            return cells;
        }

        public static void ExplosionCells_Postfix(object __instance, ref IEnumerable<IntVec3> __result)
        {
            if (!IgnoreWallsActive) return;
            if (!(__instance is Explosion explosion) || explosion.Map == null) return;
            if (explosion.radius <= 0f) return;
            __result = BuildFullBlastCells(explosion.Map, explosion.Position, explosion.radius);
        }

        public static void VanillaStartExplosion_Prefix(Explosion __instance)
        {
            if (!IgnoreWallsActive || __instance == null || __instance.Map == null) return;
            List<IntVec3> full = BuildFullBlastCells(__instance.Map, __instance.Position, __instance.radius);
            if (__instance.overrideCells == null || __instance.overrideCells.Count == 0)
            {
                __instance.overrideCells = full;
            }
            else
            {
                HashSet<IntVec3> merged = new HashSet<IntVec3>(__instance.overrideCells);
                for (int i = 0; i < full.Count; i++) merged.Add(full[i]);
                __instance.overrideCells = merged.ToList();
            }
        }

        public static void ThingInspectString_Postfix(Thing __instance, ref string __result)
        {
            if (__instance == null || __instance.Destroyed) return;
            Map map = __instance.MapHeld;
            if (map == null) return;
            MapComponent_AnthraxContamination comp = MapComponent_AnthraxContamination.Get(map);
            if (comp == null || !comp.IsContaminated(__instance)) return;
            string tag = "FBX_Anthrax_ContaminatedTag".Translate().ToString();
            __result = string.IsNullOrEmpty(__result) ? tag : __result + "\n" + tag;
        }

        public static void ContaminatedLabel_Postfix(Thing __instance, ref string __result)
        {
            try
            {
                if (__instance == null || __instance.Destroyed || string.IsNullOrEmpty(__result)) return;
                if (!(__instance is Corpse) && (__instance.def == null || __instance.def.category != ThingCategory.Item)) return;
                Map map = __instance.MapHeld;
                if (map == null) return;
                MapComponent_AnthraxContamination comp = MapComponent_AnthraxContamination.Get(map);
                if (comp == null || !comp.IsContaminated(__instance)) return;
                string tag = "FBX_Anthrax_ContaminatedTag".Translate().ToString();
                if (__result.IndexOf(tag, StringComparison.Ordinal) < 0)
                {
                    __result = __result + " (" + tag + ")";
                }
            }
            catch
            {
            }
        }

        public static void IncomingMissileArrived_Postfix(Map map)
        {
            if (map == null || !map.IsPlayerHome) return;
            FBXMusic.NotifyIncomingMissileThreat();
        }

        public static void IncomingMissileCreated_Postfix(object __result, object[] __args)
        {
            try
            {
                if (__result == null) return;
                WorldObject wo = __result as WorldObject;
                if (wo == null) return;
                if (wo.Faction != null && wo.Faction == Faction.OfPlayer) return;

                MapParent target = __args != null && __args.Length > 6 ? __args[6] as MapParent : null;
                bool targetsPlayer = target != null && target.Faction != null && target.Faction.IsPlayer;
                if (!targetsPlayer && target == null && __args != null && __args.Length > 1 && __args[1] is PlanetTile tile)
                {
                    MapParent tileParent = Find.WorldObjects.MapParentAt(tile);
                    targetsPlayer = tileParent != null && tileParent.Faction != null && tileParent.Faction.IsPlayer;
                }
                if (targetsPlayer)
                {
                    FBXMusic.NotifyIncomingMissileThreat();
                }
            }
            catch
            {
            }
        }

        public static void MusicUpdate_Postfix()
        {
            FBXMusic.Tick();
        }

        public static void PawnKill_Prefix(Pawn __instance, out KillGearState __state)
        {
            __state = null;
            try
            {
                if (__instance == null || !BioChemHelper.IsAnthraxInfected(__instance)) return;
                FBXSettings settings = FBExpandedMod.Settings;
                if (settings != null && !settings.anthraxContaminationEnabled) return;

                KillGearState state = new KillGearState { pawn = __instance, gear = new List<Thing>() };
                if (__instance.equipment != null)
                {
                    List<ThingWithComps> eqs = __instance.equipment.AllEquipmentListForReading;
                    for (int i = 0; i < eqs.Count; i++) state.gear.Add(eqs[i]);
                }
                if (__instance.apparel != null)
                {
                    List<Apparel> worn = __instance.apparel.WornApparel;
                    for (int i = 0; i < worn.Count; i++) state.gear.Add(worn[i]);
                }
                if (__instance.inventory?.innerContainer != null)
                {
                    for (int i = 0; i < __instance.inventory.innerContainer.Count; i++)
                    {
                        state.gear.Add(__instance.inventory.innerContainer[i]);
                    }
                }
                Thing carried = __instance.carryTracker?.CarriedThing;
                if (carried != null) state.gear.Add(carried);
                __state = state;
            }
            catch (Exception ex)
            {
                Log.Warning("[弹道扩展] 炭疽死亡污染前缀异常：" + ex);
            }
        }

        public static void PawnKill_Postfix(KillGearState __state)
        {
            if (__state == null || __state.pawn == null) return;
            try
            {
                Pawn pawn = __state.pawn;
                Corpse corpse = pawn.Corpse;
                Map map = corpse?.MapHeld ?? pawn.MapHeld;
                MapComponent_AnthraxContamination comp = MapComponent_AnthraxContamination.Get(map);
                if (comp == null) return;

                if (corpse != null) comp.Contaminate(corpse);
                if (__state.gear != null)
                {
                    for (int i = 0; i < __state.gear.Count; i++)
                    {
                        Thing t = __state.gear[i];
                        if (t != null && !t.Destroyed) comp.Contaminate(t);
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Warning("[弹道扩展] 炭疽死亡污染后缀异常：" + ex);
            }
        }

        public static void CarryTracker_TryStartCarry_Postfix(Pawn_CarryTracker __instance, Thing item)
        {
            try
            {
                Pawn p = __instance?.pawn;
                if (p == null || p.Dead) return;
                FBXSettings settings = FBExpandedMod.Settings;
                if (settings != null && !settings.anthraxContaminationEnabled) return;
                Thing carried = __instance.CarriedThing;
                if (carried == null) return;
                Map map = p.MapHeld;
                if (map == null) return;
                MapComponent_AnthraxContamination comp = MapComponent_AnthraxContamination.Get(map);
                if (comp == null) return;

                if (item is Corpse srcCorpse) comp.EnsureCorpseContaminated(srcCorpse);
                if (carried is Corpse dstCorpse) comp.EnsureCorpseContaminated(dstCorpse);
                if (item != null && item != carried && comp.IsContaminated(item) && !comp.IsContaminated(carried))
                {
                    comp.Contaminate(carried);
                }
                if (comp.IsContaminated(carried))
                {
                    comp.ExposePawn(p, carried);
                }
            }
            catch (Exception ex)
            {
                Log.Warning("[弹道扩展] 炭疽搬运接触判定异常：" + ex);
            }
        }

        public static bool RoofCollapse_Prefix(RoofCollapseBufferResolver __instance)
        {
            try
            {
                if (!(FBExpandedMod.Settings?.disableEnemyColonyRoofCollapseAlerts ?? true)) return true;
                if (__instance == null || roofResolverMapField == null) return true;
                Map map = roofResolverMapField.GetValue(__instance) as Map;
                if (map == null || map.IsPlayerHome) return true;

                RoofCollapseBuffer buffer = map.roofCollapseBuffer;
                if (buffer == null || buffer.CellsMarkedToCollapse == null || buffer.CellsMarkedToCollapse.Count == 0)
                {
                    return false;
                }
                RoofCollapserImmediate.DropRoofInCells(buffer.CellsMarkedToCollapse, map);
                buffer.Clear();
                return false;
            }
            catch (Exception ex)
            {
                Log.Warning("[弹道扩展] 屋顶塌方提示屏蔽异常：" + ex);
                return true;
            }
        }

        public static bool AreaRevealed_Prefix(FogGrid __instance)
        {
            try
            {
                if (!(FBExpandedMod.Settings?.disableEnemyColonyRoofCollapseAlerts ?? true)) return true;
                if (__instance == null || fogGridMapField == null) return true;
                Map map = fogGridMapField.GetValue(__instance) as Map;
                if (map == null || map.IsPlayerHome) return true;
                return false;
            }
            catch (Exception ex)
            {
                Log.Warning("[弹道扩展] 发现区域提示屏蔽异常：" + ex);
                return true;
            }
        }

        public static void AssemblyTab_Prefix(out int __state)
        {
            __state = assemblyTabDepth;
            assemblyTabDepth++;
        }

        public static void AssemblyTab_Finalizer(int __state)
        {
            assemblyTabDepth = __state;
        }

        public static bool MissileConfigExplosionRadius_Prefix(object __instance, ref float __result)
        {
            if (assemblyTabDepth <= 0 || computingUiStats) return true;
            computingUiStats = true;
            try
            {
                __result = WarheadDefScaler.GetEffectiveExplosionRadius(__instance);
                return false;
            }
            catch (Exception ex)
            {
                Log.Warning("[弹道扩展] ITab 半径读取异常：" + ex);
                return true;
            }
            finally
            {
                computingUiStats = false;
            }
        }

        public static bool MissileConfigDamageAmount_Prefix(object __instance, ref int __result)
        {
            if (assemblyTabDepth <= 0 || computingUiStats) return true;
            computingUiStats = true;
            try
            {
                __result = WarheadDefScaler.GetEffectiveDamageAmount(__instance);
                return false;
            }
            catch (Exception ex)
            {
                Log.Warning("[弹道扩展] ITab 伤害读取异常：" + ex);
                return true;
            }
            finally
            {
                computingUiStats = false;
            }
        }
    }
}
