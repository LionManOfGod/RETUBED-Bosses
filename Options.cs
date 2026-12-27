using BepInEx.Configuration;
using UnityEngine;
using ConfigPage = Footlong.VendOS.ConfiguR.ConfiguR;

namespace RetubedBosses
{
    // A page in the game's options screen.
    internal static class Options
    {
        private const string Key = "lionmanofgod.bosses";

        internal static void Open() => ConfigPage.PortPagesRequested += Add;

        private static void Add(ConfigPage page)
        {
            if (page.PortTabs.ContainsKey(Key)) return;
            page.PortAddPage(Key, "Bosses");
            var power = page.PortAddRow(Key, page.PortTogglePrefab);
            power.SetValues("Bosses", "Off", "On", () => RunSquads.On.Value ? 1 : 0);
            power.OnChange.AddListener(value => RunSquads.On.Value = value);
            for (int i = 0; i < RunSquads.Bosses.Length; i++) Slide(page, $"Level {i + 1} {RunSquads.Bosses[i].Name} (%)", RunSquads.Chances[i]);
            Slide(page, "Additional squads (100 = usual, %)", RunSquads.Others);
        }

        private static void Slide(ConfigPage page, string label, ConfigEntry<int> setting)
        {
            int Snap(float value) => Mathf.Clamp(Mathf.RoundToInt(value / 5) * 5, 0, 100);
            var row = page.PortAddRow(Key, page.PortFreeSliderPrefab);
            var slider = row.GetComponentInChildren<UnityEngine.UI.Slider>(true);
            slider.wholeNumbers = true;
            row.RoundToInt = true;
            row.SetOptions(label, 0, 100, () => Snap(setting.Value));
            // The number beside it only follows a change.
            slider.SetValueWithoutNotify(slider.value == 0 ? 100 : 0);
            slider.value = Snap(setting.Value);
            row.OnChange.AddListener(value =>
            {
                int now = Snap(value);
                if (setting.Value != now) setting.Value = now;
                if (slider.value != now) slider.value = now;
            });
        }
    }
}
