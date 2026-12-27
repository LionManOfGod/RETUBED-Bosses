using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Footlong;
using Footlong.AI;
using Footlong.Content;
using Hand = Footlong.Input.XRHand;
using Math = System.Math;
using HarmonyLib;
using UnityEngine;
using Object = UnityEngine.Object;

// Made by coop-tools/sync-bosses.py from the co-op mod.
namespace RetubedBosses
{
    internal static class SharedItems
    {
        private const int MountedStart = 128;

        internal static Interactable Primary(Interactable item)
        {
            if (item && item.IsCompoundBody && item.compound.root)
                return item.compound.root.GetComponent<Interactable>();
            return item;
        }

        internal static GrabPoint SupportPoint(GameObject root, GrabPoint main)
        {
            foreach (var grip in root.GetComponentsInChildren<PistolGrip>(true))
            {
                // The game's public OffHandGrip getter returns mainGrip.
                if (grip.MainGrip == main && AccessTools.Field(typeof(PistolGrip),"offHandGrip")?.GetValue(grip)
                    is GrabPoint support && support && support != main && support.mainPose)
                    return support;
            }
            return null;
        }

        internal static GrabPoint[] Foregrips(GameObject root, GrabPoint main)
        {
            if (!main) return null;
            var points = new System.Collections.Generic.List<GrabPoint>();
            foreach (var grip in root.GetComponentsInChildren<Footlong.Grip>(true))
            {
                var point = grip.grabPoint;
                if (grip.GetComponentInParent<Attachment>(true) || !grip.enabled || grip.type != Footlong.Grip.GripType.Aimable ||
                    !point || point == main || !point.mainPose) continue;
                var axis = root.transform.InverseTransformDirection(point.transform.position-main.transform.position);
                if (axis.z > .04f && axis.sqrMagnitude >= .06f*.06f && axis.sqrMagnitude < .8f*.8f &&
                    !points.Contains(point)) points.Add(point);
                if (points.Count == MountedStart-1) break;
            }
            return points.Count == 0 ? null : points.ToArray();
        }
    }

    internal static class EnemyView
    {
        private static readonly AccessTools.FieldRef<Bag,GameObject> BagOpen = AccessTools.FieldRefAccess<Bag,GameObject>("openObject");

        private static readonly AccessTools.FieldRef<Bag,GameObject> BagClosed = AccessTools.FieldRefAccess<Bag,GameObject>("closedObject");

        private static bool Visible(Transform part, Transform template, GameObject opened, GameObject closed)
        {
            for (; part && part != template; part = part.parent)
            {
                if (part.gameObject == opened) return false;
                if (part.gameObject != closed && !part.gameObject.activeSelf) return false;
            }
            return true;
        }

        internal static int AddRigidMeshes(Transform template, Transform parent, bool worn = false,
            Dictionary<Renderer, Renderer> copies = null, bool shownOnly = false)
        {
            int count = 0;
            var bag = shownOnly ? template.GetComponent<Bag>() : null;
            var opened = bag ? BagOpen(bag) : null;
            foreach (var renderer in template.GetComponentsInChildren<MeshRenderer>(true))
            {
                // A prefab keeps its broken pieces and other states switched off.
                if (shownOnly && !Visible(renderer.transform,template,opened,bag ? BagClosed(bag) : null)) continue;
                if (!renderer.enabled || renderer.GetComponent<SosigSkinner>() ||
                    !renderer.TryGetComponent<MeshFilter>(out var mesh) || !mesh.sharedMesh) continue;
                var child = Child(parent, renderer.name);
                var matrix = template.worldToLocalMatrix * renderer.transform.localToWorldMatrix;
                child.localPosition = matrix.GetColumn(3);
                child.localRotation = matrix.rotation;
                child.localScale = matrix.lossyScale;
                child.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh.sharedMesh;
                var copy = child.gameObject.AddComponent<MeshRenderer>();
                copy.sharedMaterials = renderer.sharedMaterials;
                if (copies != null) copies[renderer] = copy;
                count++;
            }
            return count;
        }

        private static Transform Child(Transform parent, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }
    }

    internal static class PlayerView
    {
        internal static Transform[] CopyGlove(Gloves glove, Hand which, Transform hand)
        {
            var source = glove.GetRoot(which).transform;
            var map = new Dictionary<Transform,Transform> { [source] = hand };
            foreach (var original in source.GetComponentsInChildren<Transform>(true))
            {
                if (original == source) continue;
                var t = map[original] = Child(map[original.parent], original.name);
                t.SetLocalPositionAndRotation(original.localPosition, original.localRotation);
                t.localScale = original.localScale;
            }
            foreach (var r in source.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (!r.sharedMesh || r.bones.Any(b => !b || !map.ContainsKey(b))) continue;
                var clone = map[r.transform].gameObject.AddComponent<SkinnedMeshRenderer>();
                clone.sharedMesh = r.sharedMesh;
                clone.sharedMaterials = r.sharedMaterials;
                clone.bones = r.bones.Select(b => map[b]).ToArray();
                clone.rootBone = r.rootBone && map.ContainsKey(r.rootBone) ? map[r.rootBone] : hand;
                clone.updateWhenOffscreen = true;
            }
            if (!hand.GetComponentInChildren<SkinnedMeshRenderer>(true) && EnemyView.AddRigidMeshes(source, hand) == 0) return null;
            return glove.GetBones(which).Select(b => b && b != source && map.TryGetValue(b,out var copy) ? copy : null).ToArray();
        }

        private static Transform Child(Transform parent, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }
    }

    internal static class ProximityVoice
    {
        private static readonly HarmonyLib.AccessTools.FieldRef<global::Audio, LayerMask> solid =
            HarmonyLib.AccessTools.FieldRefAccess<global::Audio, LayerMask>("_occlusionLayerMask");

        internal static float Muffling(Vector3 at)
        {
            var audio = Singleton<global::Audio>.I;
            var player = Singleton<Player>.I;
            if (!audio || !player || !player.Head) return 0;
            float muffled = Mathf.Clamp01(audio.GetOcclusionFromPlayer(at, AudioOcclusionGroup.Near));
            // A character close behind a wall is barely muffled, which hardly shows on a
            // voice. So something solid in the way counts for more here.
            return muffled > 0 && Physics.Linecast(player.Head.position, at, solid(audio)) ? Mathf.Pow(muffled, .35f) : muffled;
        }
    }

    internal static class RemoteTarget
    {
        internal static float NativeScale => Player.PlayerDamageScale * (Singleton<Platform>.I.IsDevice ? 1 : 3);
    }

    internal static class RaidLoot
    {
        internal const byte Frangible = 0x80;
    }

    internal static class Clothes
    {
        private const float Low = .858f, Top = 1.322f;

        internal const int Side = 768, Tall = 684, Patch = 384, High = Tall + Patch;

        internal static Vector2? Front(Vector3 at, Vector3 normal) => normal.z <= 0 ? (Vector2?)null : Spot(-Mathf.Atan2(at.x, at.z), at.y, 0);

        internal static Vector2? Back(Vector3 at, Vector3 normal) => normal.z >= 0 ? (Vector2?)null : Spot(Mathf.Atan2(at.x, -at.z), at.y, .5f);

        private static Vector2 Spot(float angle, float y, float left) =>
            new Vector2(left + .5f * Mathf.Clamp(.5f + angle / Mathf.PI, .003f, .997f), (Patch + Tall * Mathf.Clamp((y - Low) / (Top - Low), .003f, .997f)) / High);
    }

    internal static class GuideVoice
    {
        internal static AudioClip Clip(string name, byte[] data)
        {
            var (samples, rate) = Decode(data);
            Loudness.Level(samples, rate);
            var clip = AudioClip.Create(name, samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        internal static (float[] Samples, int Rate) Decode(byte[] data)
        {
            if (data.Length < 44 || BitConverter.ToUInt32(data, 0) != 0x46464952 || BitConverter.ToUInt32(data, 8) != 0x45564157) throw new InvalidDataException("not a WAV file");
            int format = 0, channels = 0, rate = 0, bits = 0;
            for (long at = 12; at + 8 <= data.Length;)
            {
                uint kind = BitConverter.ToUInt32(data, (int)at);
                long size = BitConverter.ToUInt32(data, (int)at + 4);
                at += 8;
                if (kind == 0x20746d66 && size >= 16 && at + size <= data.Length)
                {
                    format = BitConverter.ToUInt16(data, (int)at);
                    channels = BitConverter.ToUInt16(data, (int)at + 2);
                    rate = BitConverter.ToInt32(data, (int)at + 4);
                    bits = BitConverter.ToUInt16(data, (int)at + 14);
                    if (format == 0xFFFE && size >= 26) format = BitConverter.ToUInt16(data, (int)at + 24);
                }
                else if (kind == 0x61746164)
                {
                    if (channels < 1 || rate < 4000 || rate > 192000 || !(format == 1 && bits is 16 or 24 or 32 || format == 3 && bits == 32)) throw new InvalidDataException("needs 16, 24 or 32 bits");
                    int width = bits / 8, frame = width * channels;
                    var samples = new float[(int)(Math.Min(size, data.Length - at) / frame)];
                    if (samples.Length == 0) throw new InvalidDataException("empty");
                    for (int i = 0; i < samples.Length; i++)
                    {
                        float sum = 0;
                        for (int c = 0; c < channels; c++)
                        {
                            int from = (int)at + i * frame + c * width;
                            sum += bits == 16 ? BitConverter.ToInt16(data, from) / 32768f :
                                bits == 24 ? ((data[from] << 8 | data[from + 1] << 16 | data[from + 2] << 24) >> 8) / 8388608f :
                                format == 3 ? BitConverter.ToSingle(data, from) : BitConverter.ToInt32(data, from) / 2147483648f;
                        }
                        samples[i] = Mathf.Clamp(sum / channels, -1, 1);
                    }
                    return (samples, rate);
                }
                at += size + (size & 1);
            }
            throw new InvalidDataException("no sound in it");
        }
    }

    internal static partial class GuideShirt
    {
        internal static readonly Color Cloth = new Color(.028f, .028f, .031f, .9f);

        private static ItemDef Find(string name) => ContentLoadManager.GetAssetsOfType<ItemDef>().First(i => i.RefId.RefId == "extref://footlong.base/Item/" + name);

        private static T Load<T>(InternalReference<T> reference) where T : Object
        {
            var handle = reference.GetHandle("co-op guide");
            kept.Add(handle);
            return handle.Object;
        }

        internal static byte[] Resource(string name)
        {
            using var stream = typeof(GuideShirt).Assembly.GetManifestResourceStream("guide/" + name);
            if (stream == null) return null;
            var data = new MemoryStream();
            stream.CopyTo(data);
            return data.ToArray();
        }

        internal static Texture2D Art(string name)
        {
            var art = new Texture2D(2, 2, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, anisoLevel = 8 };
            if (!art.LoadImage(Resource(name))) throw new InvalidDataException(name);
            return art;
        }

        private static Texture2D Denim(Texture tan, Color tint)
        {
            const int size = 1024;
            var small = RenderTexture.GetTemporary(size, size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var before = RenderTexture.active;
            var copy = Copier();
            copy.SetColor("_Color", new Color(tint.r, tint.g, tint.b, 1));
            Graphics.SetRenderTarget(small);
            GL.PushMatrix();
            GL.LoadOrtho();
            Draw(copy, tan, new Rect(0, 0, 1, 1));
            GL.PopMatrix();
            var result = new Texture2D(size, size, TextureFormat.RGBA32, true) { anisoLevel = 8 };
            result.ReadPixels(new Rect(0, 0, size, size), 0, 0);
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(small);
            Object.Destroy(copy);
            var colors = result.GetPixels();
            float sum = 0;
            int cloths = 0;
            bool IsCloth(Color c) => c.r > .15f && c.b < c.r * .8f;
            foreach (var c in colors) if (IsCloth(c)) { sum += c.grayscale; cloths++; }
            float scale = cloths == 0 ? 1 : .345f / (sum / cloths);
            for (int i = 0; i < colors.Length; i++)
            {
                if (!IsCloth(colors[i])) continue;
                int x = i % size, y = i / size;
                float light = Mathf.Min(1, colors[i].grayscale * scale) * ((x + y) % 4 < 2 ? 1.1f : .9f) * (1 + .12f * (Mathf.PerlinNoise(x * .35f, y * .02f) - .5f));
                colors[i] = new Color(light, light * .985f, light * .95f, colors[i].a);
            }
            result.SetPixels(colors);
            result.Apply(true);
            result.Compress(true);
            result.Apply(false, true);
            return result;
        }

        internal static Material Ink()
        {
            var ink = new Material(Canvas.GetDefaultCanvasMaterial());
            ink.SetFloat("unity_GUIZTestMode", (float)UnityEngine.Rendering.CompareFunction.Always);
            return ink;
        }

        internal static Material Copier() => new Material(Shader.Find("Hidden/BlitCopy") ?? throw new InvalidOperationException("no copy shader"));

        internal static void Draw(Material with, Texture picture, Rect to)
        {
            with.mainTexture = picture;
            with.SetPass(0);
            GL.Begin(GL.QUADS);
            GL.Color(Color.white);
            GL.TexCoord2(0, 0); GL.Vertex3(to.xMin, to.yMin, 0);
            GL.TexCoord2(0, 1); GL.Vertex3(to.xMin, to.yMax, 0);
            GL.TexCoord2(1, 1); GL.Vertex3(to.xMax, to.yMax, 0);
            GL.TexCoord2(1, 0); GL.Vertex3(to.xMax, to.yMin, 0);
            GL.End();
        }

        internal static Material Tailor(Texture2D joined)
        {
            var own = new Material(cloth) { name = "Own shirt" };
            own.SetTexture("_BaseMap", Print(ShirtMesh, 1536, Matrix4x4.identity, (joined, Clothes.Front), (joined, Clothes.Back)));
            return own;
        }

        private static Texture2D Print(Mesh mesh, int size, Matrix4x4 turn, params (Texture2D Art, Func<Vector3, Vector3, Vector2?> Place)[] prints)
        {
            var (at, normals, uv, triangles) = Read(mesh);
            for (int i = 0; i < at.Length; i++) { at[i] = turn.MultiplyPoint3x4(at[i]); normals[i] = turn.MultiplyVector(normals[i]).normalized; }
            var target = RenderTexture.GetTemporary(size, size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var before = RenderTexture.active;
            var ink = Ink();
            Graphics.SetRenderTarget(target);
            // The transparency of this map is how rough the cloth is.
            GL.Clear(false, true, Cloth);
            GL.PushMatrix();
            GL.LoadOrtho();
            foreach (var (art, place) in prints)
            {
                ink.mainTexture = art;
                ink.SetPass(0);
                GL.Begin(GL.TRIANGLES);
                GL.Color(Color.white);
                for (int i = 0; i + 2 < triangles.Length; i += 3)
                {
                    int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                    var facing = normals[a] + normals[b] + normals[c];
                    var p = place(at[a], facing);
                    var q = place(at[b], facing);
                    var r = place(at[c], facing);
                    if (p == null || q == null || r == null) continue;
                    GL.TexCoord(p.Value); GL.Vertex(uv[a]);
                    GL.TexCoord(q.Value); GL.Vertex(uv[b]);
                    GL.TexCoord(r.Value); GL.Vertex(uv[c]);
                }
                GL.End();
            }
            GL.PopMatrix();
            var result = new Texture2D(size, size, TextureFormat.RGBA32, true) { anisoLevel = 8 };
            result.ReadPixels(new Rect(0, 0, size, size), 0, 0);
            result.Apply(true);
            result.Compress(true);
            result.Apply(false, true);
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(target);
            Object.Destroy(ink);
            return result;
        }

        internal static (Vector3[], Vector3[], Vector2[], int[]) Read(Mesh mesh)
        {
            int count = mesh.vertexCount;
            var streams = new Dictionary<int, byte[]>();
            float[] Values(UnityEngine.Rendering.VertexAttribute attribute, int vertex, int size)
            {
                int stream = mesh.GetVertexAttributeStream(attribute), stride = mesh.GetVertexBufferStride(stream);
                if (!streams.TryGetValue(stream, out var data))
                {
                    using var buffer = mesh.GetVertexBuffer(stream);
                    streams[stream] = data = new byte[count * stride];
                    buffer.GetData(data);
                }
                int from = vertex * stride + mesh.GetVertexAttributeOffset(attribute);
                bool half = mesh.GetVertexAttributeFormat(attribute) == UnityEngine.Rendering.VertexAttributeFormat.Float16;
                var values = new float[size];
                for (int i = 0; i < size; i++)
                    values[i] = half ? Mathf.HalfToFloat(BitConverter.ToUInt16(data, from + i * 2)) : BitConverter.ToSingle(data, from + i * 4);
                return values;
            }
            var at = new Vector3[count];
            var normals = new Vector3[count];
            var uv = new Vector2[count];
            for (int i = 0; i < count; i++)
            {
                var p = Values(UnityEngine.Rendering.VertexAttribute.Position, i, 3);
                var n = Values(UnityEngine.Rendering.VertexAttribute.Normal, i, 3);
                var t = Values(UnityEngine.Rendering.VertexAttribute.TexCoord0, i, 2);
                at[i] = new Vector3(p[0], p[1], p[2]);
                normals[i] = new Vector3(n[0], n[1], n[2]);
                uv[i] = new Vector2(Mathf.Repeat(t[0], 1.00001f), Mathf.Repeat(t[1], 1.00001f));
            }
            using var indices = mesh.GetIndexBuffer();
            int[] triangles = new int[indices.count];
            if (indices.stride == 4) indices.GetData(triangles);
            else
            {
                var small = new ushort[indices.count];
                indices.GetData(small);
                for (int i = 0; i < small.Length; i++) triangles[i] = small[i];
            }
            return (at, normals, uv, triangles);
        }
    }

    internal static class Thuds
    {
        private static readonly Dictionary<byte, FMODUnity.EventReference> thuds = new Dictionary<byte, FMODUnity.EventReference>();

        internal static void Thud(Vector3 at, float strength, byte kind)
        {
            if (thuds.Count == 0)
            {
                var body = Resources.FindObjectsOfTypeAll<SosigBody>().FirstOrDefault();
                if (!body) return;
                foreach (var (i, name) in new[] { "bluntHitSoundSmall", "bluntHitSoundMed", "bluntHitSoundLarge", "bluntHitSoundPunch" }.Select((n, i) => ((byte)i, n)))
                    thuds[i] = (FMODUnity.EventReference)AccessTools.Field(typeof(SosigBody), name).GetValue(body);
            }
            if (kind >= 4 && !thuds.ContainsKey(kind))
            {
                var edge = Resources.FindObjectsOfTypeAll<AudioProfileMeleeBlade>().FirstOrDefault();
                if (!edge) kind = 0;
                else { thuds[4] = edge.Stab; thuds[5] = edge.Slash; }
            }
            if (Singleton<global::Audio>.I && thuds.TryGetValue(kind, out var sound))
                Singleton<global::Audio>.I.PlaySound(sound, new SoundParams { WorldPos = at, ExtraParameters = new[] { ("Intensity", strength / 20) } });
        }
    }

    // The co-op mod measures its steps with this.
    internal static class LagLog { internal static void Step(string name) { } }
}
