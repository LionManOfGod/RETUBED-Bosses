#if TRIAL
using System;
using System.Linq;
using Footlong;
using Footlong.Content;
using HarmonyLib;
using UnityEngine;
using UnityEngine.AI;

namespace RetubedBosses
{
    // One run by itself, in a test build only.
    public sealed partial class Plugin
    {
        private int step;
        private float at, health, slowest;
        private void Trial()
        {
            if (Time.unscaledTime < at || step == 9) return;
            var one = Singleton<Player>.I;
            if (step == 0)
            {
                var panel = FindFirstObjectByType<FacilityPanel>(FindObjectsInactive.Include);
                if (!panel || !one || !one.Head) return;
                Application.runInBackground = true;
                if (at == 0) new Harmony("lionmanofgod.bosses.trial").Patch(AccessTools.Method(typeof(Player), "Update_TorsoTransform"), prefix: new HarmonyMethod(typeof(Plugin), nameof(SixFeet)));
                if (at == 0) { at = Time.unscaledTime + 15; return; }
                Config.SaveOnConfigSet = false;
                RunSquads.TrialOdds(100, 100);
                const string prefix = "extref://footlong.base/";
                panel.GoToCampaignScreen();
                var mode = ContentLoadManager.GetAssetsOfType<FacilityGameMode>().Single(x => x.RefId.ToString() == prefix + "FacilityGameMode/FGM_Campaign");
                var road = ContentLoadManager.GetAssetsOfType<FacilityCampaign>().Single(x => x.RefId.ToString() == prefix + "FCampaign_Main");
                var free = mode.GetLoadouts().First(x => x.GetAsset() is { paid: false } item && item.IsUnlocked()).GetAsset();
                var screen = (FacilityCampaignScreen)AccessTools.Field(typeof(FacilityPanel), "_currentScreen").GetValue(panel);
                AccessTools.Field(typeof(FacilityCampaignScreen), "_loadout").SetValue(screen, free);
                AccessTools.Field(typeof(FacilityCampaignScreen), "_campaign").SetValue(screen, road);
                panel.GoToFacility(new FacilityRun.Config { mode = mode.RefId, campaign = road.RefId, isMultiLevelRun = true, randomizeSeed = false, seed = -2000510018, loadout = free.RefId }, mode);
                step = 1;
                at = Time.unscaledTime + 10;
                return;
            }
            if (Time.unscaledTime > at + 200) { End("FAIL at step " + step + " with squads " + string.Join(", ", RunSquads.Bots.Select(b => b.Squad + " " + b.Members.Count + " " + b.State))); return; }
            if (step == 1)
            {
                if (off) { End("FAIL the squads are off"); return; }
                if (RunSquads.Bots.Count < 5 || !RunSquads.Bots.All(b => b.Complete)) return;
                int shirts = RunSquads.Bots.SelectMany(b => b.Members).Where(m => m.Body).Sum(m => m.Body.GetComponentsInChildren<SosigSkinner>(true).Count(BotGear.IsShirt));
                Debug.Log($"[BossTrial] PASS {string.Join(", ", RunSquads.Bots.Select(b => b.Squad + " " + b.Members.Count))}, shirts {shirts}, recordings {VoiceBank.Count}");
                var brute = RunSquads.Bots.First(b => b.Squad == RaidBots.Kind.Stalker).Members[1].Body.transform.position;
                for (int i = 0; i < 24; i++)
                    if (NavMesh.SamplePosition(brute + Quaternion.Euler(0, i * 15, 0) * Vector3.forward * (8 - i / 4f), out var floor, 1.5f, NavMesh.AllAreas))
                    { one.Teleport(floor.position + Vector3.up * .05f, Vector3.ProjectOnPlane(brute - floor.position, Vector3.up)); break; }
                foreach (var other in RunSquads.Bots.SelectMany(b => b.Members)) if (other.Body && other.Alive && other != Brute) other.Body.body.Die(default);
                health = one.CurrentHealth;
                Debug.Log($"[BossTrial] {(one.Head.position.y - one.Playspace.position.y is > 1.8f and < 1.86f ? "PASS" : "FAIL")} the headset is {one.Head.position.y - one.Playspace.position.y:F2} m above the floor");
                step = 2;
                at = Time.unscaledTime + 1;
            }
            else if (step == 2)
            {
                slowest = Mathf.Max(slowest, one.CharacterController.Velocity.magnitude);
                if (one.CurrentHealth >= health || slowest < 5) return;
                Debug.Log($"[BossTrial] PASS hurt from {health} to {one.CurrentHealth}, thrown at {slowest:F1} m/s, {BotVoice.Said} lines said");
                step = 3;
                Picture();
                Brute.Body.body.Concuss(8);
                dazed = Time.timeSinceLevelLoad;
                at = Time.unscaledTime + .1f;
            }
            else if (step == 3)
            {
                if (Brute.Body.body.Concussed) return;
                Debug.Log($"[BossTrial] {(Time.timeSinceLevelLoad - dazed is > 1.8f and < 2.4f ? "PASS" : "FAIL")} an 8 second daze took {Time.timeSinceLevelLoad - dazed:F1} s. punches={Brute.Fury.Punches} state={Brute.Fury.State}");
                step = 4;
                at = Time.unscaledTime + 6;
            }
            else End($"PASS done, {BotVoice.Said} lines said: {string.Join(" ", BotVoice.Heard)}");
        }

        // A rule for every test: the headset is six feet above the floor.
        private static void SixFeet(Player __instance)
        {
            var head = __instance.Head;
            if (head && __instance.Playspace) head.position = new Vector3(head.position.x, __instance.Playspace.position.y + 1.83f, head.position.z);
        }

        private float dazed;
        private static RaidBots.Bot Brute => RunSquads.Bots.First(b => b.Squad == RaidBots.Kind.Stalker).Members[1];
        private static void Picture()
        {
            var body = Brute.Body.body;
            var chest = body.links[2].transform;
            Debug.Log($"[BossTrial] chest={body.links[2].surfaceMaterial.Def?.name} wears={string.Join(",", body.wearing.Select(w => w.name))}");
            for (int i = 0; i < 2; i++)
            {
                var eye = new GameObject("Trial eye").AddComponent<Camera>();
                eye.CopyFrom(Camera.main);
                eye.stereoTargetEye = StereoTargetEyeMask.None;
                eye.fieldOfView = 60; eye.nearClipPlane = .05f; eye.cullingMask = ~0;
                eye.transform.position = chest.position + Quaternion.Euler(0, i * 140 + 20, 0) * Vector3.ProjectOnPlane(chest.forward, Vector3.up).normalized * 1.5f + Vector3.up * .15f;
                eye.transform.LookAt(chest.position + Vector3.up * .05f);
                var lamp = eye.gameObject.AddComponent<Light>(); lamp.type = LightType.Point; lamp.range = 6; lamp.intensity = 3;
                var film = new RenderTexture(900, 900, 24); eye.targetTexture = film; eye.Render();
                RenderTexture.active = film; var shot = new Texture2D(900, 900, TextureFormat.RGB24, false); shot.ReadPixels(new Rect(0, 0, 900, 900), 0, 0); shot.Apply(); RenderTexture.active = null;
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(Application.persistentDataPath, "..", "berserker" + i + ".png"), shot.EncodeToPNG());
                eye.targetTexture = null; Destroy(eye.gameObject);
            }
            Debug.Log("[BossTrial] pictures in " + Application.persistentDataPath);
        }

        private void End(string what)
        {
            step = 9;
            Debug.Log("[BossTrial] " + what);
            Application.Quit(what.StartsWith("PASS") ? 0 : 1);
        }
    }
}
#endif
