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
            var one = Singleton<Player>.I;
            if (step is 7 or 11 or 12)
            {
                // Nobody else is about, and nobody dies.
                one.invincible = true;
                foreach (var other in Singleton<AIManager>.I.sosigs.ToArray()) if (other && other != Brute.Body && other.gameObject.activeSelf) other.gameObject.SetActive(false);
            }
            if (Time.unscaledTime < at || step == 9) return;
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
                step = 11; at = 0;
            }
            else if (step == 11)
            {
                // A charge and a flight, each once at somebody who stands still and once at somebody who steps aside.
                AccessTools.Field(typeof(Player), "_currentHealth").SetValue(one, 100f);
                if (round == 4) { step = 8; return; }
                bool flies = round > 1;
                NavMesh.SamplePosition(one.Head.position + Vector3.down * 1.8f, out var stand, 2, NavMesh.AllAreas);
                var dice = new System.Random(round + 40 + tries);
                for (int i = 0; i < 1500; i++)
                {
                    if (!NavMesh.SamplePosition(stand.position + new Vector3(dice.Next(-20, 21), dice.Next(-1, 2), dice.Next(-20, 21)), out var from, 1, NavMesh.AllAreas)) continue;
                    var gap = Vector3.ProjectOnPlane(stand.position - from.position, Vector3.up);
                    if (gap.magnitude is < 9 or > 20 || Mathf.Abs(stand.position.y - from.position.y) > 1 || NavMesh.Raycast(from.position, stand.position, out _, NavMesh.AllAreas) || !RaidBots.Straight(from.position, stand.position)) continue;
                    if (flies && RaidBots.Climb(from.position, stand.position) > 0) continue;
                    aside = stand.position + Quaternion.Euler(0, 90, 0) * gap.normalized * 1.8f;
                    if (NavMesh.Raycast(stand.position, aside, out _, NavMesh.AllAreas)) continue;
                    var was = Brute.Body.transform.position;
                    Brute.Body.brain.Locomotor.nav.Warp(from.position);
                    Brute.Body.body.Teleport(was, from.position);
                    var f = Brute.Fury;
                    f.State = RaidBots.Rage.Hunt; f.StunnedUntil = 0; f.ReadyAt = flies ? float.MaxValue : 0; f.WishUntil = flies ? Time.timeSinceLevelLoad + 20 : -99;
                    landed = f.Landed; charges = f.Charges; flights = f.Flights; stepped = false; line = gap.normalized; began = Time.unscaledTime; step = 12; at = 0;
                    Debug.Log($"[BossTrial] round {round}: {(flies ? "a flight" : "a charge")} over {gap.magnitude:F0} m{(round % 2 == 1 ? ", and I step aside" : "")}");
                    return;
                }
                if (++tries > homes.Length) { End("FAIL no straight way for round " + round); return; }
                one.Teleport(homes[tries % homes.Length] + Vector3.up * .05f, Vector3.forward);
                at = Time.unscaledTime + 2;
            }
            else if (step == 12)
            {
                AccessTools.Field(typeof(Player), "_currentHealth").SetValue(one, 100f);
                var f = Brute.Fury; bool flies = round > 1, dodges = round % 2 == 1;
                var to = Vector3.ProjectOnPlane(one.Head.position - Brute.Body.transform.position, Vector3.up);
                bool goes = f.State == RaidBots.Rage.Charge && f.Runs || f.Dives;
                if (goes && Time.unscaledTime > next) { next = Time.unscaledTime + .2f; Debug.Log($"[BossTrial] {f.State} {to.magnitude:F1} m to go, off the line {Vector3.ProjectOnPlane(to, line).magnitude:F1} m, speed {Brute.Body.brain.Locomotor.nav.velocity.magnitude:F1}"); }
                if (goes && dodges && !stepped && to.magnitude < 6) { stepped = true; one.Teleport(aside + Vector3.up * .05f, -line); }
                if (f.State == RaidBots.Rage.Breathe && (f.Charges > charges || f.Flights > flights))
                {
                    bool hit = f.Landed > landed;
                    Debug.Log($"[BossTrial] {(hit != dodges && (flies ? f.Flights == flights + 1 : f.Charges == charges + 1) ? "PASS" : "FAIL")} round {round}: hit={hit} stepped={stepped} charges+{f.Charges - charges} flights+{f.Flights - flights} next charge in {f.ReadyAt - Time.timeSinceLevelLoad:F1} s");
                    round++; step = 11; at = Time.unscaledTime + 3;
                }
                else if (Time.unscaledTime > began + 15) { Debug.Log($"[BossTrial] FAIL round {round}: state={f.State} charges+{f.Charges - charges} flights+{f.Flights - flights}"); round++; step = 11; at = 0; }
            }
            else End($"PASS done, {BotVoice.Said} lines said: {string.Join(" ", BotVoice.Heard)}");
        }

        // A rule for every test: the headset is six feet above the floor.
        private static void SixFeet(Player __instance)
        {
            var head = __instance.Head;
            if (head && __instance.Playspace) head.position = new Vector3(head.position.x, __instance.Playspace.position.y + 1.83f, head.position.z);
        }

        private float dazed, began, next;
        private int over, hitsBefore, round, tries, landed, charges, flights;
        private bool stepped;
        private Vector3 aside, line;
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
