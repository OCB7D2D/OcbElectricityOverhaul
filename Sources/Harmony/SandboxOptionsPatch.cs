using HarmonyLib;
using OCB;
using SandboxOptions;
using System;
using System.Collections.Generic;
using SandboxOption = SandboxOptions.SandboxOptions;
using IntegerOption = SandboxOptions.SandboxOptionInt;

public static class SandboxOptionsPatch
{
    // These IDs and the value ordering are part of the shared-code format.
    const int FirstOption = 600;
    const int LastOption = 609;
    const string Category = "Power";
    public const string MigrationPreference = "ElectricitySandboxVersion";

    [ThreadStatic]
    static Dictionary<EnumGamePrefs, object> loadedPreferences;

    public static void Init()
    {
        var manager = SandboxOptionManager.Current;
        if (!manager.IsInit) return;
        RegisterOptions(manager);

        // Native startup reads user presets before mods register their option IDs.
        foreach (var preset in manager.SandboxPresets)
        {
            if (!preset.IsUserPreset) continue;
            string path = System.IO.Path.Combine(GameIO.GetUserGameDataDir(), "Presets", preset.Name + ".xml");
            using (var stream = SdFile.OpenRead(path))
            {
                var restored = manager.LoadPreset(new XmlFile(stream));
                if (restored == null)
                    throw new System.IO.InvalidDataException("Could not reload sandbox preset: " + path);
                preset.PresetValues.Clear();
                foreach (var entry in restored.PresetValues)
                    preset.PresetValues.Add(entry.Key, entry.Value);
            }
        }
    }

    static EnumGamePrefs Preference(string name)
    {
        return (EnumGamePrefs)CustomGamePrefsPatch.Name2Int[name];
    }

    static IEnumerable<BaseSandboxOption> PowerOptions(SandboxOptionManager manager)
    {
        for (int id = FirstOption; id <= LastOption; ++id)
            yield return manager.SandboxOptionsDict[(SandboxOption)id];
    }

    public static void RegisterOptions(SandboxOptionManager manager)
    {
        for (int id = FirstOption; id <= LastOption; ++id)
            if (manager.SandboxOptionsDict.ContainsKey((SandboxOption)id))
                throw new InvalidOperationException("Electricity Overhaul sandbox option ID already in use: " + id);

        AddInteger(manager, 600, "DegradationFactor", ElectricityUtils.DegradationFactorDefault,
            new[] { 0, 5, 10, 20, 30, 40, 50, 60, 70, 80, 90, 100, 125, 150, 175, 200, 250, 300, 500, 1000 }, "goPercentFormat");
        AddOption(manager, new SandboxOptionBoolean((SandboxOption)601, "PreferFuelOverBattery",
            Category, "YesNo", ElectricityUtils.PreferFuelOverBatteryDefault));
        AddInteger(manager, 602, "BatteryPowerPerUse", ElectricityUtils.BatteryPowerPerUseDefault,
            new[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 15, 20, 25, 30, 35, 40, 45, 50, 60, 70, 80, 90, 100, 125 });
        AddInteger(manager, 603, "FuelPowerPerUse", ElectricityUtils.FuelPowerPerUseDefault,
            new[] { 1, 5, 10, 15, 25, 50, 75, 100, 200, 300, 400, 500, 750, 1000, 1250, 1500, 2000, 3000, 4000, 5000, 7500, 11250 });
        int[] powerValues = { 1, 2, 3, 4, 5, 10, 15, 20, 25, 30, 35, 40, 45, 50, 60, 70, 80, 90, 100, 125 };
        AddInteger(manager, 604, "PowerPerPanel", ElectricityUtils.PowerPerPanelDefault, powerValues, "goPowerFormat");
        AddInteger(manager, 605, "PowerPerEngine", ElectricityUtils.PowerPerEngineDefault, powerValues, "goPowerFormat");
        AddInteger(manager, 606, "PowerPerBattery", ElectricityUtils.PowerPerBatteryDefault, powerValues, "goPowerFormat");
        AddInteger(manager, 607, "MinPowerForCharging", ElectricityUtils.MinPowerForChargingDefault,
            new[] { 0, 1, 2, 3, 4, 5, 10, 15, 20, 25, 30, 35, 40, 45, 50, 60, 70, 80, 90 }, "goPowerFormat");
        int[] chargeValues = { 10, 20, 30, 40, 50, 60, 70, 80, 90, 100, 110, 120, 130, 140, 150, 160, 170, 180, 190, 200 };
        AddInteger(manager, 608, "BatteryChargePercentFull", ElectricityUtils.BatteryChargePercentFullDefault, chargeValues, "goPercentFormat");
        AddInteger(manager, 609, "BatteryChargePercentEmpty", ElectricityUtils.BatteryChargePercentEmptyDefault, chargeValues, "goPercentFormat");

        var categories = manager.OptionsByCategory;
        var power = categories.dict[Category];
        categories.list.Remove(power);
        categories.list.Insert(categories.list.IndexOf(categories.dict["Misc"]), power);
    }

    static void AddInteger(SandboxOptionManager manager, int id, string name, int defaultValue,
        int[] values, string format = null)
    {
        string valueSet = "OcbElectricity" + name;
        manager.ValueSets.Add(valueSet, new SandboxOptionValueSetInt
        {
            IntValues = values,
            DisplayFormat = format
        });
        AddOption(manager, new IntegerOption((SandboxOption)id, name, Category, valueSet, defaultValue));
    }

    static void AddOption(SandboxOptionManager manager, BaseSandboxOption option)
    {
        option.OverrideOptionName = "go" + option.OptionName;
        option.OverrideDescriptionName = "go" + option.OptionName + "Desc";
        option.SetToDefault();
        if (option.GetValueSet().GetValueCount() > 26 || option.GetDefaultIndex() < 0)
            throw new InvalidOperationException("Invalid Electricity Overhaul sandbox values: " + option.OptionName);
        manager.AddSandboxOption(option);
    }

    static SandboxOptionPreset ReadPreset(SandboxOptionManager manager, string code)
    {
        var preset = new SandboxOptionPreset();
        if (!string.IsNullOrEmpty(code) && !manager.LoadOptionsFromCode(code, preset))
            throw new FormatException("Could not read Electricity Overhaul sandbox settings: " + code);
        return preset;
    }

    public static void MigratePreferences(Dictionary<EnumGamePrefs, object> values)
    {
        if (values.TryGetValue(Preference(MigrationPreference), out object version) && (int)version >= 1)
            return;

        var manager = SandboxOptionManager.Current;
        var preset = ReadPreset(manager, GamePrefs.GetString(EnumGamePrefs.SandboxCode));
        foreach (var option in PowerOptions(manager))
            if (preset.PresetValues.ContainsKey(option.Option))
                return;

        bool changed = false;
        foreach (var option in PowerOptions(manager))
        {
            if (!values.TryGetValue(Preference(option.OptionName), out object value)) continue;
            int index = option.OptionType == BaseSandboxOption.OptionTypes.Bool
                ? option.ValueOptions.GetBoolIndex((bool)value)
                : option.ValueOptions.GetIntIndex((int)value);
            if (index < 0)
                throw new InvalidOperationException("Cannot migrate Electricity Overhaul setting " +
                    option.OptionName + "=" + value + ": not a selectable sandbox value.");
            if (index == option.GetDefaultIndex()) continue;
            preset.PresetValues.Add(option.Option, index);
            changed = true;
        }
        if (!changed) return;

        GamePrefs.Set(EnumGamePrefs.SandboxCode, preset.SandboxCode);
        GamePrefs.Set(EnumGamePrefs.SandboxPreset, SandboxOptionManager.CustomPresetName);
        Log.Out("[OcbElectricityOverhaul] Migrated Electricity Overhaul world settings to Sandbox Power options");
    }

    [HarmonyPatch(typeof(SandboxOptionManager), "SetupOptions")]
    class SetupOptions
    {
        static void Postfix(SandboxOptionManager __instance)
        {
            RegisterOptions(__instance);
        }
    }

    // Use the native code on both server startup and client sandbox-stat updates.
    // Dedicated-server misc.xml overrides are applied later, as before.
    [HarmonyPatch(typeof(SandboxOptionManager), "LoadOptionsFromCode", new[] { typeof(string) })]
    class LoadOptionsFromCode
    {
        static void Postfix(SandboxOptionManager __instance)
        {
            foreach (var option in PowerOptions(__instance))
                GamePrefs.SetObject(Preference(option.OptionName), option.GetValue());
        }
    }

    [HarmonyPatch(typeof(GamePrefs), "Load", new[] { typeof(string) })]
    class LoadPreferences
    {
        static void Prefix(out Dictionary<EnumGamePrefs, object> __state)
        {
            __state = loadedPreferences;
            loadedPreferences = new Dictionary<EnumGamePrefs, object>();
        }

        static void Postfix(Dictionary<EnumGamePrefs, object> __state)
        {
            var values = loadedPreferences;
            loadedPreferences = __state;
            if (values.Count != 0) MigratePreferences(values);
        }

        static Exception Finalizer(Dictionary<EnumGamePrefs, object> __state, Exception __exception)
        {
            loadedPreferences = __state;
            return __exception;
        }
    }

    [HarmonyPatch(typeof(GamePrefs), "SetObjectInternal")]
    class CaptureLoadedPreferences
    {
        static void Postfix(EnumGamePrefs _eProperty, object _value)
        {
            if (loadedPreferences != null && CustomGamePrefsPatch.Int2Name.ContainsKey((int)_eProperty))
                loadedPreferences[_eProperty] = _value;
        }
    }

    [HarmonyPatch(typeof(GamePrefs), "Save", new[] { typeof(string), typeof(List<EnumGamePrefs>) })]
    class SavePreferences
    {
        static void Prefix(List<EnumGamePrefs> prefsToSave)
        {
            if (!prefsToSave.Contains(EnumGamePrefs.SandboxCode) || !prefsToSave.Contains(EnumGamePrefs.SandboxPreset)) return;

            var manager = SandboxOptionManager.Current;
            var preset = ReadPreset(manager, GamePrefs.GetString(EnumGamePrefs.SandboxCode));
            foreach (var option in PowerOptions(manager))
            {
                int index = preset.PresetValues.TryGetValue(option.Option, out int selected)
                    ? selected : option.GetDefaultIndex();
                if (!option.ValueOptions.GetValue(index, out object value))
                    throw new InvalidOperationException("Invalid Electricity Overhaul sandbox selection: " + option.OptionName);
                var preference = Preference(option.OptionName);
                GamePrefs.SetObject(preference, value);
                if (!prefsToSave.Contains(preference)) prefsToSave.Add(preference);
            }
            // Old SDF keys survive native saves. Mark migration even for an all-default code.
            var marker = Preference(MigrationPreference);
            GamePrefs.Set(marker, 1);
            if (!prefsToSave.Contains(marker)) prefsToSave.Add(marker);
        }
    }
}
