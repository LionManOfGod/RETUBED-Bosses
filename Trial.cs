#if TRIAL
using System;
using System.Linq;
using Footlong;
using Footlong.AI;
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
                panel.GoToFacility(new FacilityRun.Config { mode = mode.RefId, campaign = road.RefId, isMultiLevelRun = !dive,
                    singleLevel = dive ? ContentLoadManager.GetAssetsOfType<FacilityLevel>().First(x => x.RefId.ToString() == prefix + "FacilityLevel/FLevel_Bunker5_Stilts").RefId : default, randomizeSeed = false, seed = -2000510018, loadout = free.RefId }, mode);
                step = 1;
                at = Time.unscaledTime + 10;
                return;
            }
            if (Time.unscaledTime > at + 200) { End("FAIL at step " + step + " with squads " + string.Join(", ", RunSquads.Bots.Select(b => b.Squad + " " + b.Members.Count + " " + b.State))); return; }
            if (step == 1)
            {
                if (off) { End("FAIL the squads are off"); return; }
                if (dive ? !RunSquads.Bots.Any(b => b.Squad == RaidBots.Kind.Stalker && b.Complete) : RunSquads.Bots.Count < 5 || !RunSquads.Bots.All(b => b.Complete)) return;
                int shirts = RunSquads.Bots.SelectMany(b => b.Members).Where(m => m.Body).Sum(m => m.Body.GetComponentsInChildren<SosigSkinner>(true).Count(BotGear.IsShirt));
                Debug.Log($"[BossTrial] PASS {string.Join(", ", RunSquads.Bots.Select(b => b.Squad + " " + b.Members.Count))}, shirts {shirts}, recordings {VoiceBank.Count}");
                var brute = RunSquads.Bots.First(b => b.Squad == RaidBots.Kind.Stalker).Members[1].Body.transform.position;
                for (int i = 0; i < 24; i++)
                    if (NavMesh.SamplePosition(brute + Quaternion.Euler(0, i * 15, 0) * Vector3.forward * (8 - i / 4f), out var floor, 1.5f, NavMesh.AllAreas))
                    { one.Teleport(floor.position + Vector3.up * .05f, Vector3.ProjectOnPlane(brute - floor.position, Vector3.up)); break; }
                foreach (var other in RunSquads.Bots.SelectMany(b => b.Members)) if (other.Body && other.Alive && other != Brute) other.Body.body.Die(default);
                homes = RunSquads.Bots.Where(b => b.Squad != RaidBots.Kind.Stalker).SelectMany(b => b.Members).Where(m => m.Body).Select(m => m.Body.transform.position).ToArray();
                health = one.CurrentHealth;
                if (dive) { var ground = NavMesh.CalculateTriangulation().vertices; var dice = new System.Random(3); homes = Enumerable.Range(0, 30).Select(i => ground[dice.Next(ground.Length)]).ToArray(); step = 10; at = Time.unscaledTime + 1; return; }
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
                Picture("berserker");
                Brute.Body.body.Concuss(8);
                dazed = Time.timeSinceLevelLoad;
                at = Time.unscaledTime + .1f;
            }
            else if (step == 3)
            {
                // His next punch would end the run.
                AccessTools.Field(typeof(Player), "_currentHealth").SetValue(one, 100f);
                if (Brute.Body.body.Concussed) return;
                Debug.Log($"[BossTrial] {(Time.timeSinceLevelLoad - dazed is > 1.8f and < 2.4f ? "PASS" : "FAIL")} an 8 second daze took {Time.timeSinceLevelLoad - dazed:F1} s. punches={Brute.Fury.Punches} state={Brute.Fury.State}");
                // The torpedo, from as far away as there is a way.
                NavMesh.SamplePosition(Brute.Body.transform.position, out var from, 2, NavMesh.AllAreas);
                float far = 0; var best = from.position; var road = new NavMeshPath();
                // Where another squad began is surely inside the level.
                foreach (var home in homes)
                {
                    if (!NavMesh.SamplePosition(home, out var spot, 1.5f, NavMesh.AllAreas) || !NavMesh.CalculatePath(from.position, spot.position, NavMesh.AllAreas, road) || road.status != NavMeshPathStatus.PathComplete) continue;
                    float length = 0; for (int k = 1; k < road.corners.Length; k++) length += (road.corners[k] - road.corners[k - 1]).magnitude;
                    if (length > far && length < 120) { far = length; best = spot.position; }
                }
                one.Teleport(best + Vector3.up * .05f, Vector3.forward);
                AccessTools.Field(typeof(Player), "_currentHealth").SetValue(one, 100f);
                hitsBefore = Brute.Fury.Hits;
                Brute.Fury.WishUntil = Time.timeSinceLevelLoad + 30;
                Debug.Log($"[BossTrial] torpedo over {far:F0} m of way, {(best - from.position).magnitude:F0} m apart");
                step = 4;
                began = Time.unscaledTime;
            }
            else if (step == 4)
            {
                if (!Brute.Body || !Brute.Body.locomotor.nav) { End("FAIL he or the level is gone"); return; }
                var b = Brute.Body.body; var f = Brute.Fury;
                float speed = Brute.Body.locomotor.nav.velocity.magnitude;
                if (f.State == RaidBots.Rage.Torpedo && Time.unscaledTime > next)
                {
                    next = Time.unscaledTime + .15f;
                    Debug.Log($"[BossTrial] fly speed {speed:F1} body {Vector3.Angle(b.links[3].transform.position - b.links[0].transform.position, Vector3.up):F0} degrees, chest {b.links[2].transform.position.y - Brute.Body.transform.position.y:F2} m up, {(one.Head.position - b.links[2].transform.position).magnitude:F1} m to go");
                }
                fastest = Mathf.Max(fastest, speed);
                screamed |= BotVoice.Screams;
                // Where nobody looks the game draws nothing, so the picture waits until he is near.
                if (over == 0 && f.State == RaidBots.Rage.Torpedo && speed > 18 && (one.Head.position - b.links[2].transform.position).magnitude < 7) { over++; Picture("fly"); }
                if (began > 0 && f.Hits > hitsBefore)
                {
                    Debug.Log($"[BossTrial] {(Mathf.Abs(one.CurrentHealth - (100 - RaidBots.FlyDamage)) < 1.5f ? "PASS" : "FAIL")} the torpedo hit after {Time.unscaledTime - began:F1} s: health {one.CurrentHealth:F0}, top speed {fastest:F1}");
                    Debug.Log($"[BossTrial] {(!BotVoice.Screams && BotVoice.Impacts == 2 && screamed ? "PASS" : "FAIL")} the scream was heard={screamed} and goes on={BotVoice.Screams}, impacts={BotVoice.Impacts}");
                    step = 5; at = Time.unscaledTime + 1.2f;
                }
                // Guards shoot here too.
                else AccessTools.Field(typeof(Player), "_currentHealth").SetValue(one, 100f);
                if (step == 4 && Time.unscaledTime > began + 40) End($"FAIL no hit. flights={f.Flights} state={f.State} fastest={fastest:F1}");
            }
            else if (step == 5)
            {
                Debug.Log($"[BossTrial] after it: {Brute.Fury.State}, body {Vector3.Angle(Brute.Body.body.links[3].transform.position - Brute.Body.body.links[0].transform.position, Vector3.up):F0} degrees");
                step = 8;
            }
            else if (step == 10)
            {
                // The dive, on Stilts: from place to place until there is a lot of air around the player.
                if (place > 0)
                {
                    var eye = one.Head.position; float high = 0; Vector3 a = default; int spots = 0;
                    NavMesh.SamplePosition(eye + Vector3.down * 1.8f, out var stand, 2, NavMesh.AllAreas);
                    var dice = new System.Random(place);
                    for (int i = 0; i < 500; i++)
                    {
                        if (!NavMesh.SamplePosition(stand.position + new Vector3(dice.Next(-28, 29), dice.Next(-8, 9), dice.Next(-28, 29)), out var from, 2, NavMesh.AllAreas)) continue;
                        spots++;
                        float h = RaidBots.Climb(from.position, stand.position);
                        if (h > high) { high = h; a = from.position; }
                    }
                    float up = Physics.Raycast(eye, Vector3.up, out var roof, 200, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? roof.distance : -1;
                    Debug.Log($"[BossTrial] place {place}: ceiling {up:F1} m over the head, {spots} spots, best climb {high:F1} m from {(a - stand.position).magnitude:F0} m away");
                    if (high >= 4.5f || place == homes.Length && high > 0)
                    {
                        var was = Brute.Body.transform.position;
                        Brute.Body.brain.Locomotor.nav.Warp(a);
                        Brute.Body.body.Teleport(was, a);
                        hitsBefore = Brute.Fury.Hits;
                        Brute.Fury.WishUntil = Time.timeSinceLevelLoad + 20;
                        over = 1; step = 6; began = Time.unscaledTime; at = 0;
                        return;
                    }
                }
                AccessTools.Field(typeof(Player), "_currentHealth").SetValue(one, 100f);
                if (place >= homes.Length) { End("FAIL no open air anywhere"); return; }
                one.Teleport(homes[place++] + Vector3.up * .05f, Vector3.forward);
                at = Time.unscaledTime + 2;
            }
            else if (step == 6)
            {
                var b = Brute.Body.body; var f = Brute.Fury;
                if (f.Dives && Time.unscaledTime > next)
                {
                    next = Time.unscaledTime + .1f;
                    Debug.Log($"[BossTrial] dive chest {b.links[2].transform.position.y - f.From.y:F1} m above the start, body {Vector3.Angle(b.links[3].transform.position - b.links[0].transform.position, Vector3.up):F0} degrees, {(one.Head.position - b.links[2].transform.position).magnitude:F1} m to go");
                }
                float share = f.Dives ? (Time.timeSinceLevelLoad - f.DivesAt) / f.Lasts : 0;
                if (share > .3f && over == 1) { over++; Picture("climb"); }
                if (share > .75f && over == 2) { over++; Picture("dive"); }
                if (f.Hits > hitsBefore)
                {
                    Debug.Log($"[BossTrial] {(f.Dove > 0 && Mathf.Abs(one.CurrentHealth - 20) < 1.5f ? "PASS" : "FAIL")} the dive: health {one.CurrentHealth:F0}, dives {f.Dove}, screams={BotVoice.Screams}");
                    step = 7; began = Time.unscaledTime;
                    AccessTools.Field(typeof(Player), "_currentHealth").SetValue(one, 100f);
                }
                else AccessTools.Field(typeof(Player), "_currentHealth").SetValue(one, 100f);
                if (step == 6 && Time.unscaledTime > began + 25) End($"FAIL no dive hit. dives={f.Dove} state={f.State}");
            }
            else if (step == 7)
            {
                AccessTools.Field(typeof(Player), "_currentHealth").SetValue(one, 100f);
                if (Time.unscaledTime < began + 5) return;
                var legs = Brute.Body.brain.Locomotor.nav;
                Debug.Log($"[BossTrial] {(legs.isOnNavMesh && legs.updatePosition ? "PASS" : "FAIL")} back on the floor: {Brute.Fury.State}, alive={Brute.Alive}, punches since {Brute.Fury.Punches}, charges {Brute.Fury.Charges}, control={Brute.Body.body.FullyInControl}, chest {Brute.Body.body.links[2].transform.position.y - Brute.Body.transform.position.y:F1} m up");
                step = 8;
            }
            else End($"PASS done, {BotVoice.Said} lines said: {string.Join(" ", BotVoice.Heard)}");
        }

        // A rule for every test: the headset is six feet above the floor.
        private static void SixFeet(Player __instance)
        {
            var head = __instance.Head;
            if (head && __instance.Playspace) head.position = new Vector3(head.position.x, __instance.Playspace.position.y + 1.83f, head.position.z);
        }

        private float dazed, began, next, fastest;
        private int over, hitsBefore;
        private bool screamed;
        private int place;
        private readonly bool dive = Environment.GetEnvironmentVariable("BOSSES_TRIAL_DIVE") == "1";
        private Vector3[] homes;
        private static RaidBots.Bot Brute => RunSquads.Bots.First(b => b.Squad == RaidBots.Kind.Stalker).Members[1];
        private static void Picture(string name)
        {
            var body = Brute.Body.body;
            var chest = body.links[2].transform;
            Debug.Log($"[BossTrial] chest={body.links[2].surfaceMaterial.Def?.name} wears={string.Join(",", body.wearing.Select(w => w.name))}");
            for (int i = 0; i < 3; i++)
            {
                var eye = new GameObject("Trial eye").AddComponent<Camera>();
                eye.CopyFrom(Camera.main);
                eye.stereoTargetEye = StereoTargetEyeMask.None;
                eye.fieldOfView = 60; eye.nearClipPlane = .05f; eye.cullingMask = ~0;
                eye.transform.position = chest.position + Quaternion.Euler(0, i * 120 + 25, 0) * Vector3.ProjectOnPlane(chest.forward, Vector3.up).normalized * 2.4f + Vector3.up * .1f;
                eye.transform.LookAt(chest.position + Vector3.up * .05f);
                var lamp = eye.gameObject.AddComponent<Light>(); lamp.type = LightType.Point; lamp.range = 6; lamp.intensity = 3;
                var film = new RenderTexture(900, 900, 24); eye.targetTexture = film; eye.Render();
                RenderTexture.active = film; var shot = new Texture2D(900, 900, TextureFormat.RGB24, false); shot.ReadPixels(new Rect(0, 0, 900, 900), 0, 0); shot.Apply(); RenderTexture.active = null;
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(Application.persistentDataPath, "..", name + i + ".png"), shot.EncodeToPNG());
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
