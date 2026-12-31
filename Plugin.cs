using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Bootstrap;
using Footlong;
using Footlong.Damage;
using HarmonyLib;
using UnityEngine;

namespace RetubedBosses
{
    // The five squads of the co-op mod in the game's own levels, for one player.
    [BepInPlugin("lionmanofgod.bosses", "Bosses", "1.4.6")]
    public sealed partial class Plugin : BaseUnityPlugin
    {
        private const string Coop = "lionmanofgod.coop";
        private static Plugin me;
        private bool active, off, ready, spawned;
        private Facility level;
        private float spawnAt;
        private Vector3 thrown;

        private void Awake()
        {
            me = this;
            RunSquads.Bind(Config);
            GuideShirt.Open();
        }

        // Every mod is loaded by now.
        private void Start()
        {
            if (Chainloader.PluginInfos.ContainsKey(Coop))
            {
                Logger.LogInfo("The co-op mod has the same bosses. This mod does nothing beside it.");
                enabled = false;
                return;
            }
            var patch = new Harmony("lionmanofgod.bosses");
            GameSound.Open();
            LostTargets.Open(new Harmony("lionmanofgod.bosses.targets"));
            RaidBots.Beat = Beaten;
            RaidBots.Preys = Alone;
            patch.Patch(AccessTools.Method(typeof(RaycastCharacterController), nameof(RaycastCharacterController.UpdateVelocity)), postfix: new HarmonyMethod(typeof(Plugin), nameof(AfterVelocity)));
            patch.Patch(AccessTools.Method(typeof(DamageCalculator), nameof(DamageCalculator.CalculateBallisticPlayerDamage)), postfix: new HarmonyMethod(typeof(RaidBots), nameof(RaidBots.Sniped)));
            Options.Open();
            active = true;
        }

        private void Update()
        {
            if (!active) return;
            try { Step(); }
            // The level goes on without them.
            catch (Exception error)
            {
                Logger.LogError("No squad in this level: " + error);
                Leave();
                off = true;
            }
#if TRIAL
            Trial();
#endif
        }

        private void Step()
        {
            var facility = Present.First<Facility>();
            if (facility != level)
            {
                Leave();
                level = facility;
                off = false;
            }
            if (!facility || off) return;
            if (!ready)
            {
                if (!facility.levelGen || !facility.levelGen.DoneGenerating) return;
                if (!RunSquads.Any || RunSquads.Here(out _) == null) { off = true; return; }
                ready = true;
                spawnAt = 0;
                // The screen is still black. Later this would be a hitch at the first of them.
                while (!BotGear.Warm(false)) { }
                VoiceBank.Refresh();
                BotVoice.Start();
            }
            BotVoice.Update();
            var player = Singleton<Player>.I;
            if (facility.State != Facility.GameState.Playing || !player || !player.Head) return;
            if (spawnAt == 0) spawnAt = Time.unscaledTime + 3;
            if (Time.unscaledTime < spawnAt) return;
            var eyes = new List<Vector3> { player.Head.position };
            if (!spawned) { spawned = true; RunSquads.Spawn(facility, true, eyes); }
            RunSquads.Tick(eyes);
        }

        private void Leave()
        {
            RunSquads.Leave();
            BotVoice.Stop();
            ready = spawned = false;
            thrown = Vector3.zero;
        }

        private static IEnumerable<RaidBots.Prey> Alone()
        {
            var one = Singleton<Player>.I;
            if (one && one.Head) yield return new RaidBots.Prey { Eye = one.Head.position, Look = one.Head.forward, Body = one.AIEntity,
                Weak = !one.LeftInteractionHand.IsHoldingSomething && !one.RightInteractionHand.IsHoldingSomething };
        }

        // The Berserker's fist landed. The game's difficulty does not change it.
        private static void Beaten(ulong id, Sosig by, Vector3 at, Vector3 push, float damage)
        {
            var one = Singleton<Player>.I;
            if (!one || !one.Head) return;
            var source = by.GetDamageSource();
            source.weaponName = RaidBots.WeaponOf(by);
            var box = (PlayerHitbox)AccessTools.Field(typeof(Player), "_hitboxTorso").GetValue(one);
            box.MeleeHit(new DamageSummary { amount = damage / Mathf.Max(.01f, RemoteTarget.NativeScale), position = at, direction = push, source = source, collider = box.Collider });
            // Off their feet and away, however fast they already go that way.
            push = Vector3.ClampMagnitude(push, 12);
            var walks = one.CharacterController;
            float already = Vector3.Dot(walks.Velocity + me.thrown, push.normalized);
            me.thrown += push.normalized * Mathf.Max(0, push.magnitude - Mathf.Max(0, already));
            walks.Motor.ForceUnground(.1f);
            Thuds.Thud(at, damage * 2.4f, RaidBots.SoundOf(by));
        }

        private static void AfterVelocity(RaycastCharacterController __instance, ref Vector3 currentVelocity)
        {
            if (me.thrown == Vector3.zero || !Singleton<Player>.I || Singleton<Player>.I.CharacterController != __instance) return;
            currentVelocity += me.thrown;
            me.thrown = Vector3.zero;
        }
    }
}
