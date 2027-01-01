#if TRIAL
using System;
using System.Collections.Generic;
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
        private Vector3 doorsFrom, doorsTo;
        private int doorsWant, smashed;
        private bool shot, again;
        private readonly bool team = System.Environment.GetEnvironmentVariable("BOSSES_TRIAL_TEAM") == "1";
        private int crew, calls, flanks, sweeps;
        private float tell;
        private string jobs = "";
        private static void Catalog()
        {
            foreach (var item in ItemDb.GetAllItems().Concat(ContentLoadManager.GetAssetsOfType<ItemDef>()).Where(i => i).Distinct())
            {
                string kinds = string.Join(" ", item.GetAllProperties()?.Where(p => p != null).Select(p => p.GetType().Name.Replace("Item", "").Replace("Def", "")) ?? new string[0]);
                string n = item.name;
                bool firearm = kinds.Contains("Firearm") || kinds.Contains("Round");
                if (!firearm || kinds.Contains("Melee")) Debug.Log($"[Catalog] {n} | {kinds} | {item.MassGrams:F0} g {item.Bounds.size}");
            }
            foreach (var b in RunSquads.Bots.SelectMany(b => b.Members)) if (b.Body)
                foreach (var worn in b.Body.body.wearing) if (worn && worn.storages != null) foreach (var place in worn.storages)
                    Debug.Log($"[Catalog] {b.Name} {worn.name} holds {place.GetType().Name} {(place is GridStorage grid ? grid.name + " " + AccessTools.Field(typeof(GridStorage), "size")?.GetValue(grid) : "")}");
        }
        private static IEnumerable<RaidBots> Squads() => RunSquads.Bots.Where(b => b.Squad != RaidBots.Kind.Stalker);
        private void Jobs(RaidBots squad, float now)
        {
            foreach (var m in squad.Members.Where(m => m.Alive)) if (m.Job != RaidBots.Job.None && !jobs.Contains(m.Number + ":" + m.Job)) jobs += m.Number + ":" + m.Job + " ";
            if (now < tell) return;
            tell = now + 3;
            var one = Singleton<Player>.I;
            Debug.Log("[BossTrial]   " + string.Join(", ", squad.Members.Where(m => m.Alive).Select(m => $"{m.Number} {m.Job} sees={m.Body.brain.HasMainThreat} {(m.Body.transform.position - one.Head.position).magnitude:F0} m")));
        }
        private System.Random places = new System.Random(5);
        private readonly bool together = Environment.GetEnvironmentVariable("BOSSES_TRIAL_CREW") == "1";
        private int near, looked, moved, thawedThen;
        private bool thawSaid;
        private Vector3 frozenAt;
        private float frozen, farthest, crewEnd, crewMove;
        private readonly bool fresh = Environment.GetEnvironmentVariable("BOSSES_TRIAL_NEW") == "1";
        private Sosig Beside(SosigProfile kind, Vector3 at, Vector3 look, bool still, bool civilian)
        {
            var one = Singleton<AIManager>.I.SpawnSosig(kind, at, Quaternion.LookRotation(look), AIManager.Team.Hostile, true, 78);
            one.brain.neutralSecurity = civilian;
            one.brain.enabled = !still;
            return one;
        }
        private void Alone(params Sosig[] stay)
        {
            foreach (var other in Singleton<AIManager>.I.sosigs.ToArray()) if (other && other.gameObject.activeSelf != stay.Contains(other)) other.gameObject.SetActive(stay.Contains(other));
        }
        private static void Say(bool good, string what) => Debug.Log($"[BossTrial] {(good ? "PASS" : "FAIL")} {what}");

        // The Berserker's way back out of the abyss, as single pictures of a film.
        private readonly bool film = Environment.GetEnvironmentVariable("BOSSES_TRIAL_FILM") == "1";
        private System.Collections.IEnumerator Film(Player one)
        {
            one.invincible = true;
            Say(one.Head.position.y - one.Playspace.position.y is > 1.8f and < 1.86f, $"the headset is {one.Head.position.y - one.Playspace.position.y:F2} m up");
            var bot = Brute;
            foreach (var other in RunSquads.Bots.SelectMany(b => b.Members).ToArray()) if (other != bot && other.Alive && other.Body) other.Body.gameObject.SetActive(false);
            var all = NavMesh.CalculateTriangulation().vertices;
            Vector3 rim = default, way = default, eye = default; bool found = false;
            for (int i = 0; i < 20000 && !found; i++)
            {
                if (!NavMesh.FindClosestEdge(all[places.Next(all.Length)], out var edge, NavMesh.AllAreas)) continue;
                way = -Vector3.ProjectOnPlane(edge.normal, Vector3.up).normalized; rim = edge.position;
                if (way == Vector3.zero || Physics.Raycast(rim + way * 2.2f + Vector3.up * 1.4f, Vector3.down, 40, ~0, QueryTriggerInteraction.Ignore) || Physics.Raycast(rim + Vector3.up * 1.4f - way, way, 5, ~0, QueryTriggerInteraction.Ignore)
                    || Physics.Raycast(rim + Vector3.up, Vector3.up, 6.5f, ~0, QueryTriggerInteraction.Ignore) || NavMesh.Raycast(rim - way * .5f, rim - way * 5, out _, NavMesh.AllAreas)) continue;
                foreach (int s in new[] { 1, -1 })
                {
                    eye = rim + Vector3.Cross(Vector3.up, way) * s * 4.5f - way * 2f + Vector3.up * 2.2f;
                    if (Physics.CheckSphere(eye, .3f) || Physics.Linecast(eye, rim + way * 1.5f + Vector3.up * 4) || Physics.Linecast(eye, rim + way * 1.5f) || Physics.Linecast(eye, rim - way * 3 + Vector3.up) || Physics.SphereCast(eye, .6f, rim + way * 1.5f + Vector3.up * 2 - eye, out _, 5) || Physics.Linecast(eye, rim - way * 5 + Vector3.up * 1.2f) || Physics.CheckSphere(rim - way * 2.5f + (eye - rim) * .3f + Vector3.up * 1.2f, 1) || Physics.SphereCast(eye, .6f, rim - way + Vector3.up - eye, out _, 4)
                        // Something to see behind him.
                        || new[] { 0f, 1.5f, 3f, 5f }.Any(h => !Physics.Raycast(eye, rim + way * 1.5f + Vector3.up * h - eye, 25))) continue;
                    found = true; break;
                }
            }
            if (!found) { End("FAIL no edge to film"); yield break; }
            one.Teleport(rim - way * 5 + Vector3.up * .05f, way);
            bot.Body.gameObject.SetActive(true);
            yield return new WaitForSeconds(1);
            bot.Body.brain.Locomotor.nav.Warp(rim - way * 1);
            bot.Body.body.Teleport(bot.Body.body.CoreLink.transform.position, rim - way + Vector3.up);
            yield return new WaitForSeconds(1.2f);
            var cam = new GameObject("Trial eye").AddComponent<Camera>();
            cam.CopyFrom(Camera.main); cam.stereoTargetEye = StereoTargetEyeMask.None; cam.fieldOfView = 55; cam.nearClipPlane = .05f; cam.cullingMask = ~0; cam.enabled = false;
            cam.transform.position = eye; cam.transform.LookAt(rim + Vector3.up * 1.8f);
            var lamp = new GameObject("Trial lamp").AddComponent<Light>(); lamp.type = LightType.Point; lamp.range = 9; lamp.intensity = 5;
            var looks = rim + Vector3.up * 1.5f;
            var roll = new RenderTexture(640, 480, 24); cam.targetTexture = roll; var shot = new Texture2D(640, 480, TextureFormat.RGB24, false);
            Time.captureFramerate = 25;
            bot.Fury.Safe = rim - way * 1.2f;
            bot.Body.transform.position = rim - way;
            bot.Mates.TrialReturn(bot);
            for (int n = 0; n < 235; n++)
            {
                yield return new WaitForEndOfFrame();
                foreach (var skin in bot.Body.GetComponentsInChildren<SosigSkinner>(true)) { skin.GetComponent<Renderer>().forceRenderingOff = false; AccessTools.Method(typeof(SosigSkinner), "LateUpdate").Invoke(skin, null); }
                var core = bot.Body.body.CoreLink.transform.position;
                if (n % 30 == 0) Debug.Log($"[BossTrial] frame {n}: core {core - rim} root {bot.Body.transform.position - rim} state {bot.Body.body.BodyState} speed {bot.Body.body.CoreLink.rigidbody.velocity.magnitude:F1} still {bot.Body.body.CoreLink.rigidbody.isKinematic} aims {bot.Fury.To - rim} player {one.Head.position - rim}");
                looks = Vector3.Lerp(looks, new Vector3(core.x, Mathf.Max(core.y, rim.y - .5f), core.z), .25f);
                cam.transform.LookAt(looks); lamp.transform.position = core + (eye - core).normalized * 1.8f + Vector3.up;
                cam.Render(); RenderTexture.active = roll; shot.ReadPixels(new Rect(0, 0, 640, 480), 0, 0); shot.Apply(); RenderTexture.active = null;
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(Application.persistentDataPath, "..", $"spin{n:D3}.png"), shot.EncodeToPNG());
            }
            Debug.Log("[BossTrial] pictures in " + Application.persistentDataPath);
            Say(bot.Body.body.FullyInControl, "he is up again after the stun");
            float drift = Vector3.ProjectOnPlane(bot.Body.body.CoreLink.transform.position - bot.Fury.To, Vector3.up).magnitude;
            Say(SlamBoom.Shown != "", $"exploded: {SlamBoom.Shown}, {SlamBoom.Booms}");
            Say(drift < 1.6f, $"he lay {drift:F1} m from where he came down");
            // Once more, and the player walks on at 2.5 m/s, slower than anybody runs.
            Vector3 start = rim - way * 5, walk = default; float room = 0;
            for (int i = 0; i < 36; i++)
            {
                var to = Quaternion.Euler(0, i * 10, 0) * way;
                float free = NavMesh.Raycast(start, start + to * 14, out var stop, NavMesh.AllAreas) ? stop.distance : 14;
                if (free > room) { room = free; walk = to; }
            }
            // No punch in between, or he aims at where the punch threw the player.
            bot.Fury.StunnedUntil = Time.timeSinceLevelLoad + 3;
            yield return new WaitForSeconds(1.5f);
            one.Teleport(start + Vector3.up * .05f, walk);
            yield return new WaitForSeconds(.5f);
            bot.Fury.Safe = rim - way * 1.2f;
            int slams = RaidBots.Slams, met = RaidBots.SlamHits + RaidBots.SpinHits;
            float went = 0, rose = Time.timeSinceLevelLoad;
            bot.Mates.TrialReturn(bot);
            while (RaidBots.Slams == slams && Time.timeSinceLevelLoad < rose + 9)
            {
                if (Time.timeSinceLevelLoad > rose + 1.45f && went < room - 1) { went += 2.5f * Time.deltaTime; one.Teleport(start + walk * went + Vector3.up * .05f, walk); }
                if (Time.frameCount % 30 == 0) Debug.Log($"[BossTrial] walk {Time.timeSinceLevelLoad - rose:F2}: player {one.Head.position - rim} aims {bot.Fury.To - rim}");
                yield return null;
            }
            Say(RaidBots.Slams > slams && RaidBots.SlamHits + RaidBots.SpinHits == met, $"a player who walked {went:F1} m of {room:F1} was not hit, slam after {Time.timeSinceLevelLoad - rose:F1} s");
            End("PASS filmed");
        }

        // The Stalker, the Sniper and the Berserker step aside when a gun points at them, and never in a charge or a shot.
        private readonly bool steps = Environment.GetEnvironmentVariable("BOSSES_TRIAL_DODGE") == "1";
        private System.Collections.IEnumerator Steps(Player one)
        {
            one.invincible = true;
            Say(one.Head.position.y - one.Playspace.position.y is > 1.8f and < 1.86f, $"the headset is {one.Head.position.y - one.Playspace.position.y:F2} m up");
            foreach (var h in new[] { one.LeftInteractionHand, one.RightInteractionHand })
                foreach (var (name, count) in new[] { ("velocitySamples", h.velocityEstimator.velocityAverageFrames), ("angularVelocitySamples", h.velocityEstimator.angularVelocityAverageFrames) })
                { var field = AccessTools.Field(typeof(VelocityEstimator), name); if (field.GetValue(h.velocityEstimator) == null) field.SetValue(h.velocityEstimator, new Vector3[count]); }
            var fx = Singleton<AIManager>.I.StatEffects;
            foreach (var (n, c) in new[] { ("worst aim", fx.aimMinPrecision), ("best aim", fx.aimMaxPrecision), ("steadies", fx.aimImprovementSpeed), ("loses", fx.aimDeterioration), ("delay", fx.reactionDelayReflex), ("handling", fx.gunHandlingSpeed), ("dodge", fx.dodgeAmount), ("speed", fx.movementSpeed) })
                Debug.Log($"[BossTrial] curve {n}: {string.Join(" ", Enumerable.Range(0, 12).Select(i => c.Get(i).ToString("F3")))}");
            foreach (var n in new[] { "aimNoiseFrequency", "aimSpeed" }) Debug.Log($"[BossTrial] curve {n}: {AccessTools.Field(typeof(SosigHands), n)?.GetValue(RunSquads.Bots[0].Members[0].Body.hands)}");
            var hand = one.RightInteractionHand;
            var def = ItemDb.GetAllItems().Concat(ContentLoadManager.GetAssetsOfType<ItemDef>()).First(i => i && i.name.Contains("M1911A1") && i.HasProperty<ItemFirearmDef>());
            var item = Items.SpawnItem(def, hand.transform.position, Quaternion.identity);
            yield return new WaitForSecondsRealtime(.5f);
            var gun = item.GetComponentInChildren<FirearmBase>();
            hand.ForceGrab(item.GetComponent<Interactable>());
            yield return new WaitForSecondsRealtime(1);
            Say(hand.IsHoldingSomething, "a gun is in the hand: " + def.name);
            var squad = RunSquads.Bots.First(b => b.Squad == RaidBots.Kind.Stalker);
            var done = new List<string>(); RaidBots.Bot who = null; Vector3 last = default, began = default, dir = default; float until = 0, most = 0;
            RaidBots.Stepped = (bot, doing) => { if (bot != who) return; done.Add(doing + (bot.Fury != null ? "/" + bot.Fury.State : "")); began = bot.Body.transform.position; until = Time.timeSinceLevelLoad + .5f; dir = Vector3.Cross(Vector3.up, Vector3.ProjectOnPlane(one.Head.position - began, Vector3.up).normalized); };
            bool Open(Vector3 a, Vector3 b) => !Physics.Raycast(a, b - a, (b - a).magnitude - .6f, LayerMask.GetMask("Default", "Environment"), QueryTriggerInteraction.Ignore) && !Singleton<AIManager>.I.EnvironmentLineCast(a, b);
            foreach (var bot in squad.Members.ToArray())
                foreach (bool points in new[] { true, false })
                {
                    if (!bot.Alive) { Say(false, bot.Name + " is dead"); continue; }
                    who = bot; done.Clear(); most = 0; int seen = 0, aimedAt = 0, frames = 0; float fast = 0, low = 0, spotted = -1, reacts = -1; var before = bot.Body.transform.position; bool fled = true; float markAt = 0; bool bent = false; float steady = 0; Vector3 mark = default; int moving = 0, shotsBefore = bot.Mind.Sprayed, back = bot.Mind.Covered; float lost = 99, close = 0; string states = "";
                    bool hunted = !points && bot.Fury == null && bot.Scope == null; RaidBots.KnifeOdds = 0; float end = Time.unscaledTime + (points ? 35 : hunted ? 70 : 15);
                    while (Time.unscaledTime < end && bot.Alive)
                    {
                        Alone(bot.Body);
                        // They know where I am.
                        foreach (var prey in RaidBots.Preys()) squad.TrialSpot(prey.Id);
                        var chest = bot.Body.body.CoreLink.transform.position;
                        bool open = Open(one.Head.position, chest); float away = (chest - one.Head.position).magnitude;
                        lost = open && away > 4 ? 0 : lost + Time.unscaledDeltaTime;
                        if (lost > (hunted ? 12 : 1))
                        {
                            lost = 0;
                            for (int i = 0; i < 80; i++)
                            {
                                var want = bot.Body.transform.position + Quaternion.Euler(0, places.Next(360), 0) * Vector3.forward * Mathf.Lerp(6, bot.Scope != null ? 24 : 14, (float)places.NextDouble());
                                if (!NavMesh.SamplePosition(want, out var spot, 1, NavMesh.AllAreas) || (spot.position - bot.Body.transform.position).magnitude < 5 || !Open(spot.position + Vector3.up * 1.83f, chest)) continue;
                                one.Teleport(spot.position + Vector3.up * .05f, Vector3.ProjectOnPlane(chest - spot.position, Vector3.up) * (hunted ? -1 : 1)); break;
                            }
                        }
                        // The real gun in the real hand. It points at him, or straight up behind the player.
                        var muzzle = gun.GetBarrel(0).muzzle;
                        var aim = points ? chest - muzzle.position : Vector3.up * 2 - Vector3.ProjectOnPlane(chest - muzzle.position, Vector3.up).normalized;
                        var turn = Quaternion.FromToRotation(muzzle.forward, aim) * item.transform.rotation;
                        item.transform.rotation = turn; if (item.TryGetComponent<Rigidbody>(out var rb)) rb.rotation = turn;
                        var arms = AISystem.EM.GetComponentData<ArmedComp>(one.AIEntity);
                        frames++; if (open) seen++; if (arms.IsAimingFirearmAt(chest, 45)) aimedAt++;
                        string state = bot.Fury != null ? bot.Fury.State.ToString() : bot.Scope != null ? bot.Scope.Why : squad.Hunting.ToString();
                        if (state != null && !states.Contains(state)) states += state + " ";
                        var place = bot.Body.transform.position; if (Time.deltaTime > 0 && Time.timeSinceLevelLoad > until && (place - before).magnitude < 1) { // Ground covered in half a second, in one posture and with no jump in between.
                            if (bot.Mind.Crouch != bent || (place - before).magnitude > .6f || Time.timeSinceLevelLoad < until) { markAt = 0; bent = bot.Mind.Crouch; steady = Time.timeSinceLevelLoad + .4f; }
                            if (Time.timeSinceLevelLoad < steady) markAt = 0; else if (markAt == 0) { markAt = Time.timeSinceLevelLoad; mark = place; }
                            else if (Time.timeSinceLevelLoad > markAt + .5f) { float v = (place - mark).magnitude / (Time.timeSinceLevelLoad - markAt); if (bent && bot.Body.body.BodyPose == SosigBody.EBodyPose.Crouching) low = Mathf.Max(low, v); fast = Mathf.Max(fast, v); markAt = 0; } } before = place; if (bot.Mind.Spray != null && bot.Mind.Crouch && bot.Mind.Sprayed > shotsBefore && bot.Body.brain.Locomotor.nav.velocity.magnitude > 2) moving++; shotsBefore = bot.Mind.Sprayed;
                        if (bot.Fury == null && bot.Scope == null)
                        {
                            bool flees = squad.Hunting == RaidBots.Hunt.Flee, looks = away > 6 && Time.timeSinceLevelLoad > bot.SlashAt + 3 && (bool)AccessTools.Method(typeof(RaidBots), "Watches").Invoke(null, new object[] { new RaidBots.Prey { Eye = one.Head.position, Look = one.Head.forward }, bot.Body.body.HeadLink.transform.position });
                            if (flees && !fled && spotted >= 0) { float took = Time.timeSinceLevelLoad - spotted; reacts = Mathf.Max(reacts, took); Debug.Log($"[BossTrial]   ran {took:F2} s after a look, {away:F0} m away, frame {Time.deltaTime:F3} s"); }
                            fled = flees; spotted = !flees && looks ? spotted < 0 ? Time.timeSinceLevelLoad : spotted : -1;
                        }
                        if (Time.timeSinceLevelLoad < until) most = Mathf.Max(most, Mathf.Abs(Vector3.Dot(bot.Body.transform.position - began, dir)));
                        yield return null;
                    }
                    string what = $"{bot.Name}, gun {(points ? "on him" : "away")}: {done.Count} steps in {(points ? 35 : hunted ? 70 : 15)} s, up to {most:F1} m aside, while: {string.Join(", ", done.GroupBy(d => d).Select(g => g.Key + " x" + g.Count()))}. In sight {100 * seen / Mathf.Max(1, frames)}%, aimed at {100 * aimedAt / Mathf.Max(1, frames)}%, states: {states}fastest {fast:F1} m/s, crouched {low:F1}, of {bot.Body.brain.Locomotor.nav.speed:F1}, {moving} shots while sneaking, {bot.Mind.Covered - back} while running away{(reacts < 0 ? "" : $", ran {reacts:F2} s after being looked at")}";
                    if (hunted) Say(moving > 0 && low is > 4.5f and < 5.3f, $"the Stalker, behind a player who looks away: {moving} shots while he sneaks, {low:F1} m/s");
                    Say(points ? done.Count > 0 && most > .5f && !done.Any(d => d.Contains("Charge") || d.Contains("Torpedo") || d.Contains("aims") || d.Contains("Follow")) : done.Count == 0, what);
                }
            // Up on a block that he cannot walk onto, he has to jump.
            foreach (var bot in RunSquads.Bots.SelectMany(b => b.Members).Where(m => m.Alive && m.Fury != null).ToArray())
                foreach (float high in new[] { 1.1f, 2.2f })
                {
                    bot.Body.gameObject.SetActive(true);
                    GameObject block = null;
                    var by = bot.Body.transform.position;
                    for (int i = 0; i < 6000 && !block; i++)
                    {
                        // Too narrow where he is: somewhere else in the level.
                        if (i > 0 && i % 200 == 0)
                        {
                            var floor = NavMesh.CalculateTriangulation().vertices;
                            by = floor[places.Next(floor.Length)];
                            bot.Body.brain.Locomotor.nav.Warp(by);
                            bot.Body.body.Teleport(bot.Body.body.CoreLink.transform.position, by + Vector3.up);
                        }
                        if (!NavMesh.SamplePosition(by + Quaternion.Euler(0, places.Next(360), 0) * Vector3.forward * Mathf.Lerp(3, 9, (float)places.NextDouble()), out var spot, 1, NavMesh.AllAreas) || Physics.CheckBox(spot.position + Vector3.up * (high / 2 + 1.3f), new Vector3(.5f, high / 2 + .9f, .5f)) || !Open(spot.position + Vector3.up * 1.2f, by + Vector3.up * 1.2f)) continue;
                        block = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        block.transform.position = spot.position + Vector3.up * high / 2;
                        block.transform.localScale = new Vector3(.9f, high, .9f);
                    }
                    if (!block) { Say(false, "no place for a block"); continue; }
                    int jumps = RaidBots.Leaps, hits = RaidBots.LeapHits;
                    float since = Time.unscaledTime;
                    while (Time.unscaledTime < since + 25 && RaidBots.LeapHits == hits && bot.Alive)
                    {
                        Alone(bot.Body);
                        foreach (var prey in RaidBots.Preys()) bot.Mates.TrialSpot(prey.Id);
                        one.Teleport(block.transform.position + Vector3.up * (high / 2 + .02f), Vector3.ProjectOnPlane(bot.Body.transform.position - block.transform.position, Vector3.up));
                        yield return null;
                    }
                    Say(RaidBots.LeapHits > hits, $"the Berserker and a player {high:F1} m up: {RaidBots.Leaps - jumps} jumps, {RaidBots.LeapHits - hits} hits after {Time.unscaledTime - since:F1} s, eyes {one.Head.position.y - block.transform.position.y - high / 2:F2} m above the block");
                    UnityEngine.Object.Destroy(block);
                    yield return new WaitForSeconds(4);
                }
            // At a railing or an edge with a drop behind it, and back up when it was deep.
            foreach (var pack in RunSquads.Bots.ToArray())
                foreach (var bot in pack.Members.Where(m => m.Alive && m.Fury != null).ToArray())
                {
                    var f = bot.Fury;
                    var edges = new System.Collections.Generic.List<(Vector3 From, Vector3 Way, float Deep, bool Rail)>();
                    var all = NavMesh.CalculateTriangulation().vertices;
                    for (int i = 0; i < 6000 && edges.Count < 40 && all.Length > 0; i++)
                    {
                        if (!NavMesh.FindClosestEdge(all[places.Next(all.Length)] + new Vector3((float)places.NextDouble() - .5f, 0, (float)places.NextDouble() - .5f), out var rim, NavMesh.AllAreas)) continue;
                        var way = -Vector3.ProjectOnPlane(rim.normal, Vector3.up).normalized;
                        if (way == Vector3.zero || !NavMesh.SamplePosition(rim.position - way * 6, out var from, .5f, NavMesh.AllAreas) || NavMesh.Raycast(from.position, rim.position - way * .4f, out _, NavMesh.AllAreas)) continue;
                        if (Physics.Raycast(rim.position + Vector3.up * 1.45f - way, way, 4, ~0, QueryTriggerInteraction.Ignore)) continue;
                        bool ground = Physics.Raycast(rim.position + way * 2.2f + Vector3.up * 1.4f, Vector3.down, out var below, 60, ~0, QueryTriggerInteraction.Ignore);
                        float deep = ground ? rim.position.y - below.point.y : 99;
                        if (deep < 2 || edges.Any(e => (e.From - from.position).sqrMagnitude < 9)) continue;
                        edges.Add((from.position, way, deep, Physics.Raycast(rim.position + Vector3.up * .7f - way, way, 4, ~0, QueryTriggerInteraction.Ignore)));
                    }
                    Debug.Log($"[BossTrial] edges: {edges.Count}, with a railing {edges.Count(e => e.Rail)}, deeper than 6 m {edges.Count(e => e.Deep > 6)}");
                    foreach (var (from, way, deep, rail) in edges.Where(e => e.Rail).OrderByDescending(e => e.Deep).Take(2).Concat(edges.Where(e => !e.Rail).OrderByDescending(e => e.Deep).Take(1))
                        .Concat(edges.Where(e => !e.Rail).OrderByDescending(e => e.Deep).Skip(1).Take(2).Select(e => (e.From, e.Way, e.Deep, true))).ToArray())
                    {
                        Say(bot.Alive, "the Berserker lives");
                        if (!bot.Alive) break;
                        // Few levels have one where I need it.
                        GameObject bar = null;
                        if (rail && !Physics.Raycast(from + Vector3.up * .7f, way, 8, ~0, QueryTriggerInteraction.Ignore))
                        {
                            bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                            bar.name = "Trial railing";
                            bar.transform.SetPositionAndRotation(from + way * 6 + Vector3.up * .5f, Quaternion.LookRotation(way));
                            bar.transform.localScale = new Vector3(4, 1, .08f);
                        }
                        bot.Body.gameObject.SetActive(true);
                        one.Teleport(from - way * 2, way);
                        yield return new WaitForSeconds(1);
                        bot.Body.brain.Locomotor.nav.Warp(from);
                        bot.Body.body.Teleport(bot.Body.body.CoreLink.transform.position, from + Vector3.up);
                        yield return new WaitForSeconds(.5f);
                        int over = RaidBots.Tumbles, rises = RaidBots.Rises, slams = RaidBots.Slams, hits = RaidBots.SlamHits + RaidBots.SpinHits;
                        float health = one.CurrentHealth;
                        float full = bot.Body.body.Mustard, since = Time.unscaledTime, low = 99, fell = -1, up = -1;
                        one.SetHealth(one.MaxHealth);
                        pack.TrialCharge(bot, way);
                        float again = Time.unscaledTime + 4;
                        while (Time.unscaledTime < since + 20 && bot.Alive)
                        {
                            // He can choose to jump at the player instead.
                            if (fell < 0 && Time.unscaledTime > again)
                            {
                                again += 4;
                                bot.Body.brain.Locomotor.nav.Warp(from);
                                bot.Body.body.Teleport(bot.Body.body.CoreLink.transform.position, from + Vector3.up);
                                pack.TrialCharge(bot, way);
                            }
                            Alone(bot.Body);
                            if (RaidBots.Tumbles > over && fell < 0) fell = Time.unscaledTime;
                            low = Mathf.Min(low, bot.Body.body.CoreLink.transform.position.y - from.y);
                            if (fell > 0 && (RaidBots.Rises == rises || RaidBots.Slams > slams) && bot.Body.body.FullyInControl && Time.unscaledTime > f.StunnedUntil - Time.timeSinceLevelLoad + Time.unscaledTime) { up = Time.unscaledTime - fell; break; }
                            yield return null;
                        }
                        bool came = RaidBots.Slams > slams;
                        Say(fell > 0 && bot.Alive && up > 0 && RaidBots.Rises - rises < 2 && (low > -6 ? up >= 3.4f : came), $"the Berserker at {(rail ? "a railing" : "an edge")} {deep:F0} m high: over={RaidBots.Tumbles - over} lowest {low:F1} m, back={RaidBots.Rises - rises} slams={RaidBots.Slams - slams} thrown={RaidBots.SlamHits + RaidBots.SpinHits - hits} spun={RaidBots.SpinHits} health of the player {health:F0} to {one.CurrentHealth:F0}, up again after {up:F1} s, health {full:F0} to {bot.Body.body.Mustard:F0}, state {f.State}");
                        yield return new WaitForSeconds(2);
                        if (bar) Destroy(bar);
                    }
                }
            // How fast the Timmies really fire, near and far.
            foreach (var bot in RunSquads.Bots.First(b => b.Squad == RaidBots.Kind.Timmy).Members.ToArray())
            {
                if (!bot.Alive || !bot.Held) { Say(false, bot.Name + " has no gun"); continue; }
                bot.Body.gameObject.SetActive(true);
                one.SetHealth(one.MaxHealth);
                var times = new List<float>(); int left = bot.Held.Gun.RoundsLeft; float shotAt = -1, end = Time.unscaledTime + 25, lost = 99, far = 0, toldAt = 0;
                while (Time.unscaledTime < end && bot.Alive)
                {
                    Alone(bot.Body);
                    if (times.Count == 0 && Time.unscaledTime > toldAt + 3) { toldAt = Time.unscaledTime; var nav = bot.Body.brain.Locomotor.nav; Debug.Log($"[BossTrial]   {bot.Name} has not fired: player {(one.Head.position - bot.Body.body.CoreLink.transform.position).magnitude:F1} m away, open={Open(one.Head.position, bot.Body.body.CoreLink.transform.position)} threat={bot.Body.brain.HasMainThreat} control={bot.Body.body.FullyInControl} awake={bot.Body.isActiveAndEnabled} onfloor={nav.isOnNavMesh} hunt={RunSquads.Bots.First(b => b.Members.Contains(bot)).Hunting} at {bot.Body.transform.position} rounds={bot.Held?.Gun?.RoundsLeft} health of the player {one.CurrentHealth:F0}"); }
                    var chest = bot.Body.body.CoreLink.transform.position;
                    lost = Open(one.Head.position, chest) ? 0 : lost + Time.unscaledDeltaTime;
                    if (lost > 1.5f)
                    {
                        lost = 0;
                        for (int i = 0; i < 120; i++)
                        {
                            if (!NavMesh.SamplePosition(bot.Body.transform.position + Quaternion.Euler(0, places.Next(360), 0) * Vector3.forward * Mathf.Lerp(7, 25, (float)places.NextDouble()), out var spot, 1, NavMesh.AllAreas) || !Open(spot.position + Vector3.up * 1.83f, chest)) continue;
                            one.Teleport(spot.position + Vector3.up * .05f, Vector3.ProjectOnPlane(chest - spot.position, Vector3.up)); break;
                        }
                    }
                    if (bot.Held && bot.Held.Gun)
                    {
                        int now = bot.Held.Gun.RoundsLeft;
                        if (now < left) { if (shotAt > 0) times.Add(Time.timeSinceLevelLoad - shotAt); shotAt = Time.timeSinceLevelLoad; far = Mathf.Max(far, (chest - one.Head.position).magnitude); }
                        if (now > left) shotAt = -1;
                        left = now;
                    }
                    yield return null;
                }
                times.Sort();
                float want = bot.Arm.Pulls.x;
                Say(times.Count > 2 && times[times.Count / 4] < want + .08f, $"{bot.Name} with {bot.Arm.Gun.name}: {times.Count + 1} shots up to {far:F0} m away, {(times.Count == 0 ? 0 : times[0]):F2} s between the fastest, {(times.Count == 0 ? 0 : times[times.Count / 2]):F2} s usually, {want:F2} allowed");
            }
            End("PASS done with the steps");
        }

        // 0.49: the Breakers do not mind a guard in the way and kill civilians, the Berserker runs through a guard, and all his lines play.
        private System.Collections.IEnumerator Newest(Player one)
        {
            one.invincible = true;
            Say(one.Head.position.y - one.Playspace.position.y is > 1.8f and < 1.86f, $"the headset is {one.Head.position.y - one.Playspace.position.y:F2} m up");
            var guard = Singleton<AIManager>.I.sosigs.First(a => a && a.profile && a.team == AIManager.Team.Hostile && RaidBots.Of(a) == null && !a.profile.IsCivilian).profile;
            var kinds = Resources.FindObjectsOfTypeAll<SosigProfile>().Concat(ContentLoadManager.GetAssetsOfType<SosigProfile>()).Where(p => p && p.IsCivilian && p.name.Contains("Worker")).ToArray();
            Debug.Log($"[BossTrial]   civilians: {string.Join(" ", kinds.Select(k => k.name).Distinct())}; in this level {string.Join(" ", Singleton<AIManager>.I.sosigs.Where(s => s && s.profile && s.profile.IsCivilian).GroupBy(s => s.team).Select(g => g.Key + " " + g.Count()))}");

            var breakers = RunSquads.Bots.First(b => b.Squad == RaidBots.Kind.Breaker).Members;
            // The player is close enough to keep them awake, and out of sight.
            var here = breakers[0].Body.transform.position;
            foreach (var m in breakers) m.Body.gameObject.SetActive(true);
            Sosig victim = null, shield = null;
            var floors = NavMesh.CalculateTriangulation().vertices;
            for (int i = 0; i < 40000 && !victim; i++)
            {
                var from = floors[places.Next(floors.Length)]; var way = Quaternion.Euler(0, places.Next(360), 0) * Vector3.forward;
                if ((from - one.Head.position).magnitude is < 15 or > 60 || !Physics.Linecast(from + Vector3.up * 1.6f, one.Head.position) || !NavMesh.SamplePosition(from + way * 8, out var there, .4f, NavMesh.AllAreas) || NavMesh.Raycast(from, there.position, out _, NavMesh.AllAreas) || !RaidBots.Straight(from, there.position)) continue;
                here = from;
                for (int k = 0; k < breakers.Count; k++)
                {
                    var was = breakers[k].Body.transform.position;
                    NavMesh.SamplePosition(from - way * (k * 1.2f), out var spot, 2, NavMesh.AllAreas);
                    breakers[k].Body.brain.Locomotor.nav.Warp(spot.position); breakers[k].Body.body.Teleport(was, spot.position);
                }
                victim = Beside(kinds[0], there.position, way, true, true); shield = Beside(guard, from + way * 6.2f, way, true, false);
            }
            if (!victim) { End("FAIL no room beside the Breakers"); yield break; }
            var stay = breakers.Select(m => m.Body).Append(victim).Append(shield).ToArray();
            float began = Time.unscaledTime, till = began + 45;
            while (Time.unscaledTime < till && !victim.body.Dead) { Alone(stay); yield return new WaitForSecondsRealtime(.2f); }
            foreach (var m in breakers) Debug.Log($"[BossTrial]   {m.Name}: {m.Body.brain.CurrentBehavior?.GetType().Name} threat={m.Body.brain.HasMainThreat} {(m.Body.transform.position - here).magnitude:F0} m from the start, rounds {m.Held?.Gun?.RoundsLeft}");
            Say(victim.body.Dead, $"the Breakers killed the civilian behind a guard after {Time.unscaledTime - began:F0} s, {RaidBots.ShotsPast} shots with the guard in the way, guard alive {!shield.body.Dead}");
            
            // The game's own question before a shot, with a guard right in front of the muzzle.
            foreach (bool breaker in new[] { true, false })
            {
                var who = breaker ? breakers.FirstOrDefault(m => m.Alive) : RunSquads.Bots.First(b => b.Squad == RaidBots.Kind.Warden).Members[0];
                if (who == null) continue;
                Alone(who.Body, shield);
                yield return new WaitForSecondsRealtime(1.5f);
                var gun = who.Held.GetComponentInChildren<SosigGun>();
                var chest = shield.body.links[2].transform.position;
                var ask = AccessTools.Method(typeof(SosigBehavior), "FriendlyFireRaycast");
                var place = gun.Muzzle.position; var turn = gun.Muzzle.rotation;
                gun.Muzzle.position = chest + Vector3.ProjectOnPlane(gun.Muzzle.position - chest, Vector3.up).normalized * 1.2f;
                gun.Muzzle.rotation = Quaternion.LookRotation(chest - gun.Muzzle.position);
                int past = RaidBots.ShotsPast;
                bool holds = (bool)ask.Invoke(who.Body.brain.GetBehavior(0), new object[] { gun });
                gun.Muzzle.SetPositionAndRotation(place, turn);
                Say(holds != breaker && RaidBots.ShotsPast - past == (breaker ? 1 : 0), $"{who.Name} with a guard in front of the gun: {(holds ? "holds his fire" : "shoots")}");
            }

            // Yelling when his wish comes: his next line has to come anyway.
            var brute = Brute;
            Alone(brute.Body);
            brute.Fury.State = RaidBots.Rage.Wait;
            brute.Fury.ReadyAt = float.MaxValue;
            yield return new WaitForSecondsRealtime(2);
            var silent = new List<string>();
            float loud = 0, fly = 0;
            foreach (string line in BotVoice.Moments.Keys.Where(l => l != "death" && VoiceBank.Takes("berserker", l).Count > 0).Append("death"))
            {
                BotVoice.Hush(brute);
                brute.SaysAgain.Clear(); brute.Mates.QuietUntil = 0;
                BotVoice.Say(brute, "pain");
                yield return new WaitForSecondsRealtime(.3f);
                int before = BotVoice.Said;
                BotVoice.Hush(brute);
                brute.SaysAgain.Clear(); brute.Mates.QuietUntil = 0;
                bool said = BotVoice.Say(brute, line) == true;
                yield return new WaitForSecondsRealtime(.4f);
                GameSound.Volumes.TryGetValue("berserker", out float took);
                if (line.StartsWith("torpedo")) fly = took; else loud = took;
                if (!said || BotVoice.Said == before || !BotVoice.Heard.Any(h => h.StartsWith("berserker/" + line))) silent.Add(line);
            }
            Say(silent.Count == 0, $"every line of the Berserker plays right after a yell{(silent.Count == 0 ? "" : ", but not " + string.Join(" ", silent))}");
            Say(Mathf.Abs(loud - 6) < .1f && Mathf.Abs(fly - 9) < .1f, $"his voice is at {loud:F1} and in flight at {fly:F1}, the others at 3");
            brute.Silent = false;

            // A guard right in the lane of a charge and of a flight.
            foreach (bool flies in new[] { false, true })
            {
                Vector3 from = default, to = default; bool found = false;
                var ground = NavMesh.CalculateTriangulation().vertices;
                for (int i = 0; i < 20000 && !found; i++)
                {
                    from = ground[places.Next(ground.Length)]; to = from + Quaternion.Euler(0, places.Next(360), 0) * Vector3.forward * 14;
                    if (!NavMesh.SamplePosition(to, out var end, .5f, NavMesh.AllAreas) || NavMesh.Raycast(from, end.position, out _, NavMesh.AllAreas) || !RaidBots.Straight(from, end.position) || flies && RaidBots.Climb(from, end.position) > 0) continue;
                    to = end.position; found = true;
                }
                if (!found) { Say(false, "no straight way"); continue; }
                one.Teleport(to + Vector3.up * .05f, from - to);
                var was = brute.Body.transform.position;
                brute.Body.brain.Locomotor.nav.Warp(from); brute.Body.body.Teleport(was, from);
                NavMesh.SamplePosition(Vector3.Lerp(from, to, .75f), out var middle, 1, NavMesh.AllAreas);
                yield return new WaitForSecondsRealtime(1);
                var block = Beside(guard, middle.position, from - to, true, false);
                Alone(brute.Body, block);
                yield return new WaitForSecondsRealtime(.5f);
                var f = brute.Fury; int bowled = RaidBots.Bowled, landed = f.Landed;
                float full = block.body.Mustard; var stood = block.body.links[1].transform.position;
                f.State = RaidBots.Rage.Hunt; f.StunnedUntil = 0; f.ReadyAt = flies ? float.MaxValue : 0; f.WishUntil = flies ? Time.timeSinceLevelLoad + 20 : -99;
                float thrown = 0;
                for (float stop = Time.unscaledTime + 12; Time.unscaledTime < stop && f.Landed == landed && !(f.State == RaidBots.Rage.Breathe && RaidBots.Bowled > bowled);)
                { yield return null; if (block && block.body.links[1]) thrown = Mathf.Max(thrown, (block.body.links[1].transform.position - stood).magnitude); }
                yield return new WaitForSecondsRealtime(.7f);
                if (block && block.body.links[1]) thrown = Mathf.Max(thrown, (block.body.links[1].transform.position - stood).magnitude);
                Say(RaidBots.Bowled > bowled && f.Landed > landed, $"the Berserker {(flies ? "flew" : "charged")} through a guard: thrown {thrown:F1} m, health {full:F0} to {(block ? block.body.Mustard : 0):F0}, and hit the player {f.Landed - landed} times");
                if (block) Destroy(block.gameObject);
                yield return new WaitForSecondsRealtime(3);
            }
            Say(HeavySteps.Steps > 5 && Mathf.Abs(HeavySteps.Took - HeavySteps.Volume) < .1f, $"his heavy steps: {HeavySteps.Steps}, at {HeavySteps.Took:F1}");
            End("PASS done");
        }

        // The Stalker's crew alone. The player shows up at far places, and the Sniper has to stay with the Stalker.
        private void Together(Player one)
        {
            one.invincible = true;
            var crew = RunSquads.Bots.First(b => b.Squad == RaidBots.Kind.Stalker).Members;
            foreach (var other in Singleton<AIManager>.I.sosigs.ToArray())
                if (other && crew.Any(m => m.Body == other) != other.gameObject.activeSelf) other.gameObject.SetActive(!other.gameObject.activeSelf);
            float now = Time.unscaledTime;
            var stalker = crew[0]; var sniper = crew[2];
            if (crewEnd == 0) { crewEnd = now + 150; Debug.Log($"[BossTrial] {(one.Head.position.y - one.Playspace.position.y is > 1.8f and < 1.86f ? "PASS" : "FAIL")} the headset is {one.Head.position.y - one.Playspace.position.y:F2} m up"); }
            if (now >= crewMove)
            {
                crewMove = now + 30;
                var ground = NavMesh.CalculateTriangulation().vertices;
                for (int i = 0; i < 300; i++)
                {
                    var to = ground[places.Next(ground.Length)];
                    var way = new NavMeshPath();
                    if ((to - stalker.Body.transform.position).magnitude is < 40 or > 80 || !NavMesh.CalculatePath(stalker.Body.transform.position, to, NavMesh.AllAreas, way) || way.status != NavMeshPathStatus.PathComplete) continue;
                    one.Teleport(to + Vector3.up * .05f, Vector3.forward);
                    moved++;
                    break;
                }
            }
            if (now < tell) return;
            tell = now + 1;
            float apart = (sniper.Body.transform.position - stalker.Body.transform.position).magnitude;
            looked++;
            if (apart <= 35) near++;
            farthest = Mathf.Max(farthest, apart);
            if (looked % 5 == 0) Debug.Log($"[BossTrial]   Sniper {apart:F0} m from the Stalker, {(sniper.Body.transform.position - one.Head.position).magnitude:F0} m from the player, {sniper.Scope.Why}, shots {sniper.Scope.Shots}; Stalker {(stalker.Body.transform.position - one.Head.position).magnitude:F0} m from the player");
            // Freezes the Berserker the way it happened in a raid, and sees whether he gets going again.
            var brute = crew[1];
            // The player is too far off for him to start a hunt by himself.
            if (frozen == 0 && looked > 20 && brute.Alive) { brute.Fury.Angry = true; if (brute.Fury.State == RaidBots.Rage.Wait) brute.Fury.State = RaidBots.Rage.Hunt; }
            if (frozen == 0 && looked > 20 && brute.Alive && brute.Fury.State == RaidBots.Rage.Hunt && (brute.Mind.Goal - brute.Body.transform.position).magnitude > 12)
            {
                frozen = now; thawedThen = RaidBots.Thawed; frozenAt = brute.Body.transform.position;
                // He waits in the doorway of a locked door that he is nowhere near.
                var far = FindObjectsByType<NavMeshLinkExtension>(FindObjectsSortMode.None).Where(l => l.type == NavMeshLinkExtension.NavMeshLinkType.Door && RaidBots.doorOf(l) && RaidBots.doorOf(l).IsLocked)
                    .OrderByDescending(l => (l.transform.position - frozenAt).sqrMagnitude).FirstOrDefault();
                var stuckLegs = brute.Body.brain.Locomotor;
                if (far) { AccessTools.PropertySetter(typeof(SosigLocomotor), "OnNavMeshLinkExt").Invoke(stuckLegs, new object[] { far }); AccessTools.PropertySetter(typeof(SosigLocomotor), "IsOnNavMeshLink").Invoke(stuckLegs, new object[] { true }); }
                else Debug.Log("[BossTrial] FAIL no locked door");
                stuckLegs.nav.ResetPath(); stuckLegs.nav.isStopped = true;
                Debug.Log("[BossTrial]   The Berserker is frozen.");
            }
            if (frozen > 0 && !thawSaid && now > frozen + 8)
            {
                thawSaid = true;
                float went = (brute.Body.transform.position - frozenAt).magnitude;
                Debug.Log($"[BossTrial] {(went > 3 && RaidBots.Thawed > thawedThen ? "PASS" : "FAIL")} the frozen Berserker went {went:F0} m in 8 seconds, freed {RaidBots.Thawed - thawedThen} times");
            }
            if (now < crewEnd) return;
            if (!thawSaid) Debug.Log("[BossTrial] FAIL the Berserker was never frozen");
            End($"{(near >= looked * .85f && moved > 2 ? "PASS" : "FAIL")} the Sniper was with the Stalker {near * 100 / looked}% of the time, at most {farthest:F0} m away, {sniper.Scope.Shots} shots, {moved} places");
        }

        private void Trial()
        {
            var one = Singleton<Player>.I;
            if (step == 60) { Together(one); return; }
            if (step == 70) return;
            if (step >= 40)
            {
                one.invincible = true;
                var now = blades.ElementAtOrDefault(crew);
                foreach (var other in Singleton<AIManager>.I.sosigs.ToArray())
                    if (other && step < 42 && other.gameObject.activeSelf != (now?.Body == other)) other.gameObject.SetActive(now?.Body == other);
            }
            else if (step >= 30)
            {
                one.invincible = true;
                var mine = Squads().ElementAtOrDefault(crew);
                foreach (var other in Singleton<AIManager>.I.sosigs.ToArray())
                    if (other && mine != null && step == 30 && !mine.Members.Any(m => m.Body == other))
                    { var whose = RunSquads.Bots.FirstOrDefault(b => b.Members.Any(m => m.Body == other)); if (whose == null || whose.Squad == RaidBots.Kind.Stalker || Squads().Take(crew).Contains(whose)) Destroy(other.gameObject); else if (other.gameObject.activeSelf) other.gameObject.SetActive(false); }
                if (mine != null && step == 30) foreach (var m in mine.Members) if (m.Body && !m.Body.gameObject.activeSelf) m.Body.gameObject.SetActive(true);
            }
            else if (step is 7 or > 10)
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
            if (step < 12 && Time.unscaledTime > at + 200) { End("FAIL at step " + step + " with squads " + string.Join(", ", RunSquads.Bots.Select(b => b.Squad + " " + b.Members.Count + " " + b.State))); return; }
            // Now and then the panel does not start the level.
            if (step == 1 && !again && Time.unscaledTime > at + 45 && FindFirstObjectByType<FacilityPanel>(FindObjectsInactive.Include)) { again = true; step = 0; at = Time.unscaledTime + 1; Debug.Log("[BossTrial] once more"); return; }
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
                if (Environment.GetEnvironmentVariable("BOSSES_TRIAL_CAP") == "1")
                {
                    var squads = RunSquads.Bots.ToArray();
                    var target = one.transform.position;
                    float height = one.Head.position.y - one.Playspace.position.y;
                    RaidBots.Dispatch(squads, target);
                    var sent = squads.Where(s => s.Summoned).ToArray();
                    if (sent.Length != 2 || squads.Count(s => s.Called) != 2 || Mathf.Abs(height - 1.83f) > .05f)
                    { End($"FAIL first alarm, summoned {sent.Length}, headset {height:F2}"); return; }
                    var reserve = squads.First(s => !s.Called);
                    if (reserve.Summon(target)) { End("FAIL a third squad could respond"); return; }
                    AccessTools.Field(typeof(RaidBots), "summonsUntil").SetValue(sent[0], Time.timeSinceLevelLoad - 1);
                    bool replaced = reserve.Summon(target) && !sent[0].Called && sent[1].Called && squads.Count(s => s.Called) == 2;
                    End($"{(replaced ? "PASS" : "FAIL")} two of {squads.Length} responded, third blocked until expiry, headset {height:F2} m");
                    return;
                }
                if (Environment.GetEnvironmentVariable("BOSSES_TRIAL_OUTFIT") == "1")
                {
                    float height = one.Head.position.y - one.Playspace.position.y;
                    var tops = Brute.Body.GetComponentsInChildren<SosigSkinner>(true).Where(BotGear.IsShirt).ToArray();
                    bool bare = !Brute.Temper.Vest && tops.Length > 0 && tops.All(t => t.GetComponent<MeshRenderer>().forceRenderingOff);
                    Picture("berserker-jeans");
                    End($"{(bare && Mathf.Abs(height - 1.83f) < .03f ? "PASS" : "FAIL")} Berserker without vest or shirt, headset {height:F2} m, shirts {tops.Length}");
                    return;
                }
                if (film) { step = 70; StartCoroutine(Film(one)); return; }
                if (steps) { step = 70; StartCoroutine(Steps(one)); return; }
                if (fresh) { step = 70; StartCoroutine(Newest(one)); return; }
                if (kit) { blades = RunSquads.Bots.SelectMany(b => b.Members).Where(m => m.Temper.Blade != null).ToArray(); step = 40; at = Time.unscaledTime + 1; return; }
                if (together) { step = 60; return; }
                if (team) { step = 30; at = Time.unscaledTime + 1; return; }
                foreach (var other in RunSquads.Bots.SelectMany(b => b.Members)) if (other.Body && other.Alive && other != Brute) try { other.Body.body.Die(default); } catch (NullReferenceException) { }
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
                Debug.Log($"[BossTrial] PASS hurt from {health} to {one.CurrentHealth}, thrown at {slowest:F1} m/s, {HeavySteps.Thwacks} heavy hits heard, {BotVoice.Said} lines said");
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
                Debug.Log($"[BossTrial] {(Time.timeSinceLevelLoad - dazed is > 2.3f and < 2.9f ? "PASS" : "FAIL")} an 8 second daze took {Time.timeSinceLevelLoad - dazed:F1} s. punches={Brute.Fury.Punches} state={Brute.Fury.State}");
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
                if (round == 4) { step = 13; at = Time.unscaledTime + 1; return; }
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
            else if (step == 13)
            {
                // Through closed doors: a charge and a flight, with as many doors as there are.
                bool flies = round == 5;
                if (round == 6) { step = 16; return; }
                var gates = FindObjectsByType<Door>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(d => d && !d.IsFullyOpen && DoorSmash.Breakable(d)).ToArray();
                int most = 0; Vector3 a = default, b = default;
                var reach = flies ? new[] { 3f, 6, 10, 15, 22, 30 } : new[] { 3f, 5, 7, 9, 12 };
                foreach (var gate in gates)
                    foreach (int turn in new[] { 1, -1 })
                        foreach (float back in reach)
                            foreach (float on in reach)
                            {
                                if (back + on < 9 || !flies && back + on > 22) continue;
                                var way = DoorSmash.Through(gate) * turn;
                                if (!NavMesh.SamplePosition(gate.transform.position - way * back, out var from, 1, NavMesh.AllAreas) || !NavMesh.SamplePosition(gate.transform.position + way * on, out var to, 1, NavMesh.AllAreas)) continue;
                                int count = Brute.Mates.Route(from.position, to.position)?.Count ?? 0;
                                if (count > most) { most = count; a = from.position; b = to.position; }
                            }
                Debug.Log($"[BossTrial] {gates.Length} closed doors, at most {most} in a row");
                if (most == 0) { End("FAIL no way through a door"); return; }
                one.Teleport(b + Vector3.up * .05f, a - b);
                doorsFrom = a; doorsTo = b; doorsWant = most; step = 14; at = Time.unscaledTime + 3;
            }
            else if (step == 14)
            {
                var f = Brute.Fury; bool flies = round == 5;
                var was = Brute.Body.transform.position;
                Brute.Body.brain.Locomotor.nav.Warp(doorsFrom);
                Brute.Body.body.Teleport(was, doorsFrom);
                f.State = RaidBots.Rage.Hunt; f.StunnedUntil = 0; f.ReadyAt = flies ? float.MaxValue : 0; f.WishUntil = flies ? Time.timeSinceLevelLoad + 20 : -99;
                landed = f.Landed; charges = f.Charges; flights = f.Flights; smashed = f.Smashed; began = Time.unscaledTime; step = 15; at = 0;
                Debug.Log($"[BossTrial] round {round}: {(flies ? "a flight" : "a charge")} over {(doorsTo - doorsFrom).magnitude:F0} m through {doorsWant} doors, hidden={Brute.Body.occludable && Brute.Body.occludable.SuperOccluded}");
            }
            else if (step == 15)
            {
                var f = Brute.Fury; bool flies = round == 5;
                if (Time.unscaledTime > next && (f.Runs || f.Dives))
                {
                    next = Time.unscaledTime + .2f;
                    Debug.Log($"[BossTrial] {f.State} {(Brute.Body.transform.position - doorsFrom).magnitude:F1} of {(doorsTo - doorsFrom).magnitude:F1} m, speed {Brute.Body.brain.Locomotor.nav.velocity.magnitude:F1}, goal {(Brute.Mind.Goal - Brute.Body.transform.position).magnitude:F1} m, link={Brute.Body.brain.Locomotor.IsOnNavMeshLink}, chest {(Brute.Body.body.links[2].transform.position - Brute.Body.transform.position).magnitude:F1}");
                }
                if (f.Smashed > smashed && !shot && flies) { shot = true; Picture("door-" + round); }
                if (f.State == RaidBots.Rage.Breathe && (f.Charges > charges || f.Flights > flights))
                {
                    var gone = FindObjectsByType<Door>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(DoorSmash.Is).ToArray();
                    foreach (var door in gone) { door.Close(); door.SetOpen(false); }
                    bool open = gone.All(d => d.IsFullyOpen && !d.IsNotOpen);
                    Debug.Log($"[BossTrial] {(f.Landed > landed && f.Smashed - smashed == doorsWant && open ? "PASS" : "FAIL")} round {round}: hit={f.Landed > landed} doors broken={f.Smashed - smashed} of {doorsWant}, stay open={open}, charges+{f.Charges - charges} flights+{f.Flights - flights} in {Time.unscaledTime - began:F1} s");
                    round++; shot = false; step = 13; at = Time.unscaledTime + 3;
                }
                else if (Time.unscaledTime > began + 15) { Debug.Log($"[BossTrial] FAIL round {round}: state={f.State} charges+{f.Charges - charges} flights+{f.Flights - flights} broken={f.Smashed - smashed} at {(Brute.Body.transform.position - doorsFrom).magnitude:F1} m"); round++; step = 13; at = 0; }
            }
            else if (step == 16)
            {
                // Somebody anywhere on the map, and he anywhere else, where he cannot take off to them.
                if (round == 11) { Debug.Log($"[BossTrial] {(smashed >= 3 ? "PASS" : "FAIL")} he got to {smashed} of 5 people anywhere on the map"); step = 8; return; }
                if (round == 6) smashed = 0;
                var ground = NavMesh.CalculateTriangulation().vertices;
                for (int i = 0; i < 200; i++)
                {
                    Vector3 a = ground[places.Next(ground.Length)], b = ground[places.Next(ground.Length)];
                    var way = new NavMeshPath();
                    if (!NavMesh.SamplePosition(a, out var from, 1, NavMesh.AllAreas) || !NavMesh.SamplePosition(b, out var to, 1, NavMesh.AllAreas) || (a - b).magnitude is < 15 or > 90 ||
                        !NavMesh.CalculatePath(from.position, to.position, NavMesh.AllAreas, way) || way.status != NavMeshPathStatus.PathComplete || Brute.Mates.FlightFrom(from.position, to.position).High >= 0) continue;
                    doorsFrom = from.position; doorsTo = to.position; break;
                }
                one.Teleport(doorsTo + Vector3.up * .05f, doorsFrom - doorsTo);
                step = 17; at = Time.unscaledTime + 2;
            }
            else if (step == 17)
            {
                var was = Brute.Body.transform.position;
                Brute.Body.brain.Locomotor.nav.Warp(doorsFrom);
                Brute.Body.body.Teleport(was, doorsFrom);
                var f = Brute.Fury;
                f.State = RaidBots.Rage.Wait; f.StunnedUntil = 0; f.ReadyAt = float.MaxValue; f.WishUntil = Time.timeSinceLevelLoad + 20; f.Looked = 0; f.Perch = null;
                flights = f.Flights; landed = f.Landed; began = Time.unscaledTime; step = 18; at = 0;
            }
            else if (step == 18)
            {
                var f = Brute.Fury;
                bool flown = f.Flights > flights && f.State != RaidBots.Rage.Torpedo;
                if (!flown && Time.unscaledTime < began + 45 && (f.Flights > flights || Time.timeSinceLevelLoad < f.WishUntil)) return;
                if (f.Flights > flights || f.Landed > landed) smashed++;
                Debug.Log($"[BossTrial] somebody {(doorsTo - doorsFrom).magnitude:F0} m away: took off={f.Flights > flights} hit={f.Landed > landed} after {Time.unscaledTime - began:F0} s, places looked at={f.Looked}, came {(Brute.Body.transform.position - doorsTo).magnitude:F1} m close");
                round++; step = 16; at = Time.unscaledTime + 1;
            }
            else if (step == 30)
            {
                var squad = Squads().ElementAtOrDefault(crew);
                if (squad == null) { step = 8; return; }
                var first = squad.Members.FirstOrDefault(m => m.Alive);
                if (first == null || !first.Body.isActiveAndEnabled) { at = Time.unscaledTime + .5f; return; }
                // In front of one of them. The others are wherever they are.
                var here = first.Body.transform.position;
                for (int i = 0; i < 300; i++)
                {
                    var turn = Quaternion.Euler(0, places.Next(360), 0) * Vector3.forward * (i < 150 ? places.Next(7, 15) : places.Next(3, 9));
                    if (!NavMesh.SamplePosition(here + turn, out var spot, 1, NavMesh.AllAreas) || NavMesh.Raycast(here, spot.position, out _, NavMesh.AllAreas)) continue;
                    one.Teleport(spot.position + Vector3.up * .05f, here - spot.position); break;
                }
                calls = squad.Callouts; flanks = squad.Flanks; sweeps = squad.Sweeps; jobs = ""; began = Time.unscaledTime; step = 31; at = 0;
                Debug.Log($"[BossTrial] {squad.Squad}: somebody stands in front of {first.Name}");
            }
            else if (step == 31)
            {
                var squad = Squads().ElementAt(crew);
                Jobs(squad, Time.unscaledTime);
                if (Time.unscaledTime < began + 18) return;
                var ground = NavMesh.CalculateTriangulation().vertices;
                var far = ground.OrderByDescending(v => squad.Members.Where(m => m.Alive).Min(m => (m.Body.transform.position - v).sqrMagnitude)).First();
                if (NavMesh.SamplePosition(far, out var away, 1, NavMesh.AllAreas)) one.Teleport(away.position + Vector3.up * .05f, Vector3.forward);
                Debug.Log("[BossTrial]   he is gone"); began = Time.unscaledTime; step = 32;
            }
            else if (step == 32)
            {
                var squad = Squads().ElementAt(crew);
                Jobs(squad, Time.unscaledTime);
                if (Time.unscaledTime < began + 25) return;
                bool ok = squad.Callouts > calls && (jobs.Contains("Support") || jobs.Contains("Flank")) && (squad.Sweeps > sweeps || squad.Squad == RaidBots.Kind.Warden);
                Debug.Log($"[BossTrial] {(ok ? "PASS" : "FAIL")} {squad.Squad}: called out={squad.Callouts - calls} went around={squad.Flanks - flanks} arrived={squad.Arrived} searched={squad.Sweeps - sweeps} jobs {jobs}");
                crew++; step = 30; at = Time.unscaledTime + 1;
            }
            else if (step == 40)
            {
                if (crew >= blades.Length)
                {
                    // A vest over a shirt, on the one who stands right here. Anybody the player cannot see is not drawn.
                    var near = blades[blades.Length - 1];
                    if (crew == blades.Length)
                    {
                        crew++; at = Time.unscaledTime + 1; one.invincible = true;
                        RaidBots.Dress(near.Body.body, BotGear.Vest);
                        return;
                    }
                    Picture("vest", near);
                    foreach (var one2 in RunSquads.Bots.Where(b => b.Squad is RaidBots.Kind.Warden or RaidBots.Kind.Stalker).SelectMany(b => b.Members)) { one2.Body.gameObject.SetActive(true); Picture("armor-" + one2.Name.Replace(" ", ""), one2); }
                    foreach (var b in RunSquads.Bots.SelectMany(b => b.Members)) if (b.Body && b.Alive) { b.Body.gameObject.SetActive(true); try { b.Body.body.Die(default); } catch (NullReferenceException) { } }
                    one.invincible = true;
                    step = 42; at = Time.unscaledTime + 6; return;
                }
                var bot = blades[crew];
                var here = bot.Body.transform.position;
                for (int i = 0; i < 300; i++)
                {
                    if (!NavMesh.SamplePosition(here + Quaternion.Euler(0, places.Next(360), 0) * Vector3.forward * 1.5f, out var spot, .4f, NavMesh.AllAreas) || NavMesh.Raycast(here, spot.position, out _, NavMesh.AllAreas)) continue;
                    one.Teleport(spot.position + Vector3.up * .05f, bot.Sneaks ? spot.position - here : here - spot.position); break;
                }
                RaidBots.KnifeOdds = 1;
                AccessTools.Field(typeof(Player), "_currentHealth").SetValue(one, 100f);
                Debug.Log($"[BossTrial] close to {bot.Name}, headset {one.Head.position.y - one.Playspace.position.y:F2} m, wears {string.Join(", ", bot.Body.body.wearing.Select(w => w.name))}");
                Picture("hip-" + crew, bot);
                calls = bot.Mates.Slashes; flanks = bot.Mates.Cuts; shot = false; began = Time.unscaledTime; step = 41; at = 0;
            }
            else if (step == 41)
            {
                var bot = blades[crew];
                AccessTools.Field(typeof(Player), "_currentHealth").SetValue(one, 100f);
                if (!shot && Time.timeSinceLevelLoad > bot.SlashAt + .36f && Time.timeSinceLevelLoad < bot.SlashAt + .6f) { shot = true; Picture("slash-" + crew, bot); }
                if (bot.Mates.Cuts == flanks && Time.unscaledTime < began + (bot.Sneaks ? 60 : 15)) return;
                Debug.Log($"[BossTrial] {(bot.Mates.Cuts > flanks ? "PASS" : "FAIL")} {bot.Name}: swings {bot.Mates.Slashes - calls} cuts {bot.Mates.Cuts - flanks}, now {(bot.Body.transform.position - one.Playspace.position).magnitude:F1} m, alive={bot.Alive}");
                crew++; step = 40; at = Time.unscaledTime + .3f;
            }
            else if (step == 42)
            {
                foreach (var b in RunSquads.Bots.SelectMany(b => b.Members))
                {
                    var things = b.Bag ? b.Bag.storageGrids.Where(g => g?.grid).SelectMany(g => g.grid.GetStored()).Where(s => s).Select(s => s.name.Replace("(Clone)", "")).ToArray() : new string[0];
                    Debug.Log($"[BossTrial] {(b.Bag && b.Carries.Count == 0 && things.Any(t => t.Contains("SecCard")) ? "PASS" : "FAIL")} {b.Name} {(b.Pack ? b.Pack.name : "no pack")} waiting {b.Carries.Count}: {string.Join(", ", things)}");
                }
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

        private float dazed, began, next;
        private int over, hitsBefore, round, tries, landed, charges, flights;
        private bool stepped;
        private Vector3 aside, line;
        private int place;
        private readonly bool dive = Environment.GetEnvironmentVariable("BOSSES_TRIAL_DIVE") == "1";
        private Vector3[] homes;
        private static RaidBots.Bot Brute => RunSquads.Bots.First(b => b.Squad == RaidBots.Kind.Stalker).Members[1];
        private readonly bool kit = Environment.GetEnvironmentVariable("BOSSES_TRIAL_KIT") == "1";
        private RaidBots.Bot[] blades;
        private static void Picture(string name, RaidBots.Bot who = null)
        {
            var body = (who ?? Brute).Body.body;
            var chest = body.links[2].transform;
            Debug.Log($"[BossTrial] chest={body.links[2].surfaceMaterial.Def?.name} wears={string.Join(",", body.wearing.Select(w => w.name))}");
            // The game does not draw whom the player cannot see.
            foreach (var skin in body.GetComponentsInChildren<SosigSkinner>(true))
            {
                if ((who ?? Brute).Temper.Fists && BotGear.IsShirt(skin)) continue;
                skin.GetComponent<Renderer>().forceRenderingOff = false;
                AccessTools.Method(typeof(SosigSkinner), "LateUpdate").Invoke(skin, null);
            }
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
