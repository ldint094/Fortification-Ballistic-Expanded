using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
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
        public bool virusContagionEnabled = true;
        public float virusSpreadRadius = 3.8f;
        public float virusSpreadChanceMult = 1.0f;

        public bool fullMapNukeStripThickRoof = true;
        public bool missileStrikeMusicEnabled = true;

        public List<WarheadSettingEntry> warheadEntries = new List<WarheadSettingEntry>();

        public override void ExposeData()
        {
            Scribe_Values.Look(ref globalDamageMult, "globalDamageMult", 1.0f);
            Scribe_Values.Look(ref globalRadiusMult, "globalRadiusMult", 1.0f);
            Scribe_Values.Look(ref clusterCountMult, "clusterCountMult", 1.0f);
            Scribe_Values.Look(ref globalIgnoreWalls, "globalIgnoreWalls", false);

            Scribe_Values.Look(ref gasDurationMult, "gasDurationMult", 1.0f);
            Scribe_Values.Look(ref gasLethalityMult, "gasLethalityMult", 1.0f);
            Scribe_Values.Look(ref virusContagionEnabled, "virusContagionEnabled", true);
            Scribe_Values.Look(ref virusSpreadRadius, "virusSpreadRadius", 3.8f);
            Scribe_Values.Look(ref virusSpreadChanceMult, "virusSpreadChanceMult", 1.0f);

            Scribe_Values.Look(ref fullMapNukeStripThickRoof, "fullMapNukeStripThickRoof", true);
            Scribe_Values.Look(ref missileStrikeMusicEnabled, "missileStrikeMusicEnabled", true);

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
            virusContagionEnabled = true;
            virusSpreadRadius = 3.8f;
            virusSpreadChanceMult = 1.0f;
            fullMapNukeStripThickRoof = true;
            missileStrikeMusicEnabled = true;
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
            Rect viewRect = new Rect(0f, 0f, inRect.width - 20f, 580f + foldoutHeight);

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

            listing.GapLine();
            listing.Label("FBX_Settings_GasHeader".Translate());
            Settings.gasDurationMult = DrawSlider(listing,
                "FBX_Settings_GasDuration".Translate(Settings.gasDurationMult.ToString("F2")).ToString(),
                Settings.gasDurationMult, 0.2f, 4.0f);
            Settings.gasLethalityMult = DrawSlider(listing,
                "FBX_Settings_GasLethality".Translate(Settings.gasLethalityMult.ToString("F2")).ToString(),
                Settings.gasLethalityMult, 0.2f, 4.0f);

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
                        b.TakeDamage(new DamageInfo(DamageDefOf.Burn, 4f, 0.5f, -1f, this));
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

            if (ageTicks == 120)
            {
                MapComponent_AnthraxContamination comp = MapComponent_AnthraxContamination.Get(Map);
                if (comp != null)
                {
                    List<Thing> cellThings = Position.GetThingList(Map);
                    for (int i = 0; i < cellThings.Count; i++)
                    {
                        Thing t = cellThings[i];
                        if (t == null || t.Destroyed) continue;
                        if ((t is Corpse || t.def.category == ThingCategory.Item) && Rand.Chance(0.08f))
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
        public override bool Visible => Severity >= 0.25f;

        public override string LabelBase => "FBX_Anthrax_Name".Translate();

        public override string LabelInBrackets
        {
            get
            {
                if (Severity < 0.25f) return null;
                if (Severity < 0.55f) return "FBX_Anthrax_Stage_Onset".Translate();
                if (Severity < 0.85f) return "FBX_Anthrax_Stage_Septic".Translate();
                return "FBX_Anthrax_Stage_Failure".Translate();
            }
        }
    }

    public class Hediff_AnthraxIncubation : HediffWithComps
    {
        public override bool Visible => true;
        public override string LabelBase => "FBX_Anthrax_Unknown".Translate();
        public override string LabelInBrackets => null;
    }

    public class HediffCompProperties_Anthrax : HediffCompProperties
    {
        public float onsetSeverity = 0.25f;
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

            // 潜伏期隐藏炭疽本身，只显示“未知状态”；发病后移除未知状态并显示炭疽。
            bool incubating = parent.Severity < Props.onsetSeverity;
            HediffDef incubationDef = DefDatabase<HediffDef>.GetNamedSilentFail("FBX_Hediff_AnthraxIncubation");
            if (incubationDef != null)
            {
                Hediff existingIncubation = pawn.health.hediffSet.GetFirstHediffOfDef(incubationDef);
                if (incubating && existingIncubation == null)
                {
                    Hediff inc = pawn.health.AddHediff(incubationDef);
                    if (inc != null) inc.Severity = 0.20f;
                }
                else if (!incubating && existingIncubation != null)
                {
                    pawn.health.RemoveHediff(existingIncubation);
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
            Log.Message($"[弹道扩展] 炭疽器官损伤：{pawn.LabelShort} {organ.def.defName} -{damage:F1}（严重度 {parent.Severity:F2}）。");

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
        private List<Thing> contaminated = new List<Thing>();

        public MapComponent_AnthraxContamination(Map map) : base(map) { }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref contaminated, "contaminated", LookMode.Reference);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (contaminated == null) contaminated = new List<Thing>();
                contaminated.RemoveAll(t => t == null || t.Destroyed);
            }
        }

        public static MapComponent_AnthraxContamination Get(Map map)
        {
            return map != null ? map.GetComponent<MapComponent_AnthraxContamination>() : null;
        }

        public bool IsContaminated(Thing t)
        {
            return t != null && !t.Destroyed && contaminated.Contains(t);
        }

        public bool Contaminate(Thing t)
        {
            if (t == null || t.Destroyed) return false;
            if (t is Pawn) return false;
            if (!(t is Corpse) && t.def != null && t.def.category != ThingCategory.Item) return false;
            if (contaminated.Contains(t)) return false;
            contaminated.Add(t);
            Log.Message($"[弹道扩展] 已标记炭疽污染：{t.LabelShort} ({t.ThingID})。");
            return true;
        }

        public void Decontaminate(Thing t)
        {
            if (t == null) return;
            if (contaminated.Remove(t))
            {
                Log.Message($"[弹道扩展] 炭疽污染已清除：{t.LabelShort} ({t.ThingID})。");
            }
        }

        public override void MapComponentTick()
        {
            base.MapComponentTick();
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
                if (IsContaminated(carried)) ExposePawn(p, carried);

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
                List<Thing> all = map.listerThings.AllThings;
                for (int i = 0; i < all.Count; i++)
                {
                    if (!(all[i] is Corpse corpse)) continue;
                    Pawn inner = corpse.InnerPawn;
                    if (inner == null || corpse.Destroyed) continue;
                    HediffDef anthrax = DefDatabase<HediffDef>.GetNamedSilentFail("FBX_Hediff_Anthrax");
                    HediffDef of = DefDatabase<HediffDef>.GetNamedSilentFail("FBX_Hediff_OrganFailure");
                    bool infected = (anthrax != null && inner.health != null && inner.health.hediffSet.HasHediff(anthrax))
                                 || (of != null && inner.health != null && inner.health.hediffSet.HasHediff(of));
                    if (infected && !IsContaminated(corpse)) Contaminate(corpse);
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

        private void ExposePawn(Pawn p, Thing source)
        {
            if (p == null || p.Dead || p.RaceProps.IsMechanoid || p.health?.hediffSet == null) return;
            HediffDef anthrax = DefDatabase<HediffDef>.GetNamedSilentFail("FBX_Hediff_Anthrax");
            if (anthrax == null || p.health.hediffSet.HasHediff(anthrax)) return;

            float resist = BioChemHelper.GetGasProtection(p);
            if (resist >= 0.99f) return;
            if (!Rand.Chance(Mathf.Clamp01(0.65f * (1f - resist)))) return;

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
            if (p?.health?.hediffSet == null || p.Dead) return false;
            HediffDef anthrax = DefDatabase<HediffDef>.GetNamedSilentFail("FBX_Hediff_Anthrax");
            return anthrax != null && p.health.hediffSet.HasHediff(anthrax);
        }

        public static void TryInfectAnthrax(Pawn p)
        {
            if (p?.health?.hediffSet == null || p.Dead || p.RaceProps.IsMechanoid) return;
            HediffDef anthrax = DefDatabase<HediffDef>.GetNamedSilentFail("FBX_Hediff_Anthrax");
            if (anthrax == null) return;
            Hediff h = p.health.hediffSet.GetFirstHediffOfDef(anthrax);
            if (h == null)
            {
                h = p.health.AddHediff(anthrax);
                if (h != null) h.Severity = 0.05f;
            }
            HediffDef incubation = DefDatabase<HediffDef>.GetNamedSilentFail("FBX_Hediff_AnthraxIncubation");
            if (h != null && h.Severity < 0.25f && incubation != null && !p.health.hediffSet.HasHediff(incubation))
            {
                Hediff inc = p.health.AddHediff(incubation);
                if (inc != null) inc.Severity = 0.20f;
            }
        }

        public static void AddAnthraxExposure(Pawn p, float addSeverity)
        {
            if (p?.health?.hediffSet == null || p.Dead || p.RaceProps.IsMechanoid || addSeverity <= 0f) return;
            HediffDef anthrax = DefDatabase<HediffDef>.GetNamedSilentFail("FBX_Hediff_Anthrax");
            if (anthrax == null) return;
            Hediff h = p.health.hediffSet.GetFirstHediffOfDef(anthrax);
            if (h == null)
            {
                TryInfectAnthrax(p);
                h = p.health.hediffSet.GetFirstHediffOfDef(anthrax);
            }
            if (h != null)
            {
                h.Severity = Mathf.Min(1.0f, h.Severity + addSeverity);
            }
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

        private static int lastIndex = -1;
        private static float lastPlayTime = -9999f;

        public static bool PlayMissileStrikeMusic()
        {
            FBXSettings settings = FBExpandedMod.Settings;
            if (settings == null || !settings.missileStrikeMusicEnabled) return false;
            try
            {
                MusicManagerPlay mm = Find.MusicManagerPlay;
                if (mm == null) return false;
                if (mm.IsPlaying && mm.CurrentSong != null && mm.CurrentSong.defName.StartsWith("FBX_Song_")) return false;
                if (Time.time - lastPlayTime < 90f) return false;

                SongDef chosen = null;
                for (int attempt = 0; attempt < SongDefNames.Length; attempt++)
                {
                    int idx = Rand.Range(0, SongDefNames.Length);
                    if (SongDefNames.Length > 1 && idx == lastIndex) continue;
                    SongDef def = DefDatabase<SongDef>.GetNamedSilentFail(SongDefNames[idx]);
                    if (def != null && def.clip != null)
                    {
                        chosen = def;
                        lastIndex = idx;
                        break;
                    }
                }
                if (chosen == null || chosen.clip == null) return false;

                mm.ForcePlaySong(chosen, false);
                lastPlayTime = Time.time;
                Log.Message($"[弹道扩展] 导弹袭击事件音乐：{chosen.defName}（{chosen.clip.length:F0}s）。");
                return true;
            }
            catch (Exception ex)
            {
                Log.Warning("[弹道扩展] 导弹袭击音乐播放失败：" + ex);
                return false;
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

            Log.Message($"[弹道扩展] v6 初始化完成：DoStage钩子={doStageHooks}，穿墙钩子={wallHooks}，ITab钩子={uiHooks}，音乐钩子={musicHooks}，弹头映射数={WarheadDefScaler.EffectToDefName.Count}。");
        }

        private static bool IsManagedMarker(string marker)
        {
            return marker == "FBX_ChemGasCloud"
                || marker == "FBX_BioAerosolCloud"
                || marker == "FBX_NukeWeatherTrigger"
                || marker == "FBX_NukeTacticalTrigger";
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
            if (__instance == null || __instance.Destroyed || __instance.Map == null) return;
            MapComponent_AnthraxContamination comp = MapComponent_AnthraxContamination.Get(__instance.Map);
            if (comp == null || !comp.IsContaminated(__instance)) return;
            string tag = "FBX_Anthrax_ContaminatedTag".Translate().ToString();
            __result = string.IsNullOrEmpty(__result) ? tag : __result + "\n" + tag;
        }

        public static void IncomingMissileArrived_Postfix(Map map)
        {
            if (map == null || !map.IsPlayerHome) return;
            FBXMusic.PlayMissileStrikeMusic();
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
