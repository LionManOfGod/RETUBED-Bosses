using System;
using System.Collections.Generic;
using System.Linq;
using Footlong;
using Footlong.Content;
using HarmonyLib;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RetubedBosses
{
    // The squads' shirts: the game's own T-shirt and trousers with other pictures, made in memory.
    // The game's items stay as they are, and nothing of it is saved.
    internal static partial class GuideShirt
    {
        private static readonly List<IDisposable> kept = new List<IDisposable>();
        private static Material cloth;
        internal static GameObject Worn { get; private set; }
        internal static Mesh ShirtMesh { get; private set; }

        internal static void Open() => ContentLoadManager.InitializationComplete += Make;

        private static void Make()
        {
            if (Worn) return;
            try { Build(); }
            // They come in the game's own clothes then.
            catch (Exception error) { Worn = null; Debug.LogWarning("[Bosses] No shirts: " + error); }
        }

        private static void Build()
        {
            var wear = Find("Outfit_Handy").GetProperty<ItemWearableDef>();
            var shelf = new GameObject("Bosses outfit").transform;
            shelf.gameObject.SetActive(false);
            Object.DontDestroyOnLoad(shelf.gameObject);
            var shirtModel = Load(Find("SosigClothing_Undershirt_White").Prefab).GetComponentInChildren<SosigSkinner>(true);
            var trousersModel = Load(wear.sosigWornPrefab).GetComponentsInChildren<SosigSkinner>(true).First(k => k.name == "Pants");
            ShirtMesh = shirtModel.Mesh.GetMesh(false, false, false);
            cloth = new Material(shirtModel.GetComponent<MeshRenderer>().sharedMaterial) { name = "Boss shirt" };
            cloth.SetColor("_BaseColor", Color.white);
            var legs = new Material(trousersModel.GetComponent<MeshRenderer>().sharedMaterial) { name = "Boss jeans" };
            legs.SetTexture("_BaseMap", Denim(legs.GetTexture("_BaseMap"), legs.GetColor("_BaseColor")));
            legs.SetColor("_BaseColor", Color.white);
            var worn = Object.Instantiate(Load(wear.sosigWornPrefab), shelf);
            worn.name = "Boss outfit";
            foreach (var skin in worn.GetComponentsInChildren<SosigSkinner>(true))
            {
                bool shirt = skin.name == "Shirt";
                AccessTools.Field(typeof(SosigSkinner), "mesh").SetValue(skin, (shirt ? shirtModel : trousersModel).Mesh);
                skin.GetComponent<MeshRenderer>().sharedMaterial = shirt ? cloth : legs;
            }
            Worn = worn;
        }
    }
}
