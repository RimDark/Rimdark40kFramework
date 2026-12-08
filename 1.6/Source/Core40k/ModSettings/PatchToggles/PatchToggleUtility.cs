using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using Verse;

namespace Core40k;

public static class PatchToggleUtility
{
    private static readonly Dictionary<ModContentPack, List<PatchOperationToggleBase>> togglesByPack = new();

    private static Dictionary<string, bool> legacyOptionStates;

    private static Core40kMod CoreMod => LoadedModManager.GetMod<Core40kMod>();

    private static Core40kModSettings CoreSettings => CoreMod?.Settings as Core40kModSettings;

    public static bool IsEnabled(PatchOperationToggle toggle)
    {
        var settings = CoreSettings;
        if (settings == null || toggle.id.NullOrEmpty())
        {
            return toggle.defaultValue;
        }

        if (settings.patchToggles.TryGetValue(toggle.id, out var value))
        {
            return value;
        }

        //First time this option is seen: take over what the player chose on the VEF pages, if anything.
        if (TryGetLegacyValue(toggle, out value))
        {
            settings.patchToggles[toggle.id] = value;
            return value;
        }

        return toggle.defaultValue;
    }

    public static void SetEnabled(PatchOperationToggle toggle, bool value, bool save = true)
    {
        var settings = CoreSettings;
        if (settings == null || toggle.id.NullOrEmpty())
        {
            return;
        }

        //Stored even when it equals the default, so an old VEF choice is not imported again.
        settings.patchToggles[toggle.id] = value;

        if (save)
        {
            Save();
        }
    }

    //The window may belong to another mod, so its closing would not save the framework's settings.
    public static void Save()
    {
        CoreMod?.WriteSettings();
    }

    //Only top-level operations of a mod's patch files are listed.
    public static void Register(ModContentPack pack, List<PatchOperation> patches)
    {
        if (pack == null || patches == null)
        {
            return;
        }

        var toggles = patches.OfType<PatchOperationToggleBase>().Where(t => t.Listable).ToList();
        //A later reload can come back empty; keep what was recorded then.
        if (toggles.Count > 0 || !togglesByPack.ContainsKey(pack))
        {
            togglesByPack[pack] = toggles;
        }
    }

    public static List<PatchOperationToggleBase> TogglesFor(ModContentPack pack)
    {
        return pack != null && togglesByPack.TryGetValue(pack, out var toggles) ? toggles : [];
    }

    //Mods without a CoreMod settings window of their own; the framework's window lists their toggles.
    public static List<ModContentPack> PacksWithoutOwnWindow()
    {
        var withWindow = LoadedModManager.ModHandles.OfType<CoreMod>().Select(m => m.Content).ToHashSet();
        return LoadedModManager.RunningModsListForReading
            .Where(pack => !withWindow.Contains(pack) && TogglesFor(pack).Count > 0)
            .ToList();
    }

    private static bool TryGetLegacyValue(PatchOperationToggle toggle, out bool value)
    {
        //ModSettingsFramework options used the same ids.
        legacyOptionStates ??= ReadModSettingsFrameworkStates();
        if (legacyOptionStates.TryGetValue(toggle.id, out value))
        {
            return true;
        }

        if (!toggle.legacyVefLabel.NullOrEmpty())
        {
            try
            {
                //VEF keys its toggable sequences by label without spaces.
                var vefToggles = VEF.VFEGlobal.settings?.toggablePatch;
                if (vefToggles != null && vefToggles.TryGetValue(toggle.legacyVefLabel.Replace(" ", ""), out value))
                {
                    return true;
                }
            }
            catch (Exception)
            {
                //No usable VEF settings; fall back to the default.
            }
        }

        value = false;
        return false;
    }

    //Read straight from the file: its assembly is not referenced, and its page may never have loaded.
    private static Dictionary<string, bool> ReadModSettingsFrameworkStates()
    {
        var result = new Dictionary<string, bool>();
        try
        {
            var path = Path.Combine(GenFilePaths.ConfigFolderPath, "ModSettingsFrameworkMod_Settings.xml");
            if (!File.Exists(path))
            {
                return result;
            }

            var doc = new XmlDocument();
            doc.Load(path);
            foreach (XmlNode states in doc.SelectNodes("//patchOperationStates"))
            {
                var keys = states.SelectNodes("keys/li");
                var values = states.SelectNodes("values/li");
                if (keys == null || values == null)
                {
                    continue;
                }

                for (var i = 0; i < keys.Count && i < values.Count; i++)
                {
                    if (bool.TryParse(values[i].InnerText, out var state))
                    {
                        result[keys[i].InnerText] = state;
                    }
                }
            }
        }
        catch (Exception e)
        {
            Log.Warning("[RimDark Framework] Could not read old VEF patch options: " + e.Message);
        }

        return result;
    }
}
